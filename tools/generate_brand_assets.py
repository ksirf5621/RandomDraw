"""Generate RandomDraw's porcelain-tile brand assets from a single vector-like master.

Requires Pillow and the Windows fonts Bahnschrift, Segoe UI Semibold and Microsoft YaHei.
Run from the repository root:  python tools/generate_brand_assets.py
"""

from __future__ import annotations

from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "src" / "RandomDraw.App" / "Assets"
PREVIEW = ROOT / "docs" / "evidence" / "brand-icon-preview.png"

FONT_BASE = Path(r"C:\Windows\Fonts")


def font(name: str, size: int, variation: str | None = None) -> ImageFont.FreeTypeFont:
    value = ImageFont.truetype(str(FONT_BASE / name), size)
    if variation:
        value.set_variation_by_name(variation)
    return value


def rounded_mask(size: tuple[int, int], box: tuple[int, int, int, int], radius: int) -> Image.Image:
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).rounded_rectangle(box, radius=radius, fill=255)
    return mask


def diagonal_field(
    w: int,
    h: int,
    top: tuple[int, int, int],
    bottom: tuple[int, int, int],
    *,
    glows: list[tuple[float, float, float, float, tuple[int, int, int], float]] | None = None,
) -> Image.Image:
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    t = np.clip((xx * 0.42 + yy * 0.58) / max(w - 1, h - 1), 0.0, 1.0)
    rgb = np.array(top, dtype=np.float32)[None, None, :] * (1 - t[..., None])
    rgb += np.array(bottom, dtype=np.float32)[None, None, :] * t[..., None]
    for cx, cy, rx, ry, colour, strength in glows or []:
        distance = ((xx - cx * w) / (rx * w)) ** 2 + ((yy - cy * h) / (ry * h)) ** 2
        alpha = np.clip(1 - distance, 0, 1) ** 2 * strength
        rgb = rgb * (1 - alpha[..., None]) + np.array(colour, dtype=np.float32) * alpha[..., None]
    return Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), "RGB").convert("RGBA")


def alpha_layer(mask: Image.Image, rgb: np.ndarray) -> Image.Image:
    rgba = np.dstack([np.clip(rgb, 0, 255).astype(np.uint8), np.asarray(mask)])
    return Image.fromarray(rgba, "RGBA")


def vertical_gradient(w: int, h: int, top: tuple[int, int, int], bottom: tuple[int, int, int]) -> np.ndarray:
    t = np.linspace(0, 1, h, dtype=np.float32)[:, None]
    rows = np.array(top, dtype=np.float32)[None, :] * (1 - t) + np.array(bottom, dtype=np.float32)[None, :] * t
    return np.repeat(rows[:, None, :], w, axis=1)


def add_rounded_fill(
    canvas: Image.Image,
    box: tuple[int, int, int, int],
    radius: int,
    rgb: np.ndarray,
    *,
    outline: tuple[int, int, int, int] | None = None,
    outline_width: int = 1,
) -> None:
    mask = rounded_mask(canvas.size, box, radius)
    canvas.alpha_composite(alpha_layer(mask, rgb))
    if outline:
        outline_layer = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
        ImageDraw.Draw(outline_layer).rounded_rectangle(box, radius=radius, outline=outline, width=outline_width)
        canvas.alpha_composite(outline_layer)


