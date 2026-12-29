# Minimieren und Zurückholen: Danach muss das Fenster an seinem Platz stehen und weiter zeichnen (die Uhr oben läuft).
param([string]$Exe)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Set-DisplayResolution -Width 1920 -Height 1080 -Force; Start-Sleep 2
Add-Type 'using System; using System.Runtime.InteropServices; public static class F { [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Ri, B; }
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h); [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
[DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, UIntPtr e);
[DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint t, out IntPtr r); }'
$script:fehler = @()
function Platz { $r = New-Object F+R; [void][F]::GetWindowRect($h, [ref]$r); "$($r.L),$($r.T)-$($r.Ri),$($r.B)" }
function Bild {
  $r = New-Object F+R; [void][F]::GetWindowRect($h, [ref]$r)
  $l = [Math]::Max(0, $r.L); $t = [Math]::Max(0, $r.T); $w = [Math]::Min(1920, $r.Ri) - $l; $hh = [Math]::Min(1080, $r.B) - $t
  if ($w -le 0 -or $hh -le 0) { return $null }
  $b = New-Object Drawing.Bitmap $w, $hh; [Drawing.Graphics]::FromImage($b).CopyFromScreen($l, $t, 0, 0, $b.Size)
  $m = New-Object IO.MemoryStream; $b.Save($m, [Drawing.Imaging.ImageFormat]::Bmp); [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($m.ToArray()))
}
# Zeichnet das Fenster noch? Drei Bilder im Abstand von je 1,3 s; die Uhr ändert sich jede Sekunde
function Lebt { $a = 1..3 | ForEach-Object { Bild; Start-Sleep -Milliseconds 1300 }; ($a | Select-Object -Unique).Count -ge 3 }
function Antwortet { $x = [IntPtr]::Zero; [F]::SendMessageTimeout($h, 0, 0, 0, 2, 3000, [ref]$x) -ne 0 }
function Pruefe($name, $soll) {
  $ist = Platz; $lebt = Lebt; $ok = $lebt -and $ist -eq $soll
  Write-Host ("{0} {1}: Fenster {2} (soll {3}), zeichnet: {4}, Programm antwortet: {5}" -f $(if ($ok) { 'ok    ' } else { 'FEHLER' }), $name, $ist, $soll, $lebt, (Antwortet))
  if (!$ok) { $script:fehler += $name }
}
function Zurueck { if (![F]::IsIconic($h)) { Write-Host 'FEHLER nicht minimiert'; $script:fehler += 'minimieren' }; [void][F]::PostMessage($h, 0x112, 0xF120, 0); Start-Sleep 2 }   # wie ein Klick in der Windows-Leiste
function WinD { foreach ($k in @(0x5B, 0), @(0x44, 0), @(0x44, 2), @(0x5B, 2)) { [F]::keybd_event($k[0], 0, $k[1], [UIntPtr]::Zero); Start-Sleep -Milliseconds 50 }; Start-Sleep 2 }
function Taste($t) { [void][F]::SetForegroundWindow($h); Start-Sleep -Milliseconds 300; [Windows.Forms.SendKeys]::SendWait($t); Start-Sleep 2 }
function System($c) { [void][F]::PostMessage($h, 0x112, $c, 0); Start-Sleep 2 }

$app = Start-Process $Exe -PassThru
for ($i = 0; $i -lt 40 -and $app.MainWindowHandle -eq 0; $i++) { Start-Sleep -Milliseconds 500; $app.Refresh() }
Start-Sleep 5; $app.Refresh(); $h = $app.MainWindowHandle
$voll = '0,0-1920,1080'; $normal = Platz
Pruefe 'normales Fenster' $normal
System 0xF020; Zurueck; Pruefe 'normal, Minimieren über die Titelzeile' $normal
Taste '{F11}'; Pruefe 'Vollbild' $voll
System 0xF020; Zurueck; Pruefe 'Vollbild, Minimieren durch Windows' $voll
System 0xF020; Zurueck; Pruefe 'Vollbild, zum zweiten Mal' $voll
WinD; Zurueck; Pruefe 'Vollbild, Windows + D und Klick in der Leiste' $voll
WinD; WinD; Pruefe 'Vollbild, zweimal Windows + D' $voll
Taste '{F11}'; Pruefe 'F11 danach' $normal
System 0xF030; $max = Platz; Pruefe 'maximiert' $max
Taste '{F11}'; Pruefe 'maximiert, Vollbild' $voll
System 0xF020; Zurueck; Pruefe 'maximiert, Vollbild, Minimieren durch Windows' $voll
Taste '{F11}'; Pruefe 'F11 danach, maximiert' $max
System 0xF120; Pruefe 'wieder normal' $normal
[void]$app.CloseMainWindow(); if (!$app.WaitForExit(10000)) { $app.Kill(); $script:fehler += 'schließen' }
if ($script:fehler.Count) { $t = 'Fehler: ' + ($script:fehler -join '; '); throw $t } else { Write-Host 'Fensterprüfung in Ordnung' }
