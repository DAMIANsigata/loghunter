"""Builds LogHunter's promotional banner, store promotional images and MSIX tile assets."""
import os
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..'))
BRAND = os.path.join(ROOT, 'assets', 'branding')
STORE = os.path.join(BRAND, 'store')
MSIX = os.path.join(ROOT, 'installer', 'msix', 'layout', 'Assets')
SRC_ART = os.path.join(BRAND, 'src', 'hero-art.png')
for d in (STORE, MSIX):
    os.makedirs(d, exist_ok=True)

FONT_DIR = r'C:\Windows\Fonts'
def font(name, size):
    for candidate in (name, 'segoeui.ttf'):
        p = os.path.join(FONT_DIR, candidate)
        if os.path.exists(p):
            return ImageFont.truetype(p, size)
    return ImageFont.load_default()

def bold(size): return font('seguisb.ttf', size) if os.path.exists(os.path.join(FONT_DIR, 'seguisb.ttf')) else font('segoeuib.ttf', size)
def regular(size): return font('segoeui.ttf', size)

NAVY_TOP = (17, 30, 54)
NAVY_BOTTOM = (7, 13, 26)
CYAN = (56, 189, 248)
WHITE = (226, 232, 240)
MUTED = (148, 163, 184)
PURPLE = (167, 139, 250)


def vertical_gradient(w, h, top, bottom):
    img = Image.new('RGB', (1, h))
    px = img.load()
    for y in range(h):
        t = y / max(1, h - 1)
        px[0, y] = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3))
    return img.resize((w, h))


def composited_background(w, h, art_opacity=0.55):
    """Navy gradient with the generated hero art blended on the right side."""
    bg = vertical_gradient(w, h, NAVY_TOP, NAVY_BOTTOM).convert('RGBA')
    if os.path.exists(SRC_ART):
        art = Image.open(SRC_ART).convert('RGB')
        # cover-crop to the banner, aligned right
        scale = max(h / art.height, (w * 0.72) / art.width)
        art = art.resize((int(art.width * scale), int(art.height * scale)), Image.LANCZOS)
        left = w - art.width
        top = (h - art.height) // 2
        canvas = Image.new('RGBA', (w, h), (0, 0, 0, 0))
        canvas.paste(art, (left, top))
        # fade the left edge of the art into the background
        mask = Image.new('L', (w, h), 0)
        md = ImageDraw.Draw(mask)
        fade_width = int(w * 0.42)
        for x in range(fade_width):
            v = int(255 * (x / fade_width) ** 1.4)
            md.line([(x, 0), (x, h)], fill=v)
        for x in range(fade_width, w):
            md.line([(x, 0), (x, h)], fill=255)
        art_layer = Image.new('RGBA', (w, h), (0, 0, 0, 0))
        art_layer.paste(canvas, (0, 0), mask)
        art_layer.putalpha(art_layer.getchannel('A').point(lambda a: int(a * art_opacity)))
        bg.alpha_composite(art_layer)
    # subtle vignette
    overlay = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    od = ImageDraw.Draw(overlay)
    od.rectangle([0, h - int(h * 0.28), w, h], fill=(5, 9, 18, 90))
    bg.alpha_composite(overlay.filter(ImageFilter.GaussianBlur(40)))
    return bg


def paste_logo(img, x, y, size):
    logo = Image.open(os.path.join(BRAND, 'LogHunter-logo.png')).convert('RGBA').resize((size, size), Image.LANCZOS)
    img.alpha_composite(logo, (x, y))