def draw_icon_master() -> Image.Image:
    s = 1024
    outer = rounded_mask((s, s), (36, 36, 988, 988), 228)
    art = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    bg = diagonal_field(
        s,
        s,
        (39, 47, 54),
        (9, 12, 15),
        glows=[(0.27, 0.23, 0.56, 0.52, (196, 171, 132), 0.16), (0.82, 0.83, 0.6, 0.55, (91, 109, 126), 0.13)],
    )
    art.paste(bg, (0, 0), outer)

    # A crisp inner hairline makes the square feel like a machined glass case, not a flat tile.
    hairline = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    ImageDraw.Draw(hairline).rounded_rectangle((56, 56, 968, 968), radius=208, outline=(255, 255, 255, 36), width=6)
    art.alpha_composite(hairline)

    x0, y0, x1, y1 = 270, 214, 754, 778
    radius = 64
    depth = 42

    # Soft grounded shadow beneath the raised tile.
    for blur, offset, alpha in ((46, 52, 150), (16, 25, 120)):
        shadow = Image.new("RGBA", (s, s), (0, 0, 0, 0))
        ImageDraw.Draw(shadow).rounded_rectangle(
            (x0 - 6, y0 + offset, x1 + 6, y1 + depth + offset), radius=radius + 4, fill=(0, 0, 0, alpha)
        )
        art.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(blur)))

    # Porcelain body / extrusion. Only the lower lip and side sliver remain visible below the face.
    body_box = (x0, y0 + depth, x1, y1 + depth)
    body_rgb = vertical_gradient(x1 - x0, y1 - y0, (185, 177, 162), (78, 73, 66))
    body_mask = rounded_mask((s, s), body_box, radius)
    body = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    body.paste(Image.fromarray(body_rgb.astype(np.uint8), "RGB"), (x0, y0 + depth), body_mask.crop((x0, y0 + depth, x1, y1 + depth)))
    body_layer = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    ImageDraw.Draw(body_layer).rounded_rectangle(body_box, radius=radius, outline=(20, 20, 19, 160), width=4)
    art.alpha_composite(body)
    art.alpha_composite(body_layer)

    # Face gradient with a restrained top-left sheen and a soft lower bevel.
    w, h = x1 - x0, y1 - y0
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    t = yy / (h - 1)
    face_rgb = np.array((249, 245, 237), dtype=np.float32)[None, None, :] * (1 - t[..., None])
    face_rgb += np.array((218, 211, 198), dtype=np.float32)[None, None, :] * t[..., None]
    sheen = np.clip(1 - (xx / (w - 1) * 0.55 + yy / (h - 1) * 0.55) * 2.25, 0, 1)[..., None] * 0.22
    face_rgb = face_rgb * (1 - sheen) + np.array((255, 253, 248), dtype=np.float32) * sheen
    lower = np.clip((yy / (h - 1) - 0.78) / 0.22, 0, 1)[..., None] * 0.16
    face_rgb = face_rgb * (1 - lower) + np.array((102, 91, 75), dtype=np.float32) * lower
    face = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    face_mask = rounded_mask((w, h), (0, 0, w - 1, h - 1), radius)
    face.paste(Image.fromarray(np.clip(face_rgb, 0, 255).astype(np.uint8), "RGB"), (x0, y0), face_mask)
    art.alpha_composite(face)

    bevel = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    bevel_draw = ImageDraw.Draw(bevel)
    bevel_draw.rounded_rectangle((x0 + 2, y0 + 2, x1 - 2, y1 - 2), radius=radius - 2, outline=(255, 255, 255, 112), width=5)
    bevel_draw.line((x0 + 46, y0 + 5, x1 - 46, y0 + 5), fill=(255, 255, 255, 165), width=5)
    art.alpha_composite(bevel)

    # Single numeral pressed into the porcelain. Bahnschrift has generous counters and a crisp 7.
    numeral_font = font("bahnschrift.ttf", 500, "SemiBold")
    digit = "7"
    bbox = numeral_font.getbbox(digit)
    ink = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    ink_draw = ImageDraw.Draw(ink)
    tx = (x0 + x1) / 2 - (bbox[0] + bbox[2]) / 2
    ty = (y0 + y1) / 2 - (bbox[1] + bbox[3]) / 2 - 6
    ink_draw.text((tx + 4, ty + 6), digit, font=numeral_font, fill=(255, 255, 255, 110))
    ink_draw.text((tx, ty), digit, font=numeral_font, fill=(19, 23, 26, 255))
    art.alpha_composite(ink)

    # The brass park mark is the one signature accent: a precise rule beneath the result tile.
    tick_x0, tick_x1, tick_y0, tick_y1 = 410, 614, 854, 868
    glow = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    ImageDraw.Draw(glow).rounded_rectangle((tick_x0 - 10, tick_y0 - 6, tick_x1 + 10, tick_y1 + 10), radius=16, fill=(196, 171, 132, 112))
    art.alpha_composite(glow.filter(ImageFilter.GaussianBlur(16)))
    tick_rgb = vertical_gradient(tick_x1 - tick_x0, tick_y1 - tick_y0, (220, 199, 164), (176, 151, 112))
    tick_mask = rounded_mask((tick_x1 - tick_x0, tick_y1 - tick_y0), (0, 0, tick_x1 - tick_x0 - 1, tick_y1 - tick_y0 - 1), 7)
    tick = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    tick.paste(Image.fromarray(tick_rgb.astype(np.uint8), "RGB"), (tick_x0, tick_y0), tick_mask)
    art.alpha_composite(tick)

    # Keep every pixel inside the glass case and finish with a faint lit top edge.
    trimmed = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    trimmed.paste(art, (0, 0), outer)
    edge = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    ImageDraw.Draw(edge).rounded_rectangle((38, 38, 986, 986), radius=226, outline=(255, 255, 255, 46), width=4)
    trimmed.alpha_composite(edge)
    return trimmed


