#!/bin/bash
# Abre el APK de verdad en un emulador. Uso: movil.sh app.apk carpeta app-debug.apk pruebas.apk
set -euo pipefail
APK="$1"; OUT="$2"; APP=com.icegloo.app.beta
mkdir -p "$OUT"
trap 'adb logcat -d > "$OUT/registro.txt" || true' EXIT
foto() { adb exec-out screencap -p > "$OUT/$1.png"; }
mira() { adb shell uiautomator dump /sdcard/ui.xml >/dev/null 2>&1 || true; adb shell cat /sdcard/ui.xml 2>/dev/null | sed 's/></>\n</g' || true; }
espera() {
  local ve boton
  for _ in $(seq 25); do
    ve=$(mira); if grep -q -- "$1" <<< "$ve"; then echo "OK  $2"; return; fi
    # El lanzador del emulador a veces se bloquea al arrancar y su aviso tapa la app.
    if grep -q "isn't responding" <<< "$ve" && ! grep -q "IceGloo.* isn't responding" <<< "$ve"; then
      boton=$(grep 'text="Wait"' <<< "$ve" | grep -o 'bounds="[^"]*"' | grep -oE '[0-9]+' | tr '\n' ' ' || true)
      if [ -n "$boton" ]; then read -r x1 y1 x2 y2 <<< "$boton"; adb shell input tap $(((x1 + x2) / 2)) $(((y1 + y2) / 2)); fi
    fi
    sleep 2
  done
  foto fallo; echo "FALLA  $2. En pantalla:"; mira | grep -oE 'package="[^"]*"|(text|content-desc)="[^"]+"' | sort -u | head -30
  adb shell dumpsys window | grep -E "mCurrentFocus|mFocusedApp" || true
  adb logcat -d | grep -E "FATAL|ANR in|AndroidRuntime|uiautomator|UiAutomation" | tail -30 || true
  exit 1
}
toca() {
  local caja; caja=$(mira | grep -- "$1" | tail -1 | grep -o 'bounds="[^"]*"' | grep -oE '[0-9]+' | tr '\n' ' ')
  [ -n "$caja" ] || { foto fallo; echo "FALLA  no aparece $1"; exit 1; }
  set -- $caja; adb shell input tap $((($1 + $3) / 2)) $((($2 + $4) / 2)); sleep 1
}
# Los avisos de otras apps del emulador taparían la nuestra. Los fallos de IceGloo se buscan al final en el registro.
adb shell settings put global hide_error_dialogs 1
# Recién encendido, el emulador tarda en tener internet.
for _ in $(seq 40); do if adb shell dumpsys connectivity | grep -q "VALIDATED"; then break; fi; sleep 2; done
adb install -r "$APK"
adb shell am start -W -n $APP/com.icegloo.app.MainActivity
espera "Comenzar gratis" "se abre la portada"; foto 1-portada
toca "Ya tengo cuenta"
espera "Bienvenido a IceGloo" "se abre el acceso"
toca 'content-desc="Correo electrónico"'; adb shell input text "prueba@icegloo.invalid"
toca 'content-desc="Contraseña"'; adb shell input text "esto-no-existe-123"
adb shell input keyevent 66
espera "Revisa el correo" "el servidor responde y se explica el error"; foto 2-acceso
adb shell am start -W -a android.intent.action.VIEW -d "icegloo://login?code=prueba-1234567890" $APP
espera "ya no es válido" "un enlace caducado se explica"; foto 3-enlace
adb shell am start -W -a android.intent.action.VIEW -d "icegloo://login?error=access_denied" $APP
espera "No se completó" "volver sin código se explica"
adb shell input keyevent KEYCODE_BACK; sleep 1; adb shell input keyevent KEYCODE_BACK; sleep 2
# El aviso de versiones con la app cerrada: está programado y se ejecuta sin romperse.
adb shell dumpsys jobscheduler | grep "$APP/com.icegloo.app.AvisoDeVersion" > /dev/null || { echo "FALLA  el aviso de versiones no está programado"; exit 1; }
adb shell cmd jobscheduler run -f $APP 1; sleep 6; echo "OK  el aviso de versiones se ejecuta"
if adb logcat -d | grep -qE "FATAL EXCEPTION|ANR in $APP"; then echo "FALLA  la app se cerró o se bloqueó"; exit 1; fi
echo "OK  sin cierres"

# El visor de páginas, con la WebView de este Android.
adb install -r "$3"; adb install -r "$4"
adb shell am instrument -w com.icegloo.app.test/androidx.test.runner.AndroidJUnitRunner | tee "$OUT/visor.txt"
grep -q "OK (6 tests)" "$OUT/visor.txt" || { adb logcat -d | grep -i "chromium" | tail -20; echo "FALLA  el visor"; exit 1; }
