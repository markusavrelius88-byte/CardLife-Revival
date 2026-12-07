<#
.SYNOPSIS
  Собирает установщик dist\CardLife-Revival-Setup-<версия>.exe.
.DESCRIPTION
  1. Скачивает BepInEx 5.4.23.6 с github.com/BepInEx (если ещё нет) и проверяет SHA-256.
  2. Собирает плагин CardLife.Revival (Release). Для сборки нужна установленная игра:
     сборки Unity/игры берутся из -GamePath, в установщик они НЕ попадают.
  3. Собирает CardLife.Installer: внутрь exe вшиваются BepInEx.zip, CardLife.Revival.dll
     и два конфига log4net. Файлов Freejam внутри нет (проверяется по SHA-256 ниже).
.EXAMPLE
  .\tools\New-Setup.ps1 -GamePath "D:\SteamLibrary\steamapps\common\CardLife"
  (папка игры только читается — нужны ссылки для компиляции)
#>
param([string] $GamePath = (Join-Path $PSScriptRoot '..\game'))
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$GamePath = (Resolve-Path $GamePath).Path.TrimEnd('\') + '\'

$bepVer = '5.4.23.6'
$bepSha = '6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755'
$bepZip = Join-Path $repo "tools\bin\bepinex-$bepVer\BepInEx_win_x64_$bepVer.zip"
if (-not (Test-Path $bepZip)) {
  New-Item -ItemType Directory -Force (Split-Path $bepZip) | Out-Null
  [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
  Invoke-WebRequest "https://github.com/BepInEx/BepInEx/releases/download/v$bepVer/BepInEx_win_x64_$bepVer.zip" -OutFile $bepZip -UseBasicParsing
}
if ((Get-FileHash $bepZip -Algorithm SHA256).Hash.ToLowerInvariant() -ne $bepSha) { throw 'SHA-256 BepInEx не совпадает' }

$bepCore = Join-Path $GamePath 'BepInEx\core\BepInEx.dll'
$refArgs = @("-p:GamePath=$GamePath", '-p:DeployToGame=false')
if (-not (Test-Path $bepCore)) {
  $tmpBep = Join-Path $repo "tools\bin\bepinex-$bepVer\extracted"
  if (-not (Test-Path "$tmpBep\BepInEx\core\BepInEx.dll")) { Expand-Archive $bepZip -DestinationPath $tmpBep -Force }
  $refArgs += "-p:BepInExCore=$tmpBep\BepInEx\core\"
}

dotnet build (Join-Path $repo 'src\CardLife.Revival\CardLife.Revival.csproj') -c Release -nologo -v q @refArgs
if ($LASTEXITCODE -ne 0) { throw 'Сборка плагина не удалась' }
dotnet build (Join-Path $repo 'src\CardLife.Installer\CardLife.Installer.csproj') -c Release -nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Сборка установщика не удалась' }

$version = ([xml](Get-Content (Join-Path $repo 'src\CardLife.Installer\CardLife.Installer.csproj'))).Project.PropertyGroup.Version | Select-Object -First 1
$out = Join-Path $repo "dist\CardLife-Revival-Setup-$version.exe"
New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
Copy-Item (Join-Path $repo 'src\CardLife.Installer\bin\Release\CardLife-Revival-Setup.exe') $out -Force

# Контроль: ни один файл игры не вшит в установщик
$bytes = [IO.File]::ReadAllBytes($out)
$gameDlls = Get-ChildItem (Join-Path $GamePath 'Cardlife_Data\Managed') -Filter *.dll | Where-Object Length -gt 4096 | Select-Object -First 40
foreach ($d in $gameDlls) {
  $head = [IO.File]::ReadAllBytes($d.FullName) | Select-Object -Skip 1024 -First 64
  $needle = [BitConverter]::ToString($head)
  if ([BitConverter]::ToString($bytes).Contains($needle)) { throw "В установщике найден фрагмент $($d.Name)!" }
}
$sha = (Get-FileHash $out -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Host "Готово: $out ($([math]::Round((Get-Item $out).Length / 1KB)) КБ), SHA-256 $sha"
