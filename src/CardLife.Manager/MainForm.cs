using CardLife.Core.Data;
using CardLife.Core.Saves;
using Microsoft.Data.Sqlite;

namespace CardLife.Manager;

/// <summary>
/// Окно поверх CardLife.Core: бэкапы мира, просмотр и правка инвентаря, перенос вещей между мирами.
/// Все правки — через SaveEditor (снимок «before-edit», только при закрытой игре), как в CardLife.Tools.
/// </summary>
internal sealed class MainForm : Form
{
    private sealed record DbChoice(string Path, string Label) { public override string ToString() => Label; }
    private sealed record PlayerChoice(string Id, bool Host) { public override string ToString() => Host ? Id + " (хост)" : Id; }

    // Общие
    private readonly TextBox _game = new() { Width = 420 };
    private readonly ComboBox _lang = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
    private readonly ComboBox _db = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 420 };
    private readonly ComboBox _world = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
    private readonly ComboBox _player = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly ToolStripStatusLabel _status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripStatusLabel _running = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 2000 };

    // Инвентарь
    private readonly ListView _inv = MakeList(("Слот", 50), ("Предмет", 260), ("Количество", 130), ("Тип", 120));
    private readonly Button _remove = new() { Text = "Удалить выбранное", AutoSize = true };
    private readonly TextBox _search = new() { PlaceholderText = "Поиск предмета: название, ключ или хэш" };
    private readonly ListBox _items = new() { IntegralHeight = false };
    private readonly NumericUpDown _units = new() { Minimum = 1, Maximum = 10000, Value = 1, Width = 80 };
    private readonly Label _capInfo = new() { AutoSize = true };
    private readonly Button _give = new() { Text = "Выдать", AutoSize = true };
    private readonly SplitContainer _split = new() { Dock = DockStyle.Fill };

    // Бэкапы
    private readonly ListView _backups = MakeList(("Время", 150), ("Метка", 160), ("Размер", 90));
    private readonly Button _restore = new() { Text = "Восстановить выбранный", AutoSize = true };
    private readonly Button _backupNow = new() { Text = "Сделать снимок сейчас", AutoSize = true };
    private readonly Button _openBackups = new() { Text = "Открыть папку", AutoSize = true };

    // Перенос
    private readonly TextBox _src = new() { Width = 520, ReadOnly = true };
    private readonly ComboBox _srcWorld = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
    private readonly ComboBox _srcPlayer = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly ListView _srcInv = MakeList(("Слот", 50), ("Предмет", 260), ("Количество", 130));
    private readonly Button _transfer = new() { Text = "Скопировать вещи в выбранный мир", AutoSize = true };
    private string? _srcCopy; // источник читается из временной копии

    private GameDataSet? _data;
    private ItemCatalog? _catalog;
    private readonly string? _onlyDb;

    public MainForm(string[] args)
    {
        Text = "CardLife Revival — сохранения";
        Width = 1000; Height = 680;
        MinimumSize = new Size(820, 520);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9f);

        _lang.Items.AddRange(["Russian", "English"]);
        _lang.SelectedIndex = 0;
        // Аргументы: [папка игры] [--db <OffLineDB_*.db>] — с --db открывается только эта база (другие не читаются).
        int dbArg = Array.IndexOf(args, "--db");
        _onlyDb = dbArg >= 0 && dbArg + 1 < args.Length ? Path.GetFullPath(args[dbArg + 1]) : null;
        _game.Text = args.Where((a, i) => i != dbArg + 1 || dbArg < 0).FirstOrDefault(Directory.Exists)
                     ?? Environment.GetEnvironmentVariable("CARDLIFE_GAME") ?? FindDefaultGame() ?? "";

        BuildLayout();

        _db.SelectedIndexChanged += (_, _) => OnDbChanged();
        _world.SelectedIndexChanged += (_, _) => OnWorldChanged();
        _player.SelectedIndexChanged += (_, _) => RefreshInventory();
        _lang.SelectedIndexChanged += (_, _) => LoadCatalog();
        _search.TextChanged += (_, _) => RefreshSearch();
        _items.SelectedIndexChanged += (_, _) => UpdateCapInfo();
        _give.Click += (_, _) => Give();
        _remove.Click += (_, _) => Remove();
        _restore.Click += (_, _) => Restore();
        _backupNow.Click += (_, _) => BackupNow();
        _openBackups.Click += (_, _) => { if (SelectedDb is { } d) OpenFolder(SaveBackups.BackupDir(d.Path)); };
        _srcWorld.SelectedIndexChanged += (_, _) => OnSrcWorldChanged();
        _srcPlayer.SelectedIndexChanged += (_, _) => RefreshSrcInventory();
        _transfer.Click += (_, _) => Transfer();
        _timer.Tick += (_, _) => UpdateRunning();
        FormClosed += (_, _) => DeleteSrcCopy();

        Shown += (_, _) =>
        {
            _split.SplitterDistance = (int)(_split.Width * 0.55); // после раскладки: до неё ширина ещё не известна
            LoadCatalog();
            if (_onlyDb != null) AddAndSelectDb(_onlyDb); else ScanDatabases();
            UpdateRunning();
            _timer.Start();
        };
    }

    // ---------------- разметка ----------------

    private void BuildLayout()
    {
        var browseGame = new Button { Text = "…", Width = 30 };
        browseGame.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog { Description = "Папка игры CardLife (с GameData)", SelectedPath = _game.Text };
            if (dlg.ShowDialog(this) == DialogResult.OK) { _game.Text = dlg.SelectedPath; LoadCatalog(); ScanDatabases(); }
        };
        var browseDb = new Button { Text = "…", Width = 30 };
        browseDb.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "Сохранение CardLife|OffLineDB_*.db|Все базы|*.db", InitialDirectory = SaveDatabase.DataDirectory };
            if (dlg.ShowDialog(this) == DialogResult.OK) AddAndSelectDb(dlg.FileName);
        };
        var refresh = new Button { Text = "Обновить", AutoSize = true };
        refresh.Click += (_, _) => ScanDatabases();

        var top = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Padding = new Padding(6) };
        top.Controls.Add(Row(Lbl("Игра:"), _game, browseGame, Lbl("Язык названий:"), _lang));
        top.Controls.Add(Row(Lbl("Сохранение:"), _db, browseDb, Lbl("Мир:"), _world, Lbl("Игрок:"), _player, refresh));

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(InventoryTab());
        tabs.TabPages.Add(BackupsTab());
        tabs.TabPages.Add(TransferTab());

        var strip = new StatusStrip();
        strip.Items.Add(_status);
        strip.Items.Add(_running);

        Controls.Add(tabs);
        Controls.Add(top);
        Controls.Add(strip);
    }

    private TabPage InventoryTab()
    {
        var page = new TabPage("Инвентарь");
        var split = _split;

        var left = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.Controls.Add(_inv);
        left.Controls.Add(Row(_remove, Lbl("Слоты: 0–9 панель, 10–49 рюкзак, 50–60 экипировка.")));
        split.Panel1.Controls.Add(left);

        _search.Dock = DockStyle.Fill;
        _items.Dock = DockStyle.Fill;
        var right = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1 };
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.Controls.Add(_search);
        right.Controls.Add(_items);
        right.Controls.Add(Row(Lbl("Количество:"), _units, _give));
        right.Controls.Add(_capInfo);
        split.Panel2.Controls.Add(right);

        page.Controls.Add(split);
        return page;
    }

    private TabPage BackupsTab()
    {
        var page = new TabPage("Бэкапы");
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.Controls.Add(new Label
        {
            AutoSize = true, Padding = new Padding(0, 4, 0, 4),
            Text = "Снимки плагина (F9, автосохранение, перед правкой) и этого окна. Восстановление сначала сохраняет текущую базу как «before-restore»."
        });
        t.Controls.Add(_backups);
        t.Controls.Add(Row(_restore, _backupNow, _openBackups));
        page.Controls.Add(t);
        return page;
    }

    private TabPage TransferTab()
    {
        var page = new TabPage("Перенос вещей");
        var browse = new Button { Text = "Выбрать сохранение-источник…", AutoSize = true };
        browse.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "Сохранение CardLife|OffLineDB_*.db|Все базы|*.db", InitialDirectory = SaveDatabase.DataDirectory };
            if (dlg.ShowDialog(this) == DialogResult.OK) LoadSource(dlg.FileName);
        };
        var useCurrent = new Button { Text = "Из выбранного сохранения (другой мир)", AutoSize = true };
        useCurrent.Click += (_, _) => { if (SelectedDb is { } d) LoadSource(d.Path); };

        var t = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 1 };
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.Controls.Add(Row(browse, useCurrent));
        t.Controls.Add(Row(Lbl("Источник:"), _src));
        t.Controls.Add(Row(Lbl("Мир источника:"), _srcWorld, Lbl("Игрок источника:"), _srcPlayer));
        t.Controls.Add(_srcInv);
        t.Controls.Add(Row(_transfer, Lbl("Вещи копируются в мир и игрока, выбранных вверху; источник не меняется.")));
        page.Controls.Add(t);
        return page;
    }

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var p = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0) };
        foreach (var c in controls) { c.Margin = new Padding(3); p.Controls.Add(c); }
        return p;
    }

    private static Label Lbl(string text) => new() { Text = text, AutoSize = true, Padding = new Padding(0, 4, 0, 0) };

    private static ListView MakeList(params (string Name, int Width)[] cols)
    {
        var lv = new ListView { View = View.Details, FullRowSelect = true, Dock = DockStyle.Fill, HideSelection = false, GridLines = true };
        foreach (var (n, w) in cols) lv.Columns.Add(n, w);
        return lv;
    }

    // ---------------- данные ----------------

    private DbChoice? SelectedDb => _db.SelectedItem as DbChoice;
    private long? SelectedWorld => _world.SelectedItem as long?;
    private PlayerChoice? SelectedPlayer => _player.SelectedItem as PlayerChoice;

    private void LoadCatalog()
    {
        if (!Directory.Exists(Path.Combine(_game.Text, "GameData")))
        {
            _data = null; _catalog = null;
            SetStatus("Укажите папку игры (в ней должна быть GameData).");
            return;
        }
        Try(() =>
        {
            UseWaitCursor = true;
            try
            {
                _data = GameDataSet.Load(_game.Text);
                _catalog = ItemCatalog.Build(_data, Localization.Load(_game.Text, (string)_lang.SelectedItem!));
            }
            finally { UseWaitCursor = false; }
            SetStatus($"Предметов в данных игры: {_catalog.All.Count()}");
            RefreshSearch();
            RefreshInventory();
            RefreshSrcInventory();
        });
    }

    private void ScanDatabases()
    {
        string? keep = SelectedDb?.Path;
        var list = new List<DbChoice>();
        foreach (var p in SaveDatabase.FindOfflineDatabases()) list.Add(new DbChoice(p, "Основные: " + Path.GetFileName(p)));
        string sandbox = Path.Combine(_game.Text, "Sandbox");
        if (Directory.Exists(sandbox))
            foreach (var dir in Directory.GetDirectories(sandbox))
                foreach (var p in SaveDatabase.FindOfflineDatabases(dir))
                    list.Add(new DbChoice(p, $"Sandbox/{Path.GetFileName(dir)}: {Path.GetFileName(p)}"));
        _db.Items.Clear();
        foreach (var d in list) _db.Items.Add(d);
        if (_db.Items.Count == 0) { SetStatus("Сохранений не найдено. Выберите файл OffLineDB_*.db кнопкой «…»."); ClearWorld(); return; }
        int idx = list.FindIndex(d => d.Path == keep);
        _db.SelectedIndex = idx >= 0 ? idx : 0;
    }

    private void AddAndSelectDb(string path)
    {
        for (int i = 0; i < _db.Items.Count; i++)
            if (((DbChoice)_db.Items[i]!).Path.Equals(path, StringComparison.OrdinalIgnoreCase)) { _db.SelectedIndex = i; return; }
        _db.Items.Add(new DbChoice(path, Path.GetFileName(path) + "  (" + Path.GetDirectoryName(path) + ")"));
        _db.SelectedIndex = _db.Items.Count - 1;
    }

    private void ClearWorld()
    {
        _world.Items.Clear(); _player.Items.Clear(); _inv.Items.Clear(); _backups.Items.Clear();
    }

    private void OnDbChanged()
    {
        ClearWorld();
        if (SelectedDb is not { } d) return;
        Try(() =>
        {
            using (var db = SaveDatabase.OpenReadOnly(d.Path))
                foreach (var w in SaveEditor.Worlds(db)) _world.Items.Add(w);
            SqliteConnection.ClearAllPools();
            if (_world.Items.Count > 0) _world.SelectedIndex = _world.Items.Count - 1;
            RefreshBackups();
        });
    }

    private void OnWorldChanged()
    {
        _player.Items.Clear(); _inv.Items.Clear();
        if (SelectedDb is not { } d || SelectedWorld is not long w) return;
        Try(() =>
        {
            string host = SaveEditor.HostId(d.Path);
            using (var db = SaveDatabase.OpenReadOnly(d.Path))
                foreach (var p in SaveEditor.Players(db, w))
                    _player.Items.Add(new PlayerChoice(p, p.Equals(host, StringComparison.OrdinalIgnoreCase)));
            SqliteConnection.ClearAllPools();
            if (_player.Items.Count > 0) _player.SelectedIndex = 0;
            else SetStatus($"В мире {w} нет записей userlogin: игрок ещё не входил.");
        });
    }

    private void RefreshInventory()
    {
        _inv.Items.Clear();
        if (SelectedDb is not { } d || SelectedWorld is not long w || SelectedPlayer is not { } p) return;
        Try(() =>
        {
            List<InventoryRow> rows;
            using (var db = SaveDatabase.OpenReadOnly(d.Path)) rows = SaveEditor.Inventory(db, p.Id, w);
            SqliteConnection.ClearAllPools();
            FillInventory(_inv, rows, withType: true);
            SetStatus($"{Path.GetFileName(d.Path)}, мир {w}, игрок {p.Id}: предметов {rows.Count}, свободно в 0–49: " +
                      $"{SaveEditor.StorageSlots - rows.Count(r => r.SlotIndex is >= 0 and < SaveEditor.StorageSlots)}");
        });
    }

    private void FillInventory(ListView lv, List<InventoryRow> rows, bool withType)
    {
        lv.BeginUpdate();
        lv.Items.Clear();
        foreach (var r in rows)
        {
            var item = _catalog?.Find(r.ItemHashId);
            string name = item?.Name ?? "? " + r.ItemHashId;
            if (r.VersionId != null) name += " (свой дизайн)";
            string amount = item != null && item.ItemsPerUnit > 1 ? $"{r.Count / item.ItemsPerUnit} ({r.Count} фрагм.)" : r.Count.ToString();
            var li = new ListViewItem([r.SlotIndex.ToString(), name, amount]) { Tag = r };
            if (withType) li.SubItems.Add(item?.Type ?? "");
            lv.Items.Add(li);
        }
        lv.EndUpdate();
    }

    private void RefreshSearch()
    {
        _items.BeginUpdate();
        _items.Items.Clear();
        if (_catalog != null)
            foreach (var i in _catalog.Search(_search.Text.Trim()).Take(500)) _items.Items.Add(new ItemView(i));
        _items.EndUpdate();
        UpdateCapInfo();
    }

    private sealed record ItemView(ItemInfo Info) { public override string ToString() => $"{Info.Name}   [{Info.Key}, {Info.Type}]"; }

    private void UpdateCapInfo()
    {
        if (_items.SelectedItem is not ItemView v || _data == null) { _capInfo.Text = "Выберите предмет в списке."; return; }
        bool stack = SaveEditor.StackableTypes.Contains(v.Info.Type);
        _capInfo.Text = stack
            ? $"Складывается: до {CountCap()} шт. в слоте. Количество — в единицах, как в игре."
            : "Не складывается: каждый предмет займёт отдельный слот.";
    }

    private int CountCap()
    {
        var stats = _data?.Get("CharacterBaseStats", "Default");
        return stats != null && stats.TryGetValue("InventoryResourceCountCap", out var c) ? Convert.ToInt32(c) : 99;
    }

    private void RefreshBackups()
    {
        _backups.Items.Clear();
        if (SelectedDb is not { } d) return;
        foreach (var b in SaveBackups.List(d.Path))
            _backups.Items.Add(new ListViewItem([b.Time.ToString("yyyy-MM-dd HH:mm:ss"), b.Label, $"{b.Size / 1024} КБ"]) { Tag = b });
    }

    // ---------------- действия ----------------

    private bool EnsureClosed()
    {
        if (!SaveBackups.GameIsRunning()) return true;
        MessageBox.Show(this, "Закройте игру (Cardlife.exe и CardlifeGameServer.exe): сервер держит базу и перезапишет правку.",
            "Игра запущена", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    private void Give()
    {
        if (SelectedDb is not { } d || SelectedWorld is not long w || SelectedPlayer is not { } p) return;
        if (_items.SelectedItem is not ItemView v || _catalog == null || _data == null) { SetStatus("Выберите предмет."); return; }
        if (!EnsureClosed()) return;
        Try(() =>
        {
            List<int> slots;
            string? snap;
            using (var ed = SaveEditor.Open(d.Path, _catalog, _data)) { snap = ed.SnapshotPath; slots = ed.Give(p.Id, w, v.Info, (long)_units.Value); }
            RefreshInventory(); RefreshBackups();
            SetStatus($"Выдано: {v.Info.Name} × {_units.Value} → слоты {string.Join(", ", slots)}. Снимок: {Path.GetFileName(snap)}");
        });
    }

    private void Remove()
    {
        if (SelectedDb is not { } d || SelectedWorld is not long w || SelectedPlayer is not { } p) return;
        if (_inv.SelectedItems.Count == 0 || _catalog == null || _data == null) { SetStatus("Выберите предмет в инвентаре."); return; }
        var rows = _inv.SelectedItems.Cast<ListViewItem>().Select(i => (InventoryRow)i.Tag!).ToList();
        if (MessageBox.Show(this, $"Удалить предметов: {rows.Count}? Перед правкой будет сделан снимок.", "Удаление",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        if (!EnsureClosed()) return;
        Try(() =>
        {
            using (var ed = SaveEditor.Open(d.Path, _catalog, _data))
                foreach (var r in rows) ed.Remove(p.Id, w, (int)r.SlotIndex);
            RefreshInventory(); RefreshBackups();
            SetStatus($"Удалено предметов: {rows.Count}.");
        });
    }

    private void Restore()
    {
        if (SelectedDb is not { } d || _backups.SelectedItems.Count != 1) { SetStatus("Выберите один снимок."); return; }
        var b = (BackupEntry)_backups.SelectedItems[0].Tag!;
        if (MessageBox.Show(this, $"Восстановить мир из снимка {b.Time:yyyy-MM-dd HH:mm:ss} ({b.Label})?\nТекущая база будет сохранена как «before-restore».",
                "Восстановление", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        if (!EnsureClosed()) return;
        Try(() =>
        {
            SqliteConnection.ClearAllPools();
            string safety = SaveBackups.Restore(d.Path, b.Path);
            OnDbChanged();
            SetStatus($"Восстановлено. Прежняя база: {Path.GetFileName(safety)}");
        });
    }

    private void BackupNow()
    {
        if (SelectedDb is not { } d) return;
        if (!EnsureClosed()) return; // копия открытой базы может быть несогласованной
        Try(() =>
        {
            string dir = SaveBackups.BackupDir(d.Path);
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-manager.db");
            File.Copy(d.Path, path, false);
            SetStatus("Снимок: " + Path.GetFileName(path));
            RefreshBackups();
        });
    }

    private void LoadSource(string path)
    {
        Try(() =>
        {
            DeleteSrcCopy();
            _srcCopy = Path.Combine(Path.GetTempPath(), "cardlife-manager-" + Guid.NewGuid().ToString("N") + ".db");
            File.Copy(path, _srcCopy);
            _src.Text = path;
            _srcWorld.Items.Clear(); _srcPlayer.Items.Clear(); _srcInv.Items.Clear();
            using (var db = SaveDatabase.OpenReadOnly(_srcCopy))
                foreach (var w in SaveEditor.Worlds(db)) _srcWorld.Items.Add(w);
            SqliteConnection.ClearAllPools();
            if (_srcWorld.Items.Count > 0) _srcWorld.SelectedIndex = _srcWorld.Items.Count - 1;
        });
    }

    private void OnSrcWorldChanged()
    {
        _srcPlayer.Items.Clear(); _srcInv.Items.Clear();
        if (_srcCopy == null || _srcWorld.SelectedItem is not long w) return;
        Try(() =>
        {
            string host = SaveEditor.HostId(_src.Text);
            using (var db = SaveDatabase.OpenReadOnly(_srcCopy))
                foreach (var p in SaveEditor.Players(db, w)) _srcPlayer.Items.Add(new PlayerChoice(p, p.Equals(host, StringComparison.OrdinalIgnoreCase)));
            SqliteConnection.ClearAllPools();
            if (_srcPlayer.Items.Count > 0) _srcPlayer.SelectedIndex = 0;
        });
    }

    private void RefreshSrcInventory()
    {
        _srcInv.Items.Clear();
        if (_srcCopy == null || _srcWorld.SelectedItem is not long w || _srcPlayer.SelectedItem is not PlayerChoice p) return;
        Try(() =>
        {
            List<InventoryRow> rows;
            using (var db = SaveDatabase.OpenReadOnly(_srcCopy)) rows = SaveEditor.Inventory(db, p.Id, w);
            SqliteConnection.ClearAllPools();
            FillInventory(_srcInv, rows, withType: false);
        });
    }

    private void Transfer()
    {
        if (SelectedDb is not { } d || SelectedWorld is not long w || SelectedPlayer is not { } p) { SetStatus("Выберите мир и игрока вверху."); return; }
        if (_srcCopy == null || _srcWorld.SelectedItem is not long sw || _srcPlayer.SelectedItem is not PlayerChoice sp) { SetStatus("Выберите источник."); return; }
        if (_catalog == null || _data == null) return;
        if (_src.Text.Equals(d.Path, StringComparison.OrdinalIgnoreCase) && sw == w && sp.Id.Equals(p.Id, StringComparison.OrdinalIgnoreCase))
        { SetStatus("Источник и цель совпадают."); return; }
        if (MessageBox.Show(this, $"Скопировать {_srcInv.Items.Count} предметов игрока {sp.Id} (мир {sw})\nв мир {w}, игроку {p.Id}?",
                "Перенос", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        if (!EnsureClosed()) return;
        Try(() =>
        {
            SaveEditor.TransferResult res;
            using (var src = SaveDatabase.OpenReadOnly(_srcCopy))
            using (var ed = SaveEditor.Open(d.Path, _catalog, _data))
                res = ed.ImportInventory(src, sp.Id, sw, p.Id, w);
            SqliteConnection.ClearAllPools();
            RefreshInventory(); RefreshBackups();
            SetStatus($"Перенесено: {res.Items} (прочность {res.Durability}, зачарования {res.Enchantments}, свои дизайны {res.Versions}).");
        });
    }

    // ---------------- служебное ----------------

    private void UpdateRunning()
    {
        bool running = SaveBackups.GameIsRunning();
        _running.Text = running ? "Игра запущена — правка недоступна" : "Игра закрыта";
        _running.ForeColor = running ? Color.DarkRed : Color.DarkGreen;
        foreach (var b in new[] { _give, _remove, _restore, _transfer, _backupNow }) b.Enabled = !running;
    }

    private void SetStatus(string text) => _status.Text = text;

    private void Try(Action a)
    {
        try { a(); }
        catch (Exception e)
        {
            SetStatus("Ошибка: " + e.Message);
            MessageBox.Show(this, e.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void DeleteSrcCopy()
    {
        if (_srcCopy == null) return;
        SqliteConnection.ClearAllPools();
        try { File.Delete(_srcCopy); } catch (IOException) { }
        _srcCopy = null;
    }

    private static void OpenFolder(string dir)
    {
        Directory.CreateDirectory(dir);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
    }

    private static string? FindDefaultGame()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            if (Directory.Exists(Path.Combine(d.FullName, "GameData")) && File.Exists(Path.Combine(d.FullName, "Cardlife.exe"))) return d.FullName;
            if (Directory.Exists(Path.Combine(d.FullName, "game", "GameData"))) return Path.Combine(d.FullName, "game");
        }
        return null;
    }
}
