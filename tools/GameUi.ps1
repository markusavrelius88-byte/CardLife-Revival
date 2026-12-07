<#
.SYNOPSIS
  Простая автоматизация окна игры для ручных тестов: снимок окна и клик по координатам
  внутри окна. Только для локальной отладки.
.EXAMPLE
  . .\tools\GameUi.ps1; Save-GameShot C:\tmp\a.png; Invoke-GameClick 220 297
#>
Add-Type -AssemblyName System.Drawing
if (-not ('GameUiNative' -as [type]) -or -not [GameUiNative].GetMethod('SetWindowPos')) {
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class GameUiNative {
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint x, uint y, uint d, UIntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint f, UIntPtr e);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
}
'@
}

# Если запущено несколько клиентов: $Global:GameUiPid = <Id процесса> выбирает окно.
function Get-GameWindow([string] $Process = 'Cardlife') {
  $p = if ($Global:GameUiPid) { Get-Process -Id $Global:GameUiPid -ErrorAction Stop }
       else { Get-Process $Process -ErrorAction Stop | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1 }
  $r = New-Object GameUiNative+RECT
  [void][GameUiNative]::GetWindowRect($p.MainWindowHandle, [ref]$r)
  [pscustomobject]@{ Handle = $p.MainWindowHandle; L = $r.L; T = $r.T; W = $r.R - $r.L; H = $r.B - $r.T }
}

function Save-GameShot([string] $Path) {
  $w = Get-GameWindow
  # Снимается экран, а не окно: при нескольких клиентах окно сначала выводим наверх.
  [void][GameUiNative]::SetForegroundWindow($w.Handle)
  Start-Sleep -Milliseconds 400
  $bmp = New-Object Drawing.Bitmap $w.W, $w.H
  $g = [Drawing.Graphics]::FromImage($bmp)
  $g.CopyFromScreen($w.L, $w.T, 0, 0, $bmp.Size)
  $bmp.Save($Path); $g.Dispose(); $bmp.Dispose()
  $Path
}

# x, y — координаты на снимке окна (Save-GameShot)
function Invoke-GameClick([int] $X, [int] $Y) {
  $w = Get-GameWindow
  [void][GameUiNative]::SetForegroundWindow($w.Handle)
  Start-Sleep -Milliseconds 200
  [void][GameUiNative]::SetCursorPos($w.L + $X, $w.T + $Y)
  Start-Sleep -Milliseconds 150
  [GameUiNative]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)  # LEFTDOWN
  Start-Sleep -Milliseconds 80
  [GameUiNative]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)  # LEFTUP
}

# Удерживать левую кнопку мыши (копать, рубить) — курсор там, где его держит игра.
function Invoke-GameHold([int] $HoldMs = 3000) {
  $w = Get-GameWindow
  [void][GameUiNative]::SetForegroundWindow($w.Handle)
  Start-Sleep -Milliseconds 300
  [GameUiNative]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
  Start-Sleep -Milliseconds $HoldMs
  [GameUiNative]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
}

# Относительное движение мыши (поворот камеры) шагами, чтобы игра успела его прочитать.
function Move-GameMouse([int] $Dx, [int] $Dy, [int] $Steps = 10) {
  $w = Get-GameWindow
  [void][GameUiNative]::SetForegroundWindow($w.Handle)
  Start-Sleep -Milliseconds 200
  $sx = [int]($Dx / $Steps); $sy = [int]($Dy / $Steps)
  for ($i = 0; $i -lt $Steps; $i++) {
    [GameUiNative]::mouse_event(0x0001, [uint32]($sx -band 0xFFFFFFFF), [uint32]($sy -band 0xFFFFFFFF), 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 20
  }
}

function Send-GameKey([byte] $VirtualKey, [int] $HoldMs = 80) {
  $w = Get-GameWindow
  [void][GameUiNative]::SetForegroundWindow($w.Handle)
  Start-Sleep -Milliseconds 150
  [GameUiNative]::keybd_event($VirtualKey, 0, 0, [UIntPtr]::Zero)
  Start-Sleep -Milliseconds $HoldMs
  [GameUiNative]::keybd_event($VirtualKey, 0, 2, [UIntPtr]::Zero)
}

# Переместить окно (левый верхний угол в экранных координатах), размер не меняется.
function Move-GameWindow([int] $X, [int] $Y) {
  $w = Get-GameWindow
  [void][GameUiNative]::SetWindowPos($w.Handle, [IntPtr]::Zero, $X, $Y, 0, 0, 0x0001 -bor 0x0004)  # NOSIZE | NOZORDER
}