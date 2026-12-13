"""
Builds the ER diagram from one layout definition:
  docs/er_diagram.drawio  — open and edit in draw.io (diagrams.net)
  docs/er_diagram.svg     — vector preview (Crow's Foot + inheritance circles)
Run:  python docs/er_diagram.py
"""
from html import escape
from pathlib import Path

HERE = Path(__file__).parent
W = 250          # entity width
HEAD = 28        # title height
ROW = 21         # attribute row height

# name: (x, y, [ (key, column, type) ])   key: PK, FK, PF (PK+FK) or ''
E = {
    "takim": (40, 40, [("PK", "takim_id", "SERIAL"), ("", "ad", "VARCHAR(80) UQ"), ("", "aciklama", "TEXT"),
                       ("", "olusturma_tarihi", "DATE")]),
    "kullanici": (40, 270, [("PK", "kullanici_id", "SERIAL"), ("FK", "takim_id", "INT"), ("", "ad_soyad", "VARCHAR(100)"),
                            ("", "eposta", "VARCHAR(120) UQ"), ("", "rol", "VARCHAR(12)"), ("", "kayit_tarihi", "DATE")]),
    "proje": (370, 40, [("PK", "proje_id", "SERIAL"), ("FK", "takim_id", "INT"), ("", "ad", "VARCHAR(100)"),
                        ("", "aciklama", "TEXT"), ("", "durum", "VARCHAR(6)"), ("", "baslangic_tarihi", "DATE")]),
    "butce": (700, 40, [("PK", "butce_id", "SERIAL"), ("FK", "proje_id", "INT"), ("", "donem", "DATE"),
                         ("", "limit_tutar", "NUMERIC(10,2)"), ("", "harcanan", "NUMERIC(12,6)")]),
    "uyari": (700, 250, [("PK", "uyari_id", "SERIAL"), ("FK", "butce_id", "INT"), ("", "esik", "SMALLINT"),
                         ("", "mesaj", "TEXT"), ("", "olusturma_zamani", "TIMESTAMP"), ("", "okundu_mu", "BOOLEAN")]),
    "api_anahtari": (700, 480, [("PK", "anahtar_id", "SERIAL"), ("FK", "proje_id", "INT"), ("FK", "saglayici_id", "INT"),
                                ("", "etiket", "VARCHAR(60)"), ("", "son_dort_hane", "CHAR(4)"),
                                ("", "olusturma_tarihi", "DATE"), ("", "aktif_mi", "BOOLEAN")]),
    "prompt_sablonu": (370, 270, [("PK", "sablon_id", "SERIAL"), ("FK", "proje_id", "INT"), ("FK", "olusturan_id", "INT"),
                                 ("", "ad", "VARCHAR(100)"), ("", "aciklama", "TEXT")]),
    "sablon_versiyonu": (370, 480, [("PK", "versiyon_id", "SERIAL"), ("FK", "sablon_id", "INT"), ("", "versiyon_no", "INT"),
                                    ("", "sistem_promptu", "TEXT"), ("", "sicaklik", "NUMERIC(3,2)"),
                                    ("", "olusturma_zamani", "TIMESTAMP")]),
    "cagri": (370, 710, [("PK", "cagri_id", "BIGSERIAL"), ("FK", "versiyon_id", "INT"), ("FK", "model_id", "INT"),
                         ("FK", "kullanici_id", "INT"), ("FK", "anahtar_id", "INT NULL"), ("", "zaman", "TIMESTAMP"),
                         ("", "girdi_token", "INT"), ("", "cikti_token", "INT"), ("", "gecikme_ms", "INT"),
                         ("", "maliyet", "NUMERIC(12,6)"), ("", "durum", "VARCHAR(8)"), ("", "istem", "TEXT"),
                         ("", "yanit", "TEXT")]),
    "degerlendirme": (40, 860, [("PK", "degerlendirme_id", "SERIAL"), ("FK", "cagri_id", "BIGINT"),
                                 ("FK", "degerlendiren_id", "INT"), ("", "puan", "SMALLINT"), ("", "yorum", "TEXT"),
                                 ("", "tarih", "TIMESTAMP")]),
    "saglayici": (700, 730, [("PK", "saglayici_id", "SERIAL"), ("", "ad", "VARCHAR(60) UQ"), ("", "ulke", "VARCHAR(40)"),
                             ("", "web_sitesi", "VARCHAR(120)"), ("", "api_destegi", "BOOLEAN")]),
    "model": (700, 940, [("PK", "model_id", "SERIAL"), ("FK", "saglayici_id", "INT"), ("", "ad", "VARCHAR(80) UQ"),
                          ("", "tur", "VARCHAR(5)"), ("", "baglam_penceresi", "INT"), ("", "aktif_mi", "BOOLEAN")]),
    "api_model": (370, 1210, [("PF", "model_id", "INT"), ("", "tur", "'API'"), ("", "girdi_fiyati_1m", "NUMERIC(10,4)"),
                              ("", "cikti_fiyati_1m", "NUMERIC(10,4)"), ("", "rate_limit_rpm", "INT")]),
    "lokal_model": (700, 1210, [("PF", "model_id", "INT"), ("", "tur", "'LOKAL'"), ("FK", "sunucu_id", "INT"),
                                ("", "parametre_milyar", "NUMERIC(6,1)"), ("", "quantization", "VARCHAR(12)")]),
    "sunucu": (700, 1420, [("PK", "sunucu_id", "SERIAL"), ("", "ad", "VARCHAR(60) UQ"), ("", "gpu_modeli", "VARCHAR(60)"),
                           ("", "vram_gb", "INT"), ("", "saatlik_enerji_maliyeti", "NUM(8,4)")]),
    "fiyat_gecmisi": (370, 1420, [("PK", "fiyat_id", "SERIAL"), ("FK", "model_id", "INT"),
                                  ("", "girdi_fiyati_1m", "NUMERIC(10,4)"), ("", "cikti_fiyati_1m", "NUMERIC(10,4)"),
                                  ("", "degisim_zamani", "TIMESTAMP")]),
}

