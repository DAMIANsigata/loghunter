"""Generates the LogHunter application icon and logo (PIL, supersampled)."""
from PIL import Image, ImageDraw, ImageFilter
import os
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..'))
OUT_BRAND = os.path.join(ROOT, 'assets', 'branding')
OUT_APP = os.path.join(ROOT, 'src', 'LogHunter.App', 'Assets')
os.makedirs(OUT_BRAND, exist_ok=True)
os.makedirs(OUT_APP, exist_ok=True)

S = 4096  # working canvas (supersampled)


def rounded_gradient(size, radius, top, bottom):
    """Vertical gradient inside a rounded rectangle, on a transparent canvas."""
    grad = Image.new('RGB', (1, size), top)
    px = grad.load()
    for y in range(size):
        t = y / max(1, size - 1)
        px[0, y] = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3))
    grad = grad.resize((size, size))
    mask = Image.new('L', (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, size - 1, size - 1], radius=radius, fill=255)
    img = Image.new('RGBA', (size, size), (0, 0, 0, 0))
    img.paste(grad, (0, 0), mask)
    return img


def draw_logo(size):
    img = rounded_gradient(size, int(size * 0.22), (17, 30, 54), (7, 13, 26))
    d = ImageDraw.Draw(img, 'RGBA')

    # subtle highlight ring
    d.ellipse([size * 0.05, size * 0.05, size * 0.95, size * 0.95], outline=(56, 189, 248, 22), width=int(size * 0.02))

    cx, cy = size * 0.47, size * 0.47
    r = size * 0.255
    ring_w = int(size * 0.058)

    # lens glow
    glow = Image.new('RGBA', (size, size), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse([cx - r, cy - r, cx + r, cy + r], outline=(56, 189, 248, 150), width=ring_w + int(size * 0.03))
    glow = glow.filter(ImageFilter.GaussianBlur(size * 0.018))
    img.alpha_composite(glow)

    # lens body (dark glass)
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(10, 21, 38, 255))

    # log lines inside the lens
    lines = [(0.55, 0.42), (0.72, 0.40), (0.42, 0.40), (0.62, 0.36), (0.30, 0.36)]
    y = cy - r * 0.52
    for frac, alpha in lines:
        w = r * 1.18 * frac
        color = (226, 232, 240, int(255 * alpha + 90)) if frac > 0.5 else (148, 163, 184, 210)
        d.rounded_rectangle([cx - r * 0.58, y, cx - r * 0.58 + w, y + size * 0.036], radius=size * 0.02, fill=color)
        y += size * 0.082

    # alert dot on one log line
    d.ellipse([cx + r * 0.20, y - size * 0.150, cx + r * 0.20 + size * 0.052, y - size * 0.098], fill=(249, 115, 22, 255))

    # lens ring
    d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=(56, 189, 248, 255), width=ring_w)

    # handle
    hx1, hy1 = cx + r * 0.72, cy + r * 0.72
    hx2, hy2 = size * 0.83, size * 0.83
    d.line([hx1, hy1, hx2, hy2], fill=(56, 189, 248, 255), width=int(size * 0.085))
    # round the handle ends
    hr = size * 0.0425
    for hx, hy in ((hx1, hy1), (hx2, hy2)):
        d.ellipse([hx - hr, hy - hr, hx + hr, hy + hr], fill=(56, 189, 248, 255))

    return img


def main():
    big = draw_logo(S)
    # full logo png (transparent background outside rounded square)
    logo_1024 = big.resize((1024, 1024), Image.LANCZOS)
    logo_1024.save(os.path.join(OUT_BRAND, 'LogHunter-logo-1024.png'))
    logo_512 = big.resize((512, 512), Image.LANCZOS)
    logo_512.save(os.path.join(OUT_BRAND, 'LogHunter-logo.png'))
    logo_256 = big.resize((256, 256), Image.LANCZOS)
    logo_256.save(os.path.join(OUT_APP, 'logo-256.png'))
    logo_256.save(os.path.join(OUT_BRAND, 'LogHunter-logo-256.png'))

    sizes = [16, 24, 32, 48, 64, 128, 256]
    ico_path = os.path.join(OUT_BRAND, 'LogHunter.ico')
    big.resize((256, 256), Image.LANCZOS).save(ico_path, format='ICO', sizes=[(s, s) for s in sizes])
    # copy the ico + logo into the app assets for the window icon
    with open(ico_path, 'rb') as f:
        data = f.read()
    with open(os.path.join(OUT_APP, 'LogHunter.ico'), 'wb') as f:
        f.write(data)

    # store logo tile on a transparent canvas is already the case
    print('icon + logos written')
    for name in os.listdir(OUT_BRAND):
        print(' ', name, os.path.getsize(os.path.join(OUT_BRAND, name)))


if __name__ == '__main__':
    main()
