using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CardLife.Installer
{
    internal sealed class SetupForm : Form
    {
        private readonly TextBox _path = new TextBox { Dock = DockStyle.Fill };
        private readonly Label _status = new Label { AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 6) };
        private readonly TextBox _log = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = SystemColors.Window };
        private readonly Button _install = new Button { Text = "Установить", AutoSize = true, Padding = new Padding(10, 4, 10, 4) };
        private readonly Button _uninstall = new Button { Text = "Удалить", AutoSize = true, Padding = new Padding(10, 4, 10, 4) };
        private readonly Button _play = new Button { Text = "Запустить игру", AutoSize = true, Padding = new Padding(10, 4, 10, 4) };
        private readonly Button _steam = new Button { Text = "Запуск из Steam…", AutoSize = true, Padding = new Padding(10, 4, 10, 4) };

        public SetupForm(string path)
        {
            Text = "CardLife Revival " + Installer.Version + " — установка";
            Font = new Font("Segoe UI", 10f);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(640, 460);
            Size = new Size(720, 520);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(14) };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            layout.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(680, 0),
                Text = "Неофициальный мод: CardLife снова работает без серверов Freejam — одиночная игра, кооператив по сети, " +
                       "исправления ошибок, улучшенная графика и удобства. Ставится в папку игры из Steam; сохранения не трогаются. " +
                       "Удаление возвращает игру к исходному виду.",
            });
            layout.Controls.Add(new Label { AutoSize = true, Text = "Папка CardLife (где Cardlife.exe):", Padding = new Padding(0, 10, 0, 2) });

            var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var browse = new Button { Text = "Обзор…", AutoSize = true };
            browse.Click += (s, e) => Browse();
            row.Controls.Add(_path, 0, 0);
            row.Controls.Add(browse, 1, 0);
            layout.Controls.Add(row);
            layout.Controls.Add(_status);
            layout.Controls.Add(_log);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
            var close = new Button { Text = "Закрыть", AutoSize = true, Padding = new Padding(10, 4, 10, 4) };
            close.Click += (s, e) => Close();
            buttons.Controls.AddRange(new Control[] { close, _play, _steam, _uninstall, _install });
            layout.Controls.Add(buttons);
            Controls.Add(layout);

            _install.Click += (s, e) => Run(true);
            _uninstall.Click += (s, e) => Run(false);
            _play.Click += (s, e) => { try { Process.Start(new ProcessStartInfo(Path.Combine(_path.Text.Trim().Trim('"'), "Cardlife.exe")) { WorkingDirectory = _path.Text.Trim().Trim('"'), UseShellExecute = true }); } catch (Exception ex) { Log(ex.Message); } };
            _steam.Click += (s, e) => SteamLaunchOptions();
            _path.TextChanged += (s, e) => Refresh2();

            _path.Text = path ?? SteamLocator.FindGame() ?? "";
            if (_path.Text.Length == 0) Log("CardLife в библиотеках Steam не найдена — укажите папку через «Обзор…».");
            Refresh2();
        }

        private void Browse()
        {
            using (var d = new FolderBrowserDialog { Description = "Папка CardLife (где лежит Cardlife.exe)", SelectedPath = _path.Text })
                if (d.ShowDialog(this) == DialogResult.OK) _path.Text = d.SelectedPath;
        }

        private void Refresh2()
        {
            bool ok = Installer.IsGameFolder(_path.Text);
            var inst = ok ? new Installer(_path.Text, null) : null;
            _install.Enabled = ok;
            _uninstall.Enabled = ok && inst.IsInstalled;
            _play.Enabled = ok;
            _steam.Enabled = ok;
            if (!ok) { _status.Text = "Папка игры не выбрана."; _status.ForeColor = Color.Firebrick; return; }
            _status.ForeColor = SystemColors.ControlText;
            if (inst.IsInstalled)
            {
                string v = inst.InstalledVersion;
                _status.Text = v == null ? $"Мод уже стоит (поставлен вручную) — можно обновить до {Installer.Version}."
                    : v == Installer.Version ? $"Установлена версия {v}." : $"Установлена версия {v} — можно обновить до {Installer.Version}.";
                _install.Text = v == Installer.Version ? "Переустановить" : "Обновить";
            }
            else { _status.Text = "Мод не установлен."; _install.Text = "Установить"; }
        }

        private void Run(bool install)
        {
            string dir = _path.Text.Trim().Trim('"');
            if (Installer.NeedsElevation(dir))
            {
                if (MessageBox.Show(this, "Для записи в папку игры нужны права администратора. Перезапустить установщик с ними?",
                        Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes && Program.RestartElevated(dir))
                    Close();
                return;
            }
            if (!install && MessageBox.Show(this, "Удалить мод и вернуть игру к исходному виду? Сохранения не удаляются.",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            UseWaitCursor = true;
            try
            {
                var installer = new Installer(dir, Log);
                if (install) installer.Install(); else installer.Uninstall();
                if (install)
                    Log("Клавиши в игре: F11 — настройки мода, F6 — панель, F12 — скриншот, Z — приближение. Подробно — README на GitHub.");
            }
            catch (Exception e) { Log("Ошибка: " + e.Message); MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { UseWaitCursor = false; Refresh2(); }
        }

        private void SteamLaunchOptions()
        {
            string line = SteamLocator.LaunchOptionsFor(_path.Text.Trim().Trim('"'));
            try { Clipboard.SetText(line); } catch { }
            Log("Параметры запуска для Steam (скопированы в буфер): " + line);
            MessageBox.Show(this,
                "Кнопка «Играть» в Steam запускает launcher.exe (EasyAntiCheat). После закрытия Freejam он может не запуститься или потребовать установки службы EAC.\n\n" +
                "Чтобы Steam запускал игру напрямую, с модом:\n" +
                "1. Steam → Библиотека → CardLife → правый клик → Свойства.\n" +
                "2. Общие → Параметры запуска → вставьте (Ctrl+V):\n\n" + line + "\n\n" +
                "Строка уже скопирована в буфер обмена. Чтобы вернуть как было, очистите это поле.",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void Log(string s) => _log.AppendText(s + Environment.NewLine);
    }
}