R = [
    ("takim", "kullanici", 0, "üyesidir", None),
    ("takim", "proje", 0, "yürütür", None),
    ("proje", "butce", 0, "aylık", None),
    ("proje", "api_anahtari", 0, "kullanır", [(660, 180), (660, 560)]),
    ("proje", "prompt_sablonu", 0, "içerir", None),
    ("kullanici", "prompt_sablonu", 0, "oluşturur", None),
    ("prompt_sablonu", "sablon_versiyonu", 0, "versiyonlanır", None),
    ("sablon_versiyonu", "cagri", 0, "kullanılır", None),
    ("kullanici", "cagri", 0, "yapar", [(330, 410), (330, 760)]),
    ("api_anahtari", "cagri", 0, "faturalanır", [(645, 620), (645, 800)]),
    ("model", "cagri", 0, "yanıtlar", None),
    ("cagri", "degerlendirme", 0, "puanlanır", None),
    ("kullanici", "degerlendirme", 0, "puanlar", None),
    ("butce", "uyari", 0, "tetikler", None),
    ("saglayici", "api_anahtari", 0, "verir", None),
    ("saglayici", "model", 0, "geliştirir", None),
    ("sunucu", "lokal_model", 0, "çalıştırır", None),
    ("api_model", "fiyat_gecmisi", 0, "eski fiyat", None),
]

# parent side is optional (0..1): a call to a local model has no key
OPTIONAL_PARENT = {("api_anahtari", "cagri")}

LABEL_SHIFT = {"kullanır": (0, 85), "oluşturur": (-10, 0), "puanlanır": (8, 0), "yanıtlar": (8, 0),
               "yürütür": (-8, 0), "aylık": (-8, 0)}

