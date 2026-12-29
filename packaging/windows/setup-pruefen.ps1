# Probiert das Setup auf dem Bau-Rechner aus: installieren, Verknüpfung, Programm starten, Vollbild (F11), entfernen.
# Ohne Einstellungen startet das Programm ohne Rufzeichen und meldet sich deshalb nirgends an.
param([string]$Setup, [string]$Shots)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Shots | Out-Null
$desk = [Environment]::GetFolderPath('Desktop'); New-Item -ItemType Directory -Force $desk | Out-Null
$p = Start-Process $Setup '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER' -Wait -PassThru
if ($p.ExitCode -ne 0) { throw "Setup endete mit $($p.ExitCode)" }
$lnk = Join-Path $desk 'RTTY FT-991A Edition.lnk'
if (!(Test-Path $lnk)) { throw 'Desktop-Verknüpfung fehlt' }
$l = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
"Verknüpfung: $($l.TargetPath)  Symbol: $($l.IconLocation)"
if (!(Test-Path $l.TargetPath) -or !(Test-Path (($l.IconLocation -split ',')[0]))) { throw 'Verknüpfung zeigt ins Leere' }
$dir = Split-Path $l.TargetPath
foreach ($f in 'rttyeng.dll', 'portaudio.dll', 'LICENSE.txt') { if (!(Test-Path "$dir\$f")) { throw "$f fehlt" } }
$u = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{B4E0B1C7-5B0F-4C0E-9B0A-2F5D6C1E7A91}_is1'
"Programmliste: $($u.DisplayName) | $($u.Publisher) | $($u.DisplayVersion)"

# Der Bau-Rechner hat nur 1024x768, das Fenster braucht aber mindestens 1100 Punkte Breite
Set-DisplayResolution -Width 1920 -Height 1080 -Force; Start-Sleep 2
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type 'using System; using System.Runtime.InteropServices; public static class W { [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Ri, B; } [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); }'
$scr = [Windows.Forms.Screen]::PrimaryScreen.Bounds
function Shot($name) {
  $b = New-Object Drawing.Bitmap $scr.Width, $scr.Height
  [Drawing.Graphics]::FromImage($b).CopyFromScreen(0, 0, 0, 0, $b.Size); $b.Save("$Shots\$name.png")
  # leeres Fenster erkennen: die Oberfläche hat viele verschiedene Farben
  $f = @{}; for ($x = 300; $x -lt $scr.Width - 300; $x += 7) { for ($y = 150; $y -lt $scr.Height - 150; $y += 7) { $f[$b.GetPixel($x, $y).ToArgb()] = 1 } }
  Write-Host "Bild ${name}: $($f.Count) Farben"; if ($f.Count -lt 40) { throw "Bild $name ist leer" }
}
function Rect($h) { $r = New-Object W+R; [void][W]::GetWindowRect($h, [ref]$r); $r }
$app = Start-Process $l.TargetPath -PassThru
for ($i = 0; $i -lt 40 -and $app.MainWindowHandle -eq 0; $i++) { Start-Sleep -Milliseconds 500; $app.Refresh() }
Start-Sleep 4; $app.Refresh()
if ($app.HasExited) { throw "Programm beendet sich mit $($app.ExitCode)" }
"Fenster: $($app.MainWindowTitle)"
$h = $app.MainWindowHandle; $vor = Rect $h; Shot 'fenster'
[void][W]::SetForegroundWindow($h); Start-Sleep 1
[Windows.Forms.SendKeys]::SendWait('{F11}'); Start-Sleep 2; $voll = Rect $h; Shot 'vollbild'
"Bildschirm $($scr.Width)x$($scr.Height), Fenster $($vor.L),$($vor.T)-$($vor.Ri),$($vor.B), Vollbild $($voll.L),$($voll.T)-$($voll.Ri),$($voll.B)"
if ($voll.L -ne 0 -or $voll.T -ne 0 -or $voll.Ri -ne $scr.Width -or $voll.B -ne $scr.Height) { throw 'F11 füllt den Bildschirm nicht' }
[Windows.Forms.SendKeys]::SendWait('{F11}'); Start-Sleep 2; $nach = Rect $h
if ("$($nach.L) $($nach.T) $($nach.Ri) $($nach.B)" -ne "$($vor.L) $($vor.T) $($vor.Ri) $($vor.B)") { throw "Fenster kommt nicht an seinen Platz zurück: $($nach.L),$($nach.T)-$($nach.Ri),$($nach.B)" }
[void]$app.CloseMainWindow(); if (!$app.WaitForExit(15000)) { throw 'Programm schließt nicht' }
$cfg = "$env:APPDATA\RTTY-FT991A"
Get-Content "$cfg\rtty-log.txt"
if (Select-String -Path "$cfg\rtty-log.txt" -Pattern 'FEHL' -CaseSensitive -Quiet) { throw 'Fehler im Protokoll' }
Get-Content "$cfg\settings.json" | Select-String 'Win[WHXY]|FullScreen'

& "$PSScriptRoot\fenster-pruefen.ps1" -Exe $l.TargetPath

Start-Process "$dir\unins000.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -Wait
for ($i = 0; $i -lt 20 -and (Test-Path $l.TargetPath); $i++) { Start-Sleep 1 }
if (Test-Path $l.TargetPath) { throw 'Programm wurde nicht entfernt' }
if (!(Test-Path "$cfg\settings.json")) { throw 'Einstellungen wurden mit entfernt' }
'Setup in Ordnung'
