<#
.SYNOPSIS
  Ставит CardLife Revival в КОПИЮ игры: BepInEx 5 (с проверкой SHA-256),
  локальные конфиги log4net и собранный плагин.
.DESCRIPTION
  Оригинальная папка Steam не изменяется: скрипт откажется работать с путём,
  содержащим steamapps\common. Заменённые файлы игры сохраняются рядом с суффиксом .orig.
.EXAMPLE
  .\tools\Install-Revival.ps1 -GamePath D:\CardLife-Restoration\game
#>
param(
  [string] $GamePath = (Join-Path $PSScriptRoot '..\game'),
  [switch] $SkipBuild
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$GamePath = (Resolve-Path $GamePath).Path

if ($GamePath -match '\\steamapps\\common\\') { throw "Отказ: $GamePath похоже на оригинальную папку Steam. Работайте с копией." }
if (-not (Test-Path (Join-Path $GamePath 'Cardlife.exe'))) { throw "В $GamePath нет Cardlife.exe" }

# 1. BepInEx 5
$bepVer = '5.4.23.6'
$bepSha = '6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755'
$bepDir = Join-Path $repo "tools\bin\bepinex-$bepVer"
$bepZip = Join-Path $bepDir "BepInEx_win_x64_$bepVer.zip"
if (-not (Test-Path $bepZip)) {
  New-Item -ItemType Directory -Force $bepDir | Out-Null
  Write-Host "Скачиваю BepInEx $bepVer..."
  Invoke-WebRequest "https://github.com/BepInEx/BepInEx/releases/download/v$bepVer/BepInEx_win_x64_$bepVer.zip" -OutFile $bepZip -Headers @{ 'User-Agent' = 'generic-client' }
}
$hash = (Get-FileHash $bepZip -Algorithm SHA256).Hash.ToLowerInvariant()
if ($hash -ne $bepSha) { throw "SHA-256 BepInEx не совпадает: $hash" }
if (-not (Test-Path (Join-Path $GamePath 'BepInEx\core\BepInEx.dll'))) {
  Expand-Archive $bepZip -DestinationPath $GamePath -Force
  Write-Host "BepInEx $bepVer установлен"
} else { Write-Host "BepInEx уже установлен" }

# 2. log4net: локальные файлы вместо UDP
foreach ($f in 'Log4NetClient.config', 'Log4NetServer.config') {
  $dst = Join-Path $GamePath $f
  if ((Test-Path $dst) -and -not (Test-Path "$dst.orig")) { Copy-Item $dst "$dst.orig" }
  Copy-Item (Join-Path $repo "src\GameFiles\$f") $dst -Force
}
New-Item -ItemType Directory -Force (Join-Path $GamePath 'Logs') | Out-Null
Write-Host "log4net -> $GamePath\Logs"

# 3. Плагин
if (-not $SkipBuild) {
  dotnet build (Join-Path $repo 'src\CardLife.Revival\CardLife.Revival.csproj') -c Release "-p:GamePath=$GamePath\"
  if ($LASTEXITCODE -ne 0) { throw 'Сборка плагина не удалась' }
}
Write-Host 'Готово. Запуск: Cardlife.exe (без launcher.exe).'