def fit_font(name: str, text: str, size: int, max_width: int, variation: str | None = None) -> ImageFont.FreeTypeFont:
    for candidate in range(size, 20, -1):
        f = font(name, candidate, variation)
        if f.getlength(text) <= max_width:
            return f
    return font(name, 21, variation)


def make_wide_tile(master: Image.Image) -> Image.Image:
    w, h = 620, 300
    canvas = diagonal_field(w, h, (34, 42, 49), (11, 14, 17), glows=[(0.27, 0.5, 0.48, 0.7, (196, 171, 132), 0.14)])
    draw = ImageDraw.Draw(canvas)
    icon = master.resize((164, 164), Image.Resampling.LANCZOS)
    canvas.alpha_composite(icon, (48, 68))
    word = fit_font("seguisb.ttf", "RandomDraw", 56, w - 236 - 42)
    draw.text((236, 137), "RandomDraw", font=word, fill=(236, 238, 240, 255), anchor="lm")
    tick = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(tick).rounded_rectangle((240, 176, 308, 182), radius=3, fill=(196, 171, 132, 255))
    canvas.alpha_composite(tick)
    mask = rounded_mask((w, h), (0, 0, w - 1, h - 1), 34)
    result = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    result.paste(canvas, (0, 0), mask)
    return result


def make_splash(master: Image.Image) -> Image.Image:
    w, h = 1240, 600
    canvas = diagonal_field(w, h, (19, 25, 30), (7, 9, 11), glows=[(0.35, 0.45, 0.42, 0.75, (196, 171, 132), 0.12)])
    draw = ImageDraw.Draw(canvas)
    icon_size = 208
    word = font("seguisb.ttf", 72)
    glyph_w = word.getlength("RandomDraw")
    gap = 34
    total = icon_size + gap + glyph_w
    left = int((w - total) / 2)
    icon = master.resize((icon_size, icon_size), Image.Resampling.LANCZOS)
    canvas.alpha_composite(icon, (left, (h - icon_size) // 2))
    text_x = left + icon_size + gap
    draw.text((text_x, 260), "RandomDraw", font=word, fill=(236, 238, 240, 255), anchor="lm")
    subtitle = font("msyh.ttc", 24)
    draw.text((text_x + 2, 315), "随机抽取 · 安静而精确", font=subtitle, fill=(170, 178, 185, 255), anchor="lm")
    tick = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(tick).rounded_rectangle((text_x + 2, 357, text_x + 82, 363), radius=3, fill=(196, 171, 132, 255))
    canvas.alpha_composite(tick)
    return canvas


def main() -> None:
    if not ASSETS.is_dir():
        raise SystemExit(f"Assets directory not found: {ASSETS}")
    ASSETS.mkdir(parents=True, exist_ok=True)
    PREVIEW.parent.mkdir(parents=True, exist_ok=True)

    master = draw_icon_master()
    master.save(PREVIEW.with_name("brand-icon-master.png"))
    master.resize((512, 512), Image.Resampling.LANCZOS).save(PREVIEW)

    def square(name: str, size: int) -> None:
        master.resize((size, size), Image.Resampling.LANCZOS).save(ASSETS / name, optimize=True)

    square("AppIcon.png", 128)
    square("LockScreenLogo.scale-200.png", 48)
    square("Square150x150Logo.scale-200.png", 300)
    square("Square44x44Logo.scale-200.png", 88)
    square("Square44x44Logo.targetsize-24_altform-unplated.png", 24)
    square("Square44x44Logo.targetsize-48_altform-lightunplated.png", 48)
    square("StoreLogo.png", 50)
    make_wide_tile(master).save(ASSETS / "Wide310x150Logo.scale-200.png", optimize=True)
    make_splash(master).save(ASSETS / "SplashScreen.scale-200.png", optimize=True)

    ico_sizes = [(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)]
    ico_base = master.resize((256, 256), Image.Resampling.LANCZOS)
    ico_base.save(ASSETS / "AppIcon.ico", format="ICO", sizes=ico_sizes)
    print(f"Wrote brand assets to {ASSETS}")


if __name__ == "__main__":
    main()