# inheritance: supertype, circle centre, [subtypes]
ISA = [
    ("model", (825, 1150), ["api_model", "lokal_model"]),
]


def box(name):
    x, y, rows = E[name]
    return x, y, W, HEAD + ROW * len(rows)


def side_point(name, toward):
    """Midpoint of the side of `name` facing point `toward`."""
    x, y, w, h = box(name)
    cx, cy = x + w / 2, y + h / 2
    tx, ty = toward
    if tx < x:
        return (x, max(y + HEAD, min(y + h - 6, ty))), (-1, 0)
    if tx > x + w:
        return (x + w, max(y + HEAD, min(y + h - 6, ty))), (1, 0)
    if ty < y:
        return (max(x + 10, min(x + w - 10, tx)), y), (0, -1)
    return (max(x + 10, min(x + w - 10, tx)), y + h), (0, 1)


def route(parent, child, way):
    px, py, pw, ph = box(parent)
    cx, cy, cw, ch = box(child)
    if way:
        a, da = side_point(parent, way[0])
        b, db = side_point(child, way[-1])
        a = (way[0][0], a[1]) if da[1] == 0 and False else a
        pts = [a]
        # snap the first/last segment to be orthogonal
        if da[0] == 0:
            pts.append((a[0], way[0][1]))
        else:
            pts.append((way[0][0], a[1]))
        pts += way
        if db[0] == 0:
            pts.append((b[0], way[-1][1]))
        else:
            pts.append((way[-1][0], b[1]))
        pts.append(b)
        return dedupe(pts), da, db
    # automatic: vertical if boxes overlap horizontally, else horizontal
    if px < cx + cw and cx < px + pw:
        xm = (max(px, cx) + min(px + pw, cx + cw)) / 2
        a = (xm, py + ph) if cy > py else (xm, py)
        b = (xm, cy) if cy > py else (xm, cy + ch)
        return [a, b], (0, 1 if cy > py else -1), (0, -1 if cy > py else 1)
    ym = (max(py + HEAD, cy + HEAD) + min(py + ph, cy + ch)) / 2
    if max(py + HEAD, cy + HEAD) < min(py + ph, cy + ch):
        a = (px + pw, ym) if cx > px else (px, ym)
        b = (cx, ym) if cx > px else (cx + cw, ym)
        return [a, b], (1 if cx > px else -1, 0), (-1 if cx > px else 1, 0)
    a = (px + pw, py + ph / 2) if cx > px else (px, py + ph / 2)
    b = (cx + cw / 2, cy) if cy > py else (cx + cw / 2, cy + ch)
    return [a, (b[0], a[1]), b], (1 if cx > px else -1, 0), (0, -1 if cy > py else 1)


def dedupe(pts):
    out = []
    for p in pts:
        if not out or (abs(out[-1][0] - p[0]) > .5 or abs(out[-1][1] - p[1]) > .5):
            out.append(p)
    return out


# ------------------------------------------------------------------ SVG
INK, SOFT, RULE, AMBER, BG = "#14213D", "#4B587A", "#9AA6C4", "#E89A0B", "#FFFFFF"


