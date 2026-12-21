"""Builds Store-ready screenshots (1920x1080) and Store display icons from docs/screenshots and branding assets.

Store requirements (Partner Center > Store listing):
- Screenshots: 1366x768 or larger, PNG, landscape or portrait, max 30 files.
- Store display images: App tile icon 300x300, 150x150, 71x71; Poster art 720x1080 (9:16); Box art 1080x1080 (1:1).

Output: dist/store-screenshots/*.png and dist/store-icons/*.png
"""
import os
from PIL import Image, ImageFilter, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..'))
SHOTS = os.path.join(ROOT, 'docs', 'screenshots')
STORE = os.path.join(ROOT, 'assets', 'branding', 'store')
BRAND = os.path.join(ROOT, 'assets', 'branding')
OUT_SHOTS = os.path.join(ROOT, 'dist', 'store-screenshots')
OUT_ICONS = os.path.join(ROOT, 'dist', 'store-icons')
os.makedirs(OUT_SHOTS, exist_ok=True)
os.makedirs(OUT_ICONS, exist_ok=True)

W, H = 1920, 1080

# Screenshot selection and captions (order matters: the first screenshot is shown first on the Store page).
SELECTION = [
    ('01-dashboard.png', 'Dashboard — attention score and severity breakdown'),
    ('02-findings.png', 'Findings with evidence and a suggested next step'),
    ('03-correlation.png', 'Correlation — multi-event patterns'),
    ('04-monitoring.png', 'Continuous monitoring with alerts while LogHunter is open'),
    ('05-investigations.png', 'Investigations — group findings into cases with notes'),
    ('06-reports.png', 'PDF reports generated locally'),
    ('07-event-explorer.png', 'Event Explorer — filter by channel, event ID, level or text'),
    ('09-custom-rules.png', 'Custom rules with a test button'),
]

NAVY_TOP = (15, 27, 48)
NAVY_BOTTOM = (7, 13, 26)


def gradient(w, h):
    img = Image.new('RGB', (1, h))
    px = img.load()
    for y in range(h):
        t = y / max(1, h - 1)
        px[0, y] = tuple(int(NAVY_TOP[i] + (NAVY_BOTTOM[i] - NAVY_TOP[i]) * t) for i in range(3))
    return img.resize((w, h))


def rounded_mask(size, radius):
    m = Image.new('L', size, 0)
    ImageDraw.Draw(m).rounded_rectangle([0, 0, size[0] - 1, size[1] - 1], radius=radius, fill=255)
    return m


def fit(shot):
    max_w, max_h = 1720, 960
    scale = min(max_w / shot.width, max_h / shot.height)
    return shot.resize((int(shot.width * scale), int(shot.height * scale)), Image.LANCZOS)


for i, (name, caption) in enumerate(SELECTION, start=1):
    src = Image.open(os.path.join(SHOTS, name)).convert('RGB')
    shot = fit(src)
    canvas = gradient(W, H).convert('RGBA')
    # soft accent glow behind the screenshot
    glow = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    gx, gy = (W - shot.width) // 2, (H - shot.height) // 2
    ImageDraw.Draw(glow).rounded_rectangle([gx - 30, gy - 20, gx + shot.width + 30, gy + shot.height + 40], radius=36, fill=(56, 189, 248, 52))
    glow = glow.filter(ImageFilter.GaussianBlur(60))
    canvas = Image.alpha_composite(canvas, glow)

    # drop shadow
    shadow = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(shadow).rounded_rectangle([gx, gy + 16, gx + shot.width, gy + shot.height + 16], radius=16, fill=(0, 0, 0, 170))
    shadow = shadow.filter(ImageFilter.GaussianBlur(26))
    canvas = Image.alpha_composite(canvas, shadow)

    mask = rounded_mask(shot.size, 14)
    canvas.paste(shot, (gx, gy), mask)

    # thin border
    d = ImageDraw.Draw(canvas)
    d.rounded_rectangle([gx, gy, gx + shot.width - 1, gy + shot.height - 1], radius=14, outline=(38, 56, 88, 255), width=2)

    out = os.path.join(OUT_SHOTS, f'{i:02d}-{name}'.replace('.png', '') + '.png')
    out = os.path.join(OUT_SHOTS, f'{i:02d}-{name}')
    canvas.convert('RGB').save(out)
    print('wrote', os.path.relpath(out, ROOT), canvas.size, '|', caption)

# ---- Store display icons ----
logo = Image.open(os.path.join(BRAND, 'logo-1024.png')).convert('RGBA')
for size in (300, 150, 71):
    icon = logo.resize((size, size), Image.LANCZOS)
    p = os.path.join(OUT_ICONS, f'app-tile-{size}.png')
    icon.save(p)
    print('wrote', os.path.relpath(p, ROOT), icon.size)

for src_name, out_name in [('promo-poster-720x1080.png', 'poster-art-720x1080.png'), ('promo-square-1080x1080.png', 'box-art-1080x1080.png')]:
    src = Image.open(os.path.join(STORE, src_name)).convert('RGB')
    p = os.path.join(OUT_ICONS, out_name)
    src.save(p)
    print('wrote', os.path.relpath(p, ROOT), src.size)
