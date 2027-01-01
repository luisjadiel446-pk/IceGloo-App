"""Escribe las capturas en el registro para poder verlas sin descargar nada."""
import base64, json, os, re, subprocess, sys
d = sys.argv[1]
for prueba in json.load(open(os.path.join(d, "manifest.json"))):
    for x in prueba["attachments"]:
        nombre = re.sub(r"_\d+_[0-9A-F-]{36}.*$", "", x["suggestedHumanReadableName"])
        if not re.match(r"\d\d-", nombre): continue
        sale = os.path.join(d, nombre + ".jpg")
        subprocess.run(["sips", "-s", "format", "jpeg", "-s", "formatOptions", "70", "-Z", "1400", os.path.join(d, x["exportedFileName"]), "--out", sale], check=True, capture_output=True)
        t = base64.b64encode(open(sale, "rb").read()).decode()
        print("IMG> " + nombre)
        for i in range(0, len(t), 8000): print("IMG= " + t[i:i + 8000])
