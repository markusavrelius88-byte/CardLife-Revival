<#
.SYNOPSIS
  Извлекает схему SQLite CardLife из декомпилированного кода: все вызовы
  CreateTableIfNoneExist(..., "<table>", <columns>) и CREATE INDEX.
  Печатает markdown (таблица -> колонки, индексы, класс-источник).
.EXAMPLE
  .\tools\Export-SqliteSchema.ps1 -Root decompiled\client\Assembly-CSharp
#>
param([Parameter(Mandatory)] [string] $Root)

$rootFull = (Resolve-Path $Root).Path
foreach ($f in Get-ChildItem $Root -Recurse -Filter *.cs | Sort-Object Name) {
  $t = [IO.File]::ReadAllText($f.FullName)
  if ($t -notmatch 'CreateTableIfNoneExist\w*\(') { continue }
  $rel = $f.FullName.Substring($rootFull.Length + 1)
  # строковые константы класса: const string NAME = "...";
  $consts = @{}
  foreach ($m in [regex]::Matches($t, 'const\s+string\s+(\w+)\s*=\s*"((?:[^"\\]|\\.)*)"')) { $consts[$m.Groups[1].Value] = $m.Groups[2].Value }
  # массивы строк: name = new string[N] { "...", ... };
  $arrays = @{}
  foreach ($m in [regex]::Matches($t, '(\w+)\s*=\s*new\s+string\[\d*\]\s*\{(.*?)\};', 'Singleline')) {
    $arrays[$m.Groups[1].Value] = @([regex]::Matches($m.Groups[2].Value, '"((?:[^"\\]|\\.)*)"') | ForEach-Object { $_.Groups[1].Value })
  }
  foreach ($call in [regex]::Matches($t, 'CreateTableIfNoneExist\w*\(([^;]*)\);')) {
    $args_ = $call.Groups[1].Value
    $tbl = [regex]::Match($args_, '"(\w+)"').Groups[1].Value
    if (-not $tbl) { $id = [regex]::Matches($args_, '\b([A-Z_]{3,})\b') | Select-Object -First 1; if ($id) { $tbl = $consts[$id.Value] } }
    if (-not $tbl) { continue }  # обобщённые реализации CreateTable в SQL.SQLite
    $cols = $null
    foreach ($k in $arrays.Keys) { if ($args_ -match "\b$k\b") { $cols = $arrays[$k] } }
    if (-not $cols) { $cols = @([regex]::Matches($args_, '"((?:[^"\\]|\\.)*)"') | Select-Object -Skip 1 | ForEach-Object { $_.Groups[1].Value }) }
    "### $tbl"
    ''
    "Источник: ``$rel``"
    ''
    '```sql'
    "CREATE TABLE IF NOT EXISTS $tbl ("
    ($cols | ForEach-Object { "  $_" }) -join ",`n"
    ');'
    [regex]::Matches($t, 'CREATE (?:UNIQUE )?INDEX[^;"]*;') | ForEach-Object Value | Select-Object -Unique
    '```'
    ''
  }
}
