<#
.SYNOPSIS
  Собирает архив для установки CardLife Revival у другого игрока: готовый плагин, конфиги log4net, установщик,
  окно «Сохранения» и инструкция. Файлов игры в архиве нет: это проверяется сравнением хэшей с папкой игры.
.EXAMPLE
  .\tools\New-FriendPackage.ps1                       # dist\CardLife-Revival-<версия>.zip
  .\tools\New-FriendPackage.ps1 -NoManager            # без окна «Сохранения» (меньше архив)
#>
param(
  [string] $GamePath = (Join-Path $PSScriptRoot '..\game'),
  [switch] $NoManager
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$GamePath = (Resolve-Path $GamePath).Path

[xml] $proj = Get-Content (Join-Path $repo 'src\CardLife.Revival\CardLife.Revival.csproj')
$version = ($proj.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ }) | Select-Object -First 1
$stage = Join-Path $repo "dist\stage-$version"
$zip = Join-Path $repo "dist\CardLife-Revival-$version.zip"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force "$stage\plugin", "$stage\GameFiles" | Out-Null

# Плагин собирается против сборок из копии игры (они нужны только компилятору и в выход не копируются).
dotnet build (Join-Path $repo 'src\CardLife.Revival\CardLife.Revival.csproj') -c Release "-p:GamePath=$GamePath\" -p:DeployToGame=false -nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Сборка плагина не удалась' }
Copy-Item (Join-Path $repo 'src\CardLife.Revival\bin\Release\CardLife.Revival.dll') "$stage\plugin\"

Copy-Item (Join-Path $repo 'src\GameFiles\Log4Net*.config') "$stage\GameFiles\"
Copy-Item (Join-Path $PSScriptRoot 'package\*') $stage

if (-not $NoManager) {
  # Зависит от .NET 10 Desktop Runtime (иначе +150 МБ); игровых сборок не содержит.
  dotnet publish (Join-Path $repo 'src\CardLife.Manager\CardLife.Manager.csproj') -c Release -r win-x64 --self-contained false -o "$stage\Manager" -p:DebugType=none -nologo -v q
  if ($LASTEXITCODE -ne 0) { throw 'Публикация CardLife.Manager не удалась' }
}

# Проверка: ни одного файла игры (по имени или содержимому) и ни одной сборки, кроме наших и Microsoft/SQLite.
$gameHashes = @{}
# Log4Net*.config в копии — уже наши (установлены); оригиналы игры лежат рядом как *.orig и сравниваются.
Get-ChildItem $GamePath -Recurse -File -Include *.dll, *.exe, *.json, *.config, *.orig, *.txt, *.png, *.assets, *.resS |
  Where-Object { $_.FullName -notmatch '\\(BepInEx|Logs|Sandbox|Mods\\RevivalWorld)\\' -and $_.FullName -notmatch '\\Log4Net(Client|Server)\.config$' } |
  ForEach-Object { $gameHashes[(Get-FileHash $_.FullName -Algorithm SHA256).Hash] = $_.FullName.Substring($GamePath.Length + 1) }
$bad = @()
foreach ($f in Get-ChildItem $stage -Recurse -File) {
  $h = (Get-FileHash $f.FullName -Algorithm SHA256).Hash
  if ($gameHashes.ContainsKey($h)) { $bad += "$($f.Name) = файл игры $($gameHashes[$h])" }
  if ($f.Extension -eq '.dll' -and $f.Name -notmatch '^(CardLife\.|Microsoft\.|SQLitePCLRaw\.|e_sqlite3|System\.|K4os\.)') { $bad += "неожиданная сборка $($f.Name)" }
}
if ($bad) { throw "В пакет попало лишнее:`n$($bad -join "`n")" }

if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path "$stage\*" -DestinationPath $zip
Remove-Item $stage -Recurse -Force
$size = [math]::Round((Get-Item $zip).Length / 1MB, 1)
Write-Host "Готово: $zip ($size МБ). Файлов игры нет (проверено по SHA-256)."
