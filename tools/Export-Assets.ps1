<#
.SYNOPSIS
  Экспорт ассетов установленной игры (текстуры, материалы) в проект Unity через AssetRipper — для изучения материалов и моделей.
.DESCRIPTION
  AssetRipper 2.0.0 скачивается с github.com/AssetRipper (SHA-256 из релиза) в tools\assetripper\, запускается
  без окна (--headless) на локальном порту, загружает папку игры и экспортирует «Unity project» в extracted\assetripper
  (около 2 ГБ, ~1 минута). Обе папки — в .gitignore: ассеты игры не распространяются. Папка игры только читается.
.EXAMPLE
  .\tools\Export-Assets.ps1 -GamePath D:\CardLife-Restoration\game
#>
param(
  [string] $GamePath = (Join-Path $PSScriptRoot '..\game'),
  [string] $OutDir = (Join-Path $PSScriptRoot '..\extracted\assetripper'),
  [int] $Port = 5123
)
$ErrorActionPreference = 'Stop'
$GamePath = (Resolve-Path $GamePath).Path
$ver = '2.0.0'
$sha = '9a7ef0e7c5c3ea5b90b4e6d855e2d98d5f7ec8c3f9e26fccbc194c6a7b01baf7'
$dir = Join-Path $PSScriptRoot 'assetripper'
$exe = Join-Path $dir "$ver\AssetRipper.GUI.Free.exe"

if (-not (Test-Path $exe)) {
  New-Item -ItemType Directory -Force $dir | Out-Null
  $zip = Join-Path $dir 'AssetRipper_win_x64.zip'
  Write-Host "Скачиваю AssetRipper $ver..."
  [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
  Invoke-WebRequest "https://github.com/AssetRipper/AssetRipper/releases/download/$ver/AssetRipper_win_x64.zip" -OutFile $zip -UseBasicParsing
  $h = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
  if ($h -ne $sha) { Remove-Item $zip; throw "SHA-256 AssetRipper не совпадает: $h" }
  Expand-Archive $zip (Join-Path $dir $ver) -Force
}

New-Item -ItemType Directory -Force $OutDir | Out-Null
$OutDir = (Resolve-Path $OutDir).Path
$log = Join-Path $env:TEMP 'assetripper-export.log'
if (Test-Path $log) { Remove-Item $log }
$p = Start-Process $exe -ArgumentList '--headless', '--port', $Port, '--log-path', $log -PassThru -WindowStyle Hidden
try {
  $base = "http://localhost:$Port"
  for ($i = 0; $i -lt 30; $i++) { try { Invoke-WebRequest $base -UseBasicParsing | Out-Null; break } catch { Start-Sleep 1 } }

  # Ответ — редирект 302 на главную; ждём строку в логе, а не ответ.
  function Send-Form([string] $path, [string] $value) {
    try { Invoke-WebRequest "$base$path" -Method Post -Body @{ Path = $value } -UseBasicParsing -MaximumRedirection 0 -TimeoutSec 3600 | Out-Null } catch { }
  }
  function Wait-Log([string] $text, [int] $seconds) {
    for ($i = 0; $i -lt $seconds; $i++) {
      if ((Test-Path $log) -and (Select-String $log -Pattern $text -SimpleMatch -Quiet)) { return }
      Start-Sleep 1
    }
    throw "AssetRipper: не дождался «$text» (лог: $log)"
  }

  Write-Host "Загрузка $GamePath..."
  Send-Form '/LoadFolder' $GamePath
  Wait-Log 'Finished processing assets' 900
  Write-Host "Экспорт в $OutDir..."
  Send-Form '/Export/UnityProject' $OutDir
  Wait-Log 'Finished post-export' 1800
}
finally { Stop-Process -Id $p.Id -ErrorAction SilentlyContinue }

$idx = Join-Path $OutDir 'ExportedProject\guid-index.tsv'
if (Test-Path $idx) { Remove-Item $idx }   # индекс guid → файл пересоберёт CardLife.Core (UnityMaterials)
Write-Host "Готово: $OutDir"
