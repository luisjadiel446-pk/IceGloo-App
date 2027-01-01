#!/bin/bash
# Deja en apple/salida el .dmg del Mac y el .ipa del iPhone, y comprueba que están bien.
set -euo pipefail
cd "$(dirname "$0")/salida"
falla() { echo "FALLA $*"; exit 1; }
MAC=dd/Build/Products/Release/IceGloo.app; IOS=dd/Build/Products/Release-iphoneos/IceGloo.app
[ "$(lipo -archs $MAC/Contents/MacOS/IceGloo | tr ' ' '\n' | sort | xargs)" = "arm64 x86_64" ] || falla "no vale para todos los Mac"
for a in "$MAC/Contents/Resources" "$IOS"; do for f in visor/visor.html extensiones/seccion Assets.car Inter-Bold.ttf; do [ -e "$a/$f" ] || falla "falta $f en $a"; done; done
for b in $MAC/Contents/MacOS/IceGloo $IOS/IceGloo; do if strings "$b" | grep -q "Laberinto de hielo"; then falla "$b lleva datos de muestra"; fi; done
codesign --force --deep --options runtime --sign - "$MAC"; codesign --verify --deep --strict "$MAC"

rm -rf dmg Payload IceGloo.dmg IceGloo.ipa; mkdir dmg Payload
ditto $MAC dmg/IceGloo.app; ln -s /Applications dmg/Aplicaciones
hdiutil create -quiet -volname IceGloo -srcfolder dmg -format ULFO -fs HFS+ IceGloo.dmg
cp -R $IOS Payload/; zip -qry IceGloo.ipa Payload

# Se abre como lo haría cualquiera: montar, copiar y arrancar.
sitio=$(mktemp -d); hdiutil attach -quiet -nobrowse -mountpoint "$sitio/disco" IceGloo.dmg; ditto "$sitio/disco/IceGloo.app" "$sitio/IceGloo.app"; hdiutil detach -quiet "$sitio/disco"
open "$sitio/IceGloo.app"; sleep 8; pgrep -f "$sitio/IceGloo.app" >/dev/null || falla "la app de Mac se cierra al abrirse"
open "icegloo://app?id=0b7f3c1e-5a54-4c0e-9a51-2f1f6f0c0a01"; sleep 2; pgrep -f "$sitio/IceGloo.app" >/dev/null || falla "se cierra al recibir un enlace"
pkill -f "$sitio/IceGloo.app"
V=$(/usr/libexec/PlistBuddy -c "Print VersionVisible" $IOS/Info.plist); [ "$V" = "$(/usr/libexec/PlistBuddy -c "Print VersionVisible" $MAC/Contents/Info.plist)" ] || falla "versiones distintas"
for f in IceGloo.dmg IceGloo.ipa; do echo "OK  $f · $V · $(($(stat -f %z $f) / 1048576)) MB · SHA-256 $(shasum -a 256 $f | cut -d' ' -f1)" | tee -a "${GITHUB_STEP_SUMMARY:-/dev/null}"; done
