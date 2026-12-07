param(
  [Parameter(Mandatory=$true)][string]$View,
  [Parameter(Mandatory=$true)][string]$Out
)
$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class WinCap {
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
"@

$root = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $root "src\PresuElec\bin\Debug\net8.0-windows\PresuElec.exe"
$env:PRESUELEC_DATA_DIR = Join-Path $env:TEMP "presuelec_qa"
$p = Start-Process -FilePath $exe -ArgumentList "--view=$View" -PassThru
try {
  $hwnd = [IntPtr]::Zero
  for ($i = 0; $i -lt 60; $i++) {
    Start-Sleep -Milliseconds 250
    $p.Refresh()
    if ($p.HasExited) { throw "La app terminó con código $($p.ExitCode)" }
    if ($p.MainWindowHandle -ne [IntPtr]::Zero) { $hwnd = $p.MainWindowHandle; break }
  }
  if ($hwnd -eq [IntPtr]::Zero) { throw "No se obtuvo ventana" }
  Start-Sleep -Milliseconds 1800
  [WinCap]::SetForegroundWindow($hwnd) | Out-Null
  Start-Sleep -Milliseconds 300

  $r = New-Object WinCap+RECT
  [WinCap]::GetWindowRect($hwnd, [ref]$r) | Out-Null
  $w = $r.Right - $r.Left; $h = $r.Bottom - $r.Top
  $bmp = New-Object System.Drawing.Bitmap($w, $h)
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $hdc = $g.GetHdc()
  $ok = [WinCap]::PrintWindow($hwnd, $hdc, 2)
  $g.ReleaseHdc($hdc)
  $g.Dispose()
  $bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
  $bmp.Dispose()
  Write-Output "capturado $View -> $Out ($w x $h) ok=$ok"
}
finally {
  if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; Start-Sleep -Milliseconds 600 }
  if (-not $p.HasExited) { $p.Kill() }
}