def svg():
    maxx = 990
    maxy = 1590
    o = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{maxx}" height="{maxy}" viewBox="0 0 {maxx} {maxy}" '
         f'font-family="Inter, Segoe UI, Arial, sans-serif">',
         f'<rect width="100%" height="100%" fill="{BG}"/>']

    def line(pts, color=SOFT, width=1.3, dash=None):
        d = " ".join(f"{'M' if i == 0 else 'L'}{x:.1f},{y:.1f}" for i, (x, y) in enumerate(pts))
        da = f' stroke-dasharray="{dash}"' if dash else ""
        o.append(f'<path d="{d}" fill="none" stroke="{color}" stroke-width="{width}"{da}/>')

    def bar(p, d, off):
        x, y = p[0] - d[0] * off, p[1] - d[1] * off
        nx, ny = -d[1], d[0]
        line([(x + nx * 7, y + ny * 7), (x - nx * 7, y - ny * 7)])

    def crow(p, d):
        # d points out of the entity; the foot opens at the entity edge
        bx, by = p[0] + d[0] * 13, p[1] + d[1] * 13
        nx, ny = -d[1], d[0]
        line([(bx, by), (p[0] + nx * 8, p[1] + ny * 8)])
        line([(bx, by), p])
        line([(bx, by), (p[0] - nx * 8, p[1] - ny * 8)])

    def ring(p, d, off):
        x, y = p[0] + d[0] * off, p[1] + d[1] * off
        o.append(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="4.5" fill="{BG}" stroke="{SOFT}" stroke-width="1.3"/>')

    for parent, child, cmin, label, way in R:
        pts, da, db = route(parent, child, way)
        line(pts)
        # parent end: mandatory one  (|| )
        a = pts[0]
        bar(a, da, -9)
        if (parent, child) in OPTIONAL_PARENT:
            ring(a, da, 17)
        else:
            bar(a, da, -15)
        # child end: crow's foot + (circle = zero | bar = one)
        b = pts[-1]
        crow(b, db)
        if cmin == 0:
            ring(b, db, 21)
        else:
            bar(b, (-db[0], -db[1]), -20)
        # label near the middle of the longest segment
        segs = list(zip(pts, pts[1:]))
        horiz = [sg for sg in segs if sg[0][1] == sg[1][1] and abs(sg[0][0] - sg[1][0]) > 120]
        (x1, y1), (x2, y2) = max(horiz or segs, key=lambda s: abs(s[0][0] - s[1][0]) + abs(s[0][1] - s[1][1]))
        mx, my = (x1 + x2) / 2, (y1 + y2) / 2
        dx, dy = LABEL_SHIFT.get(label, (0, 0))
        mx, my = mx + dx, my + dy
        if y1 == y2:
            o.append(f'<text x="{mx:.0f}" y="{my - 5:.0f}" text-anchor="middle" font-size="11" fill="{SOFT}" '
                     f'font-style="italic">{escape(label)}</text>')
        else:
            o.append(f'<text x="{mx + 5:.0f}" y="{my:.0f}" font-size="11" fill="{SOFT}" font-style="italic">{escape(label)}</text>')

    for sup, (cx, cy), subs in ISA:
        x, y, w, h = box(sup)
        top = (x + w / 2, y + h) if cy > y + h else (x, y + h / 2)
        # total participation: double line supertype → circle
        if cy > y + h:
            sx = min(max(cx, x + 20), x + w - 20)
            for dx in (-2.5, 2.5):
                line([(sx + dx, y + h), (sx + dx, cy - 14)], INK, 1.3)
        else:
            sy = cy
            for dy in (-2.5, 2.5):
                line([(x + w, sy + dy), (cx - 14, sy + dy)], INK, 1.3)
        for sub in subs:
            bx, by, bw, bh = box(sub)
            tx = bx + bw / 2
            line([(cx, cy + 14), (cx, (cy + by) / 2), (tx, (cy + by) / 2), (tx, by)], INK, 1.3)
            # subset arc on the subtype branch
            o.append(f'<path d="M{tx - 7},{by - 18} A7,7 0 0 0 {tx + 7},{by - 18}" fill="none" stroke="{INK}" stroke-width="1.3"/>')
        o.append(f'<circle cx="{cx}" cy="{cy}" r="14" fill="{BG}" stroke="{INK}" stroke-width="1.6"/>')
        o.append(f'<text x="{cx}" y="{cy + 5}" text-anchor="middle" font-size="15" font-weight="700" fill="{INK}">d</text>')

    for name, (x, y, rows) in E.items():
        h = HEAD + ROW * len(rows)
        sub = any(name == s for _, _, subs in ISA for s in subs)
        head = "#2E3B5C" if sub else INK
        o.append(f'<rect x="{x}" y="{y}" width="{W}" height="{h}" rx="4" fill="#fff" stroke="{head}" stroke-width="1.4"/>')
        o.append(f'<path d="M{x},{y + 4} a4,4 0 0 1 4,-4 h{W - 8} a4,4 0 0 1 4,4 v{HEAD - 4} h-{W} z" fill="{head}"/>')
        o.append(f'<text x="{x + 10}" y="{y + 19}" font-size="13.5" font-weight="700" fill="#fff">{name}</text>')
        for i, (k, col, typ) in enumerate(rows):
            ry = y + HEAD + ROW * i
            if i % 2:
                o.append(f'<rect x="{x + 1}" y="{ry}" width="{W - 2}" height="{ROW}" fill="#F3F5F9"/>')
            kc = {"PK": AMBER, "PF": AMBER, "FK": "#2F55D4"}.get(k, SOFT)
            kt = {"PF": "PK,FK"}.get(k, k)
            o.append(f'<text x="{x + 8}" y="{ry + 15}" font-size="10" font-weight="700" fill="{kc}">{kt}</text>')
            deco = ' text-decoration="underline"' if k in ("PK", "PF") else ""
            o.append(f'<text x="{x + 52}" y="{ry + 15}" font-size="12.5" fill="{INK}"{deco}>{escape(col)}</text>')
            o.append(f'<text x="{x + W - 8}" y="{ry + 15}" font-size="11" fill="{SOFT}" text-anchor="end">{escape(typ)}</text>')

    # legend
    lx, ly = 40, 1210
    o.append(f'<rect x="{lx}" y="{ly}" width="{W}" height="150" rx="4" fill="#F8FAFC" stroke="{RULE}"/>')
    o.append(f'<text x="{lx + 12}" y="{ly + 22}" font-size="12.5" font-weight="700" fill="{INK}">Gösterim (Crow\'s Foot)</text>')
    items = [("||", "tam olarak bir (ebeveyn)"), ("o<", "sıfır ya da çok"), ("|<", "bir ya da çok"),
             ("(d)", "ayrık kalıtım, çift çizgi = tam"), ("PK / FK", "birincil / yabancı anahtar")]
    for i, (sym, txt) in enumerate(items):
        o.append(f'<text x="{lx + 12}" y="{ly + 46 + i * 21}" font-size="11.5" font-weight="700" fill="{SOFT}">{escape(sym)}</text>')
        o.append(f'<text x="{lx + 66}" y="{ly + 46 + i * 21}" font-size="11.5" fill="{INK}">{escape(txt)}</text>')
    o.append("</svg>")
    return "\n".join(o)


# ------------------------------------------------------------------ draw.io
def drawio():
    cells, nid = [], [2]

    def new_id():
        nid[0] += 1
        return f"c{nid[0]}"

    ids = {}
    for name, (x, y, rows) in E.items():
        eid = name
        ids[name] = eid
        h = HEAD + ROW * len(rows)
        cells.append(
            f'<mxCell id="{eid}" value="{name}" style="swimlane;fontStyle=1;childLayout=stackLayout;horizontal=1;'
            f'startSize={HEAD};horizontalStack=0;resizeParent=1;resizeParentMax=0;resizeLast=0;collapsible=0;'
            f'marginBottom=0;fillColor=#14213D;fontColor=#FFFFFF;strokeColor=#14213D;swimlaneFillColor=#FFFFFF;'
            f'rounded=1;arcSize=4;fontFamily=Inter;" vertex="1" parent="1">'
            f'<mxGeometry x="{x}" y="{y}" width="{W}" height="{h}" as="geometry"/></mxCell>')
        for i, (k, col, typ) in enumerate(rows):
            kt = {"PF": "PK,FK"}.get(k, k)
            label = f"{kt}  {col} : {typ}" if kt else f"      {col} : {typ}"
            fs = 4 if k in ("PK", "PF") else 0
            cells.append(
                f'<mxCell id="{new_id()}" value="{escape(label)}" style="text;strokeColor=none;fillColor=none;align=left;'
                f'verticalAlign=middle;spacingLeft=6;spacingRight=4;overflow=hidden;rotatable=0;'
                f'points=[[0,0.5],[1,0.5]];portConstraint=eastwest;fontStyle={fs};fontFamily=Inter;fontSize=12;" '
                f'vertex="1" parent="{eid}"><mxGeometry y="{HEAD + ROW * i}" width="{W}" height="{ROW}" as="geometry"/></mxCell>')

    for parent, child, cmin, label, way in R:
        end = "ERzeroToMany" if cmin == 0 else "ERoneToMany"
        start = "ERzeroToOne" if (parent, child) in OPTIONAL_PARENT else "ERmandOne"
        pts, _, _ = route(parent, child, way)
        inner = "".join(f'<mxPoint x="{x:.0f}" y="{y:.0f}"/>' for x, y in pts[1:-1])
        arr = f'<Array as="points">{inner}</Array>' if inner else ""
        cells.append(
            f'<mxCell id="{new_id()}" value="{escape(label)}" style="edgeStyle=orthogonalEdgeStyle;rounded=0;html=1;'
            f'startArrow={start};endArrow={end};startFill=0;endFill=0;fontStyle=2;fontSize=11;fontColor=#4B587A;'
            f'strokeColor=#4B587A;labelBackgroundColor=#FFFFFF;" edge="1" parent="1" source="{ids[parent]}" '
            f'target="{ids[child]}"><mxGeometry relative="1" as="geometry">{arr}</mxGeometry></mxCell>')

    for sup, (cx, cy), subs in ISA:
        cid = new_id()
        cells.append(
            f'<mxCell id="{cid}" value="d" style="ellipse;whiteSpace=wrap;html=1;aspect=fixed;fontStyle=1;fontSize=15;'
            f'strokeColor=#14213D;strokeWidth=1.6;" vertex="1" parent="1">'
            f'<mxGeometry x="{cx - 14}" y="{cy - 14}" width="28" height="28" as="geometry"/></mxCell>')
        cells.append(
            f'<mxCell id="{new_id()}" value="" style="shape=link;html=1;strokeColor=#14213D;" edge="1" parent="1" '
            f'source="{ids[sup]}" target="{cid}"><mxGeometry relative="1" as="geometry"/></mxCell>')
        for sub in subs:
            cells.append(
                f'<mxCell id="{new_id()}" value="" style="edgeStyle=orthogonalEdgeStyle;html=1;endArrow=none;'
                f'strokeColor=#14213D;" edge="1" parent="1" source="{cid}" target="{ids[sub]}">'
                f'<mxGeometry relative="1" as="geometry"/></mxCell>')

    body = "\n".join(cells)
    return (f'<mxfile host="app.diagrams.net"><diagram id="er" name="ER - Yapay Zekâ Maliyet Takip (Masaüstü)">'
            f'<mxGraphModel dx="1600" dy="1200" grid="1" gridSize="10" guides="1" tooltips="1" connect="1" '
            f'arrows="1" fold="1" page="0" pageScale="1" math="0" shadow="0"><root>'
            f'<mxCell id="0"/><mxCell id="1" parent="0"/>\n{body}\n</root></mxGraphModel></diagram></mxfile>')


if __name__ == "__main__":
    (HERE / "er_diagram.svg").write_text(svg(), encoding="utf-8")
    (HERE / "er_diagram.drawio").write_text(drawio(), encoding="utf-8")
    print("wrote er_diagram.svg and er_diagram.drawio —", len(E), "entities,", len(R), "relationships")
