#!/usr/bin/env python3
"""앱 아이콘과 시작 화면 그림을 그린다. 결과는 assets/icon/ 에 쓴다.

장난감 도시의 건물 셋을 흰 공이 깨는 그림이다. 색과 글꼴은 게임 화면(src/cs/ui/UiKit.cs)의 것을 쓴다.
실행 (저장소 루트에서): python3 tools/make_icon.py     (Pillow 가 있어야 한다)
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "assets" / "icon"
INK, CORAL, GOLD, MINT, SKY, WHITE = "#14213D", "#F0645A", "#F5A623", "#3DBE8B", "#6FB8FF", "#FFFFFF"
WATER = "#4FB6D8"
S = 4  # 크게 그려서 줄인다


def building(d, x, base, w, h, color, rows, cols):
    """앞에서 본 도톰한 건물. 테두리와 창을 그린다."""
    r = w * 0.16
    d.rounded_rectangle([x, base - h, x + w, base], r, fill=color, outline=INK, width=int(w * 0.07))
    d.rounded_rectangle([x + w * 0.1, base - h + w * 0.09, x + w * 0.9, base - h + w * 0.2], w * 0.05, fill=(255, 255, 255, 90))
    pad, gap = w * 0.2, w * 0.1
    cw = (w - pad * 2 - gap * (cols - 1)) / cols
    for r_ in range(rows):
        for c in range(cols):
            wx = x + pad + c * (cw + gap)
            wy = base - h + w * 0.32 + r_ * (cw + gap)
            if wy + cw < base - w * 0.12:
                d.rounded_rectangle([wx, wy, wx + cw, wy + cw], cw * 0.2, fill=INK)


def sky(n, ground):
    """하늘 바탕. ground 가 참이면 아래에 풀밭 띠와 강을 그린다."""
    img = Image.new("RGBA", (n, n))
    d = ImageDraw.Draw(img)
    top, low = (0x8F, 0xD0, 0xF5), (0xCF, 0xEF, 0xFB)
    for y in range(n):
        d.line([(0, y), (n, y)], fill=tuple(round(top[i] + (low[i] - top[i]) * y / n) for i in range(3)) + (255,))
    if ground:
        d.rectangle([0, n * 0.8, n, n], fill=WATER)
        d.rectangle([0, n * 0.775, n, n * 0.8], fill="#9BDD8F")
    return img


def art(size, with_sky):
    """아이콘의 그림. with_sky 가 거짓이면 바탕 없이 그림만 그린다(적응형 아이콘의 앞 그림)."""
    n = size * S
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img, "RGBA")
    u = n / 100.0
    base = 78 * u
    building(d, 21 * u, base, 18 * u, 30 * u, MINT, 3, 2)
    building(d, 60 * u, base, 19 * u, 37 * u, GOLD, 4, 2)
    # 가운데 건물은 공에 맞아 위가 깨졌다
    building(d, 40 * u, base, 19 * u, 44 * u, CORAL, 5, 2)
    chip = [(47 * u, 32 * u), (61 * u, 32 * u), (61 * u, 42 * u), (55 * u, 38 * u), (51 * u, 44 * u), (47 * u, 39 * u)]
    mask = Image.new("L", (n, n), 0)
    ImageDraw.Draw(mask).polygon(chip, fill=255)
    img.paste((0, 0, 0, 0), mask=mask)
    d = ImageDraw.Draw(img, "RGBA")
    d.line([chip[2], chip[3], chip[4], chip[5], (47 * u, 34 * u)], fill=INK, width=int(1.3 * u), joint="curve")
    # 튄 조각
    for cx, cy, r, col, rot in [(66, 24, 3.2, CORAL, 20), (72, 33, 2.4, GOLD, 50), (45, 21, 2.6, CORAL, 70), (37, 30, 2.0, WHITE, 35), (60, 17, 2.0, WHITE, 10)]:
        piece = Image.new("RGBA", (int(r * 4 * u), int(r * 4 * u)), (0, 0, 0, 0))
        pd = ImageDraw.Draw(piece)
        pd.rounded_rectangle([r * u, r * u, r * 3 * u, r * 3 * u], r * 0.4 * u, fill=col, outline=INK, width=int(0.9 * u))
        piece = piece.rotate(rot, resample=Image.BICUBIC)
        img.alpha_composite(piece, (int(cx * u - r * 2 * u), int(cy * u - r * 2 * u)))
    d = ImageDraw.Draw(img, "RGBA")
    # 공과 꼬리
    bx, by, br = 55 * u, 24 * u, 6.2 * u
    for k in range(14, 0, -1):
        t = k / 14.0
        px, py = bx - t * 21 * u, by + t * 43 * u
        rr = br * (1.0 - t * 0.75)
        d.ellipse([px - rr, py - rr, px + rr, py + rr], fill=(255, 255, 255, int(150 * (1.0 - t))))
    d.ellipse([bx - br, by - br, bx + br, by + br], fill=WHITE, outline=INK, width=int(1.5 * u))
    # 패들
    d.rounded_rectangle([18 * u, 86 * u, 50 * u, 92 * u], 3 * u, fill=WHITE, outline=INK, width=int(1.3 * u))
    d.rounded_rectangle([22 * u, 87.6 * u, 46 * u, 89.4 * u], 0.9 * u, fill=CORAL)
    if with_sky:
        back = sky(n, True)
        back.alpha_composite(img)
        img = back
    return img.resize((size, size), Image.LANCZOS)


def rounded(img, radius_share):
    n = img.size[0]
    mask = Image.new("L", (n * 2, n * 2), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, n * 2, n * 2], n * 2 * radius_share, fill=255)
    out = Image.new("RGBA", img.size, (0, 0, 0, 0))
    out.paste(img, mask=mask.resize((n, n), Image.LANCZOS))
    return out


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    full = art(1024, True)
    rounded(full, 0.22).save(OUT / "icon.png")                      # 프로젝트 아이콘, 스토어 그림의 바탕
    rounded(full.resize((192, 192), Image.LANCZOS), 0.22).save(OUT / "icon_192.png")
    # 적응형 아이콘: 가운데 66%만 늘 보이므로 그림을 줄여 가운데에 둔다
    fg = Image.new("RGBA", (432, 432), (0, 0, 0, 0))
    small = art(300, False)
    fg.alpha_composite(small, (66, 60))
    fg.save(OUT / "icon_foreground.png")
    bg = sky(432, False)
    bg.save(OUT / "icon_background.png")
    # 시작 화면: 아이콘과 이름. 바탕색은 project.godot 의 boot_splash/bg_color 와 같다.
    splash = Image.new("RGBA", (720, 720), (0, 0, 0, 0))
    splash.alpha_composite(rounded(full.resize((360, 360), Image.LANCZOS), 0.22), (180, 60))
    sd = ImageDraw.Draw(splash)
    font = ImageFont.truetype(str(ROOT / "assets/fonts/Jua-Regular.ttf"), 112)
    for text, color, y in (("SMASH", CORAL, 452), ("CITY", INK, 560)):
        w = sd.textlength(text, font=font)
        sd.text(((720 - w) / 2, y), text, font=font, fill=color)
    splash.save(OUT / "splash.png")
    print("그림 5개를", OUT.relative_to(ROOT), "에 씀")


if __name__ == "__main__":
    main()
