# Instala la beta, la abre, comprueba que solo hay una ventana y la desinstala.
param([string]$Setup, [string]$Out)
$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force $Out | Out-Null
function Check($ok, $text) { if ($ok) { "OK     $text" } else { throw "FALLA  $text" } }
$dir = "$env:LOCALAPPDATA\Programs\IceGloo Beta"; $exe = "$dir\IceGloo.exe"; $datos = "$env:LOCALAPPDATA\IceGloo Beta"
function Fallos { if (Test-Path "$datos\fallos.txt") { Get-Content "$datos\fallos.txt" -Raw; throw "FALLA  la app apuntó errores" } }
$clave = "HKCU:\Software\Classes\icegloo\shell\open\command"
New-Item $clave -Force | Out-Null; Set-ItemProperty $clave "(default)" '"C:\otra\IceGloo.exe" "%1"' # como si estuviera la 2.0.0

$p = Start-Process $Setup -ArgumentList "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART" -Wait -PassThru
Check ($p.ExitCode -eq 0) "se instala"
Check (Test-Path $exe) "existe el programa ($([int]((Get-ChildItem $dir -Recurse | Measure-Object Length -Sum).Sum / 1MB)) MB instalado)"

$sh = New-Object -ComObject WScript.Shell
Check ($sh.CreateShortcut([Environment]::GetFolderPath("Programs") + "\IceGloo Beta.lnk").IconLocation -match "iceberg.ico") "el acceso del menú Inicio lleva el icono nuevo"
$barra = "$env:APPDATA\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"; New-Item $barra -ItemType Directory -Force | Out-Null # como si estuviera anclada desde una beta anterior
$l = $sh.CreateShortcut("$barra\IceGloo Beta.lnk"); $l.TargetPath = $exe; $l.Save(); $l = $sh.CreateShortcut("$barra\Otro.lnk"); $l.TargetPath = "$env:WINDIR\notepad.exe"; $l.Save()

$reloj = [Diagnostics.Stopwatch]::StartNew(); $primera = Start-Process $exe -PassThru
while ($primera.MainWindowHandle -eq 0 -and $reloj.Elapsed.TotalSeconds -lt 40 -and !$primera.HasExited) { Start-Sleep -Milliseconds 50; $primera.Refresh() }
if ($primera.HasExited -or $primera.MainWindowHandle -eq 0) { "Código de salida: $($primera.ExitCode)"; Get-ChildItem $dir -Filter *.pri | Select-Object Name, Length | Format-Table; if (Test-Path "$datos\fallos.txt") { Get-Content "$datos\fallos.txt" -Raw }; Get-WinEvent -FilterHashtable @{LogName = "Application"; Level = 2 } -MaxEvents 4 -ErrorAction SilentlyContinue | Format-List Message }
Check ($primera.MainWindowHandle -ne 0 -and !$primera.HasExited) "se abre la ventana en $([int]$reloj.ElapsedMilliseconds) ms"
Start-Sleep 6
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$b = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $img = New-Object Drawing.Bitmap $b.Width, $b.Height; [Drawing.Graphics]::FromImage($img).CopyFromScreen(0, 0, 0, 0, $b.Size); $img.Save("$Out\90-instalada.jpg", [Drawing.Imaging.ImageFormat]::Jpeg)
$primera.Refresh(); Check (!$primera.HasExited -and $primera.MainWindowTitle -eq "IceGloo") "sigue abierta ($([int]($primera.WorkingSet64 / 1MB)) MB de memoria)"
Fallos

$l = $sh.CreateShortcut("$barra\IceGloo Beta.lnk"); Check ($l.IconLocation -match "iceberg.ico" -and $l.TargetPath -eq $exe) "lo anclado en la barra de tareas pasa al icono nuevo"
Check ($sh.CreateShortcut("$barra\Otro.lnk").IconLocation -notmatch "iceberg") "no toca lo anclado de otros programas"
Remove-Item "$barra\IceGloo Beta.lnk", "$barra\Otro.lnk"

$segunda = Start-Process $exe -ArgumentList "icegloo://login?code=prueba12345678" -PassThru
Check ($segunda.WaitForExit(15000)) "la segunda copia le pasa el enlace y se cierra"
Start-Sleep 3; $primera.Refresh(); Check (!$primera.HasExited) "la primera sigue abierta"
[Drawing.Graphics]::FromImage($img).CopyFromScreen(0, 0, 0, 0, $b.Size); $img.Save("$Out\91-enlace.jpg", [Drawing.Imaging.ImageFormat]::Jpeg)
$arranque = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
Check ((Get-ItemProperty $arranque)."Avisos de IceGloo Beta" -match "IceGloo.exe`" --avisar") "mirará si hay versión nueva al encender"
$mira = Start-Process $exe -ArgumentList "--avisar" -PassThru
Check ($mira.WaitForExit(200000) -and $mira.ExitCode -eq 0) "lo mira sin abrir la app y se cierra"
$primera.CloseMainWindow() | Out-Null
Check ($primera.WaitForExit(15000)) "se cierra bien"
Check ((Get-Content "$datos\ajustes.json" -Raw) -match '"ventana"') "recuerda la ventana"
Fallos

Start-Process "$dir\unins000.exe" -ArgumentList "/VERYSILENT", "/SUPPRESSMSGBOXES" -Wait; Start-Sleep 4
Check (!(Test-Path $exe)) "se desinstala"
Check (!(Get-ItemProperty $arranque)."Avisos de IceGloo Beta") "no deja nada en el arranque"
Check (!(Test-Path $datos)) "no deja datos de la cuenta"
Check ((Get-ItemProperty $clave)."(default)" -match "otra") "respeta el enlace de la 2.0.0"
Remove-Item "HKCU:\Software\Classes\icegloo" -Recurse