def chip(draw, x, y, text, fill, text_fill, fnt):
    tw = draw.textlength(text, font=fnt)
    pad_x, pad_y = 14, 7
    w = int(tw + pad_x * 2)
    h = fnt.size + pad_y * 2 + 2
    draw.rounded_rectangle([x, y, x + w, y + h], radius=h // 2, fill=fill)
    draw.text((x + pad_x, y + pad_y - 1), text, font=fnt, fill=text_fill)
    return x + w + 10


def banner(w, h, path, headline, sub, chips, logo_size):
    img = composited_background(w, h)
    d = ImageDraw.Draw(img, 'RGBA')
    pad = int(w * 0.055)
    paste_logo(img, pad, int(h * 0.085), logo_size)
    d = ImageDraw.Draw(img, 'RGBA')
    d.text((pad + logo_size + 16, int(h * 0.085) + int(logo_size * 0.16)), 'LogHunter', font=bold(int(logo_size * 0.56)), fill=WHITE)

    hy = int(h * 0.36)
    d.text((pad, hy), headline, font=bold(int(h * 0.088)), fill=WHITE)
    d.text((pad, hy + int(h * 0.115)), sub, font=regular(int(h * 0.038)), fill=MUTED)

    cx = pad
    cy = int(h * 0.70)
    f = bold(int(h * 0.030))
    for text, fill, tf in chips:
        cx = chip(d, cx, cy, text, fill, tf, f)

    d.text((pad, h - int(h * 0.085)), 'Created by Damian Gherman  ·  github.com/DAMIANsigata  ·  Not an antivirus or SIEM: heuristic analysis of local Windows event logs',
           font=regular(int(h * 0.0205)), fill=(120, 138, 165))
    img.convert('RGB').save(path)
    print('wrote', path, img.size)


# ---------------------------------------------------------------- promotional banner (Gumroad cover, 1280x720)
banner(1280, 720, os.path.join(BRAND, 'banner-1280x720.png'),
       'Windows event logs, made readable.',
       'Local analysis · plain-language findings · evidence and next steps',
       [('Free edition', (22, 40, 63, 255), (226, 232, 240)), ('Pro Lifetime €29.99', (56, 189, 248, 255), (4, 18, 31)),
        ('Windows 10 / 11', (22, 40, 63, 255), PURPLE)],
       logo_size=int(720 * 0.105))

# ---------------------------------------------------------------- store promotional images
banner(1920, 1080, os.path.join(STORE, 'promo-hero-1920x1080.png'),
       'Windows event logs, made readable.',
       'Local analysis · plain-language findings · evidence and next steps',
       [('Free edition', (22, 40, 63, 255), (226, 232, 240)), ('Pro from €29.99', (56, 189, 248, 255), (4, 18, 31)),
        ('No cloud · no telemetry', (22, 40, 63, 255), PURPLE)],
       logo_size=int(1080 * 0.10))

banner(1080, 1080, os.path.join(STORE, 'promo-square-1080x1080.png'),
       'Your Windows logs,\nread for you.',
       'Private by design · Free to start',
       [('Free edition', (22, 40, 63, 255), (226, 232, 240)), ('Pro €29.99', (56, 189, 248, 255), (4, 18, 31))],
       logo_size=int(1080 * 0.10))

banner(720, 1080, os.path.join(STORE, 'promo-poster-720x1080.png'),
       'Windows event\nlogs, made\nreadable.',
       'Private · Local · Free to start',
       [('Free edition', (22, 40, 63, 255), (226, 232, 240)), ('Pro €29.99', (56, 189, 248, 255), (4, 18, 31))],
       logo_size=int(720 * 0.13))

# ---------------------------------------------------------------- logo 512 (for press kit / store)
Image.open(os.path.join(BRAND, 'LogHunter-logo.png')).convert('RGBA').resize((512, 512), Image.LANCZOS).save(
    os.path.join(BRAND, 'logo-512.png'))

# ---------------------------------------------------------------- MSIX tiles
logo_master = Image.open(os.path.join(BRAND, 'LogHunter-logo.png')).convert('RGBA')


def square_tile(size, name, padding_ratio=0.0):
    canvas = Image.new('RGBA', (size, size), (0, 0, 0, 0))
    inner = int(size * (1 - 2 * padding_ratio))
    logo = logo_master.resize((inner, inner), Image.LANCZOS)
    canvas.alpha_composite(logo, ((size - inner) // 2, (size - inner) // 2))
    canvas.save(os.path.join(MSIX, name))


for scale in (100, 125, 150, 200, 400):
    square_tile(int(44 * scale / 100), f'Square44x44Logo.scale-{scale}.png')
    square_tile(int(150 * scale / 100), f'Square150x150Logo.scale-{scale}.png')
    square_tile(int(50 * scale / 100), f'StoreLogo.scale-{scale}.png')


def wide_tile(w, h, name):
    img = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    bg = vertical_gradient(w, h, NAVY_TOP, NAVY_BOTTOM).convert('RGBA')
    mask = Image.new('L', (w, h), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, w - 1, h - 1], radius=int(h * 0.12), fill=255)
    img.paste(bg, (0, 0), mask)
    logo = logo_master.resize((int(h * 0.62), int(h * 0.62)), Image.LANCZOS)
    img.alpha_composite(logo, (int(h * 0.16), int(h * 0.19)))
    d = ImageDraw.Draw(img)
    d.text((int(h * 0.86), int(h * 0.24)), 'LogHunter', font=bold(int(h * 0.30)), fill=WHITE)
    d.text((int(h * 0.88), int(h * 0.62)), 'Event logs, made readable', font=regular(int(h * 0.135)), fill=MUTED)
    img.save(os.path.join(MSIX, name))


for scale in (100, 125, 150, 200, 400):
    wide_tile(int(310 * scale / 100), int(150 * scale / 100), f'Wide310x150Logo.scale-{scale}.png')

print('store + msix assets written to', MSIX)
