"""Erzeugt das 3SK-App-Icon (Poseidon von vorn) als SVG, PNG und ICO aus source/poseidon-front.svg.

Die Zeichnung wird nicht neu gezeichnet, nur verschoben, gestreckt, umgefärbt und mit dickeren Linien
eingesetzt (bis auf die zwei kleinen Korrekturen in FIXES).

Aufruf aus dem Wurzelordner: python assets/logo/make_app_icon.py
Braucht rsvg-convert und Pillow.
"""
import io
import re
import struct
import subprocess
from pathlib import Path

from PIL import Image

HERE = Path(__file__).parent
SOURCE = HERE / "source"

FOAM = "#EEF6FA"   # Schriftfarbe des Water-Themes, Farbe der Kachel
ABYSS = "#051729"  # dunkelste Farbe des Water-Themes


# Kleine Korrekturen an den Originalen, damit keine Linien schief aneinanderstoßen
FIXES = {
    "poseidon-front": [
        # Linke Kronenseite: Die Kurve endet mit einer Spitze, an der die Linie haarfein wird -> gerade Linie
        ("c -0.00673,0.3224728 -0.012353,0.7939917 -0.012064,0.7931244 z", "L 4.3908323,4.7527141 z"),
        # Rechte Kronenseite stand weiter außen als die Gesichtslinie -> bündig darauf gesetzt
        ("5.765983,4.7406514 5.7750309,3.9957781", "5.7400,4.7406514 5.7480,3.9957781"),
        # Gesichtsumriss lief rechts ein zweites Mal leicht versetzt nach oben -> einmal rum und schließen
        (" 5.2543398,6.1678849 5.4937095,5.942134 5.7553197,5.5630086 5.7236547,4.756507", " z"),
        # Die zwei Barthälften trafen sich nicht ganz in der Mitte, dazwischen blieb eine helle Naht
        ("H 5.042623", "H 5.0490"),
        ("H 5.0555094", "H 5.0490"),
    ],
}


def drawing(name: str, color: str = "#000000", thick: float = 1.0, per_id: dict[str, float] | None = None) -> str:
    """Inhalt der Inkscape-Ebene, umgefärbt und mit um thick verdickten Linien.
    per_id verdickt einzelne Pfade (nach ihrer id) stattdessen um einen eigenen Faktor."""
    text = (SOURCE / f"{name}.svg").read_text(encoding="utf-8")
    start = text.index(">", text.index('id="layer1"')) + 1
    inner = text[start:text.rindex("</g>")]
    for old, new in FIXES.get(name, []):
        assert old in inner, f"Korrektur passt nicht mehr zu {name}.svg: {old}"
        inner = inner.replace(old, new)
    inner = inner.replace("#000000", color)

    def thicken(element: re.Match) -> str:
        found = re.search(r'\bid="([^"]+)"', element.group(0))
        factor = (per_id or {}).get(found.group(1) if found else "", thick)
        return re.sub(r"stroke-width:([0-9.]+)",
                      lambda m: f"stroke-width:{float(m.group(1)) * factor:.4f}", element.group(0))

    return re.sub(r"<(?:path|ellipse)\b[^>]*/>", thicken, inner)


def render(svg_text: str, width: int, height: int) -> bytes:
    args = ["rsvg-convert", "-w", str(width), "-h", str(height)]
    return subprocess.run(args, input=svg_text.encode("utf-8"), check=True, capture_output=True).stdout


def bbox(inner: str, size: float) -> tuple[float, float, float, float]:
    """Sichtbarer Bereich einer Zeichnung in ihren eigenen Koordinaten (viewBox 0 0 size size)."""
    px = 4000
    svg_text = f'<svg xmlns="http://www.w3.org/2000/svg" width="{px}" height="{px}" viewBox="0 0 {size} {size}">{inner}</svg>'
    left, top, right, bottom = Image.open(io.BytesIO(render(svg_text, px, px))).getbbox()
    return left * size / px, top * size / px, right * size / px, bottom * size / px


def place(inner: str, size: float, x: float, y: float, height: float,
          stretch: float = 1.0) -> str:
    """Setzt die Zeichnung so, dass ihr Mittelpunkt bei (x, y) liegt und sie height hoch ist.
    stretch > 1 macht sie breiter, ohne die Höhe zu ändern."""
    left, top, right, bottom = bbox(inner, size)
    scale = height / (bottom - top)
    cx, cy = (left + right) / 2, (top + bottom) / 2
    return (f'<g transform="translate({x:.2f} {y:.2f}) scale({scale * stretch:.4f} {scale:.4f}) '
            f'translate({-cx:.4f} {-cy:.4f})">{inner}</g>')


# Linienstärken des Kings von vorn: groß wie gezeichnet, klein dicker (vor allem die Krone, die sonst
# zu grauen Pixeln verschwimmt), damit Krone, Augen und Nase bei 16 bis 48 px erhalten bleiben
KING_LARGE = {"thick": 1.0, "per_id": {}}
KING_SMALL = {"thick": 1.15, "per_id": {"path2": 1.5, "path1-8": 1.3}}
KING_TINY = {"thick": 1.4, "per_id": {"path2": 2.3, "path1-8": 1.8}}


def king_tile(size: float, line: dict, height: float, stretch: float, radius: float) -> str:
    """King von vorn auf heller Kachel; size ist die Kantenlänge, height der Anteil des Kopfes an der Höhe."""
    head = place(drawing("poseidon-front", ABYSS, line["thick"], line["per_id"]), 10,
                 size / 2, size / 2 + size * 0.005, size * height, stretch=stretch)
    return f'<rect width="{size}" height="{size}" rx="{size * radius}" ry="{size * radius}" fill="{FOAM}"/>\n{head}'


def app_icon(size: int) -> str:
    """App-Icon: King von vorn. Klein füllt er die Kachel fast ganz aus und ist etwas breiter gestreckt."""
    if size <= 24:
        tile = king_tile(1024, KING_TINY, 0.94, 1.3, 0.12)
    elif size <= 48:
        tile = king_tile(1024, KING_SMALL, 0.94, 1.25, 0.14)
    else:
        tile = king_tile(1024, KING_LARGE, 0.90, 1.12, 0.18)
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="1024" height="1024" viewBox="0 0 1024 1024">\n'
            f'{tile}\n</svg>\n')


def write_ico(path: Path, images: dict[int, bytes]) -> None:
    """ICO mit einem PNG je Größe; so bekommt jede Größe ihre eigene Zeichnung."""
    sizes = sorted(images)
    header = struct.pack("<HHH", 0, 1, len(sizes))
    offset = 6 + 16 * len(sizes)
    entries, data = b"", b""
    for size in sizes:
        png = images[size]
        dim = 0 if size >= 256 else size
        entries += struct.pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(png), offset + len(data))
        data += png
    path.write_bytes(header + entries + data)


def main() -> None:
    # App-Icon; bis 48 px eigene, größere Zeichnung mit dickeren Linien
    (HERE / "app-icon.svg").write_text(app_icon(1024), encoding="utf-8")
    (HERE / "app-icon.png").write_bytes(render(app_icon(1024), 1024, 1024))
    ico = {size: render(app_icon(size), size, size) for size in (16, 24, 32, 48, 64, 128, 256)}
    for png in ico.values():
        Image.open(io.BytesIO(png)).verify()
    write_ico(HERE / "app-icon.ico", ico)


if __name__ == "__main__":
    main()
