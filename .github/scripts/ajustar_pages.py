"""Prepara la carpeta publicada de Blazor WebAssembly para GitHub Pages.

1. Cambia <base href="/"> por la ruta del repositorio (p. ej. /simuladorcloudfallos/).
2. Copia index.html como 404.html para que las rutas internas (/validation…) funcionen al recargar.
3. Crea .nojekyll para que Pages sirva la carpeta _framework.
4. Actualiza el hash de index.html en service-worker-assets.js (uso sin conexión).
Uso (desde la raíz del repositorio): python3 ajustar_pages.py <ruta base>
La carpeta publicada es fija (publish/wwwroot): la ruta del sistema de archivos
no se toma de los argumentos, y la ruta base se valida antes de escribirla.
"""
import base64, hashlib, pathlib, re, sys

PUBLISH_DIR = "publish/wwwroot"

if len(sys.argv) != 2 or not re.fullmatch(r"/[A-Za-z0-9._-]+/", sys.argv[1]):
    sys.exit("Uso: python3 ajustar_pages.py /<nombre-del-repositorio>/")
base = sys.argv[1]

root = (pathlib.Path.cwd() / PUBLISH_DIR).resolve()
if not root.is_dir():
    sys.exit(f"No se encontró la carpeta publicada: {PUBLISH_DIR}")
index = root / "index.html"
html = index.read_text(encoding="utf-8").replace('<base href="/" />', f'<base href="{base}" />')
index.write_text(html, encoding="utf-8")
for ext in (".br", ".gz"):
    (root / f"index.html{ext}").unlink(missing_ok=True)
(root / "404.html").write_text(html, encoding="utf-8")
(root / ".nojekyll").write_text("", encoding="utf-8")

digest = "sha256-" + base64.b64encode(hashlib.sha256(index.read_bytes()).digest()).decode()
assets = root / "service-worker-assets.js"
if assets.exists():
    text = assets.read_text(encoding="utf-8")
    text = re.sub(r'("hash":\s*")[^"]*(",\s*"url":\s*"index\.html")', rf'\g<1>{digest}\g<2>', text)
    text = re.sub(r'("url":\s*"index\.html",\s*"hash":\s*")[^"]*(")', rf'\g<1>{digest}\g<2>', text)
    assets.write_text(text, encoding="utf-8")
print(f"Ruta base: {base}  ·  hash de index.html: {digest}")
