# Escribe las capturas en el registro para poder verlas sin descargar nada.
param([string]$Carpeta)
Get-ChildItem $Carpeta -Filter *.jpg -ErrorAction SilentlyContinue | ForEach-Object {
  $t = [Convert]::ToBase64String([IO.File]::ReadAllBytes($_.FullName)); "IMG> $($_.BaseName)"
  for ($i = 0; $i -lt $t.Length; $i += 8000) { "IMG= " + $t.Substring($i, [Math]::Min(8000, $t.Length - $i)) }
}
