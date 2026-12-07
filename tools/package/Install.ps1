<#
.SYNOPSIS
  Ставит CardLife Revival в папку игры CardLife: BepInEx 5 (скачивается с GitHub, проверяется SHA-256),
  конфиги log4net (логи в папку Logs вместо сервера Freejam) и готовый плагин из этого архива.
.DESCRIPTION
  Файлов игры в архиве нет: нужна своя установленная CardLife 1.0.62.02.
  Лучше ставить в копию игры (robocopy), а не в папку Steam: Steam при проверке файлов вернёт конфиги log4net.
  Для папки Steam нужен ключ -AllowSteamFolder. Заменённые файлы сохраняются рядом как *.orig.
.EXAMPLE
  .\Install.ps1 -GamePath "D:\Games\CardLife"
#>
param(
  [Parameter(Mandatory = $true)] [string] $GamePath,
  [switch] $AllowSteamFolder
)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$GamePath = (Resolve-Path $GamePath).Path

if (-not (Test-Path (Join-Path $GamePath 'Cardlife.exe'))) { throw "В $GamePath нет Cardlife.exe — укажите папку игры." }
if ($GamePath -match '\\steamapps\\common\\' -and -not $AllowSteamFolder) {
  throw "Это папка Steam. Лучше сделайте копию: robocopy `"$GamePath`" `"D:\Games\CardLife`" /E — и ставьте туда. Или добавьте -AllowSteamFolder."
}
$managed = Join-Path $GamePath 'Cardlife_Data\Managed\Assembly-CSharp.dll'
if (-not (Test-Path $managed)) { throw "Не найдена $managed — это точно CardLife?" }

# 1. BepInEx 5 (тот же выпуск и хэш, что в репозитории проекта)
$bepVer = '5.4.23.6'
$bepSha = '6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755'
if (-not (Test-Path (Join-Path $GamePath 'BepInEx\core\BepInEx.dll'))) {
  $zip = Join-Path $env:TEMP "BepInEx_win_x64_$bepVer.zip"
  if (-not (Test-Path $zip)) {
    Write-Host "Скачиваю BepInEx $bepVer с github.com/BepInEx..."
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest "https://github.com/BepInEx/BepInEx/releases/download/v$bepVer/BepInEx_win_x64_$bepVer.zip" -OutFile $zip -UseBasicParsing
  }
  $hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
  if ($hash -ne $bepSha) { Remove-Item $zip; throw "SHA-256 BepInEx не совпадает ($hash): файл удалён, запустите ещё раз." }
  Expand-Archive $zip -DestinationPath $GamePath -Force
  Write-Host "BepInEx $bepVer установлен."
} else { Write-Host 'BepInEx уже установлен.' }

# 2. log4net: логи в Logs\ вместо UDP на logs.freejamgames.com
foreach ($f in 'Log4NetClient.config', 'Log4NetServer.config') {
  $dst = Join-Path $GamePath $f
  if ((Test-Path $dst) -and -not (Test-Path "$dst.orig")) { Copy-Item $dst "$dst.orig" }
  Copy-Item (Join-Path $here "GameFiles\$f") $dst -Force
}
New-Item -ItemType Directory -Force (Join-Path $GamePath 'Logs') | Out-Null

# 3. Плагин
$plugins = Join-Path $GamePath 'BepInEx\plugins\CardLife.Revival'
New-Item -ItemType Directory -Force $plugins | Out-Null
Copy-Item (Join-Path $here 'plugin\*') $plugins -Force
Write-Host "Плагин: $plugins"

Write-Host ''
Write-Host 'Готово. Запускайте Cardlife.exe из этой папки (launcher.exe и Steam не нужны).'
Write-Host 'Настройки появятся после первого запуска: BepInEx\config\cardlife.revival.cfg'
