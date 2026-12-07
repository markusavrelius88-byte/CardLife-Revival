<#
.SYNOPSIS
  Показывает содержимое SQLite-сохранения CardLife: таблицы и число строк, при -Table — строки.
  Использует Mono.Data.Sqlite.dll и sqlite3.dll из установленной копии игры
  (ничего стороннего не ставит). Открывает БД только на чтение.
.EXAMPLE
  .\tools\Show-SaveDb.ps1                       # OffLineDB_*.db по умолчанию
  .\tools\Show-SaveDb.ps1 -Db user_*.db -Table LocalGames
#>
param(
  [string] $Db = 'OffLineDB_*.db',
  [string] $Table,
  [int] $Limit = 20,
  [string] $GamePath = (Join-Path $PSScriptRoot '..\game')
)
$ErrorActionPreference = 'Stop'
if ([Environment]::Is64BitProcess -eq $false) { throw 'Нужен 64-битный PowerShell (sqlite3.dll игры — x64)' }
$GamePath = (Resolve-Path $GamePath).Path
$env:PATH = (Join-Path $GamePath 'Cardlife_Data\Plugins') + ';' + $env:PATH
Add-Type -Path (Join-Path $GamePath 'Cardlife_Data\Managed\Mono.Data.Sqlite.dll')

$dir = Join-Path $env:USERPROFILE 'AppData\LocalLow\CardLife\CardLife'
$files = if (Test-Path $Db) { Get-Item $Db } else { Get-ChildItem $dir -Filter $Db }
foreach ($file in $files) {
  "=== $($file.FullName) ($([math]::Round($file.Length/1KB,1)) KB, $($file.LastWriteTime))"
  $conn = New-Object Mono.Data.Sqlite.SqliteConnection "URI=file:$($file.FullName);Read Only=True"
  $conn.Open()
  try {
    $q = { param($sql) $c = $conn.CreateCommand(); $c.CommandText = $sql; $r = $c.ExecuteReader(); $rows = @()
      while ($r.Read()) { $o = [ordered]@{}; for ($i = 0; $i -lt $r.FieldCount; $i++) { $v = $r.GetValue($i); if ($v -is [byte[]]) { $v = "<blob $($v.Length) B>" } elseif ($v -is [string] -and $v.Length -gt 60) { $v = $v.Substring(0, 60) + '…' }; $o[$r.GetName($i)] = $v }; $rows += [pscustomobject]$o }
      $r.Close(); $rows }
    if ($Table) {
      & $q "SELECT * FROM [$Table] LIMIT $Limit" | Format-Table -AutoSize | Out-String -Width 400
    } else {
      foreach ($t in (& $q "SELECT name FROM sqlite_master WHERE type='table' ORDER BY name")) {
        $n = (& $q "SELECT COUNT(*) AS n FROM [$($t.name)]").n
        '{0,-28} {1,8}' -f $t.name, $n
      }
    }
  } finally { $conn.Close() }
}
