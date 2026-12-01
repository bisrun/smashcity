#!/usr/bin/env python3
"""Play 스토어 등록정보에 올릴 그림을 만든다. 결과는 store/ 에 쓴다.

  store/icon_512.png          앱 아이콘 (512×512, 모서리는 스토어가 둥글린다)
  store/feature_1024x500.png  대표 이미지
  store/shot_1.png ~          휴대전화 스크린샷 (1080×1920). store/raw/ 의 게임 화면에 문구를 얹는다.

게임 화면은 아래처럼 찍어 store/raw/ 에 둔다(900×1600).
  SMASHCITY_STAGE=tokyo/asakusa SMASHCITY_AUTOPLAY=1 SMASHCITY_SHOT_AFTER=18 SMASHCITY_SHOT=store/raw/tokyo.png godot --path . --resolution 900x1600
  SMASHCITY_STAGE=seoul/jamsil SMASHCITY_AUTOPLAY=1 SMASHCITY_ITEM=storm SMASHCITY_SHOT_AFTER=2.8 SMASHCITY_SHOT=store/raw/storm.png godot --path . --resolution 900x1600
  SMASHCITY_STAGE=paris/eiffel SMASHCITY_AUTOPLAY=1 SMASHCITY_SHOT_AFTER=16 SMASHCITY_SHOT=store/raw/paris.png godot --path . --resolution 900x1600
  SMASHCITY_STAGE=seoul/gangnam SMASHCITY_DEMO_RESULT=1 SMASHCITY_SCREEN=map SMASHCITY_SHOT=store/raw/map.png godot --path . --resolution 900x1600
  SMASHCITY_SCREEN=title SMASHCITY_SHOT=store/raw/title.png godot --path . --resolution 900x1600

실행 (저장소 루트에서): python3 tools/make_store.py     (Pillow 가 있어야 한다)
"""
import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, str(Path(__file__).resolve().parent))
import make_icon as icon  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "store"
FONT = str(ROOT / "assets/fonts/Jua-Regular.ttf")
INK, CORAL, WHITE = "#14213D", "#F0645A", "#FFFFFF"

# 스크린샷의 차례와 문구. 첫 줄은 크게, 둘째 줄은 작게 쓴다.
SHOTS = [
    ("tokyo", "진짜 도시가 벽돌이 된다", "지도 위의 건물을 공으로 시원하게"),
    ("storm", "공이 사방으로 쏟아진다", "BALL STORM 한 번에 공 10개"),
    ("paris", "랜드마크를 무너뜨려라", "도시의 명소를 찾아 부수면 클리어"),
    ("map", "10개 도시, 100개 스테이지", "서울에서 뉴욕까지 세계 일주"),
    ("title", "한 손으로 3분 한 판", "언제든 가볍게 SMASH CITY"),
]


def centered(d, text, y, size, color, width):
    font = ImageFont.truetype(FONT, size)
    while d.textlength(text, font=font) > width - 80 and size > 20:
        size -= 2
        font = ImageFont.truetype(FONT, size)
    d.text(((width - d.textlength(text, font=font)) / 2, y), text, font=font, fill=color)


def screenshot(name, head, sub):
    w, h = 1080, 1920
    img = icon.sky(h, False).resize((w, h))
    d = ImageDraw.Draw(img)
    centered(d, head, 70, 84, INK, w)
    centered(d, sub, 180, 44, CORAL, w)
    raw = Image.open(OUT / "raw" / f"{name}.png").convert("RGBA")
    raw = raw.crop((0, 0, raw.width, raw.height - 44))      # 구석의 fps 숫자를 잘라 낸다
    sw = 860
    sh = round(raw.height * sw / raw.width)
    raw = raw.resize((sw, sh), Image.LANCZOS)
    x, y = (w - sw) // 2, 290
    mask = Image.new("L", (sw, sh), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, sw, sh], 48, fill=255)
    d.rounded_rectangle([x - 12, y - 12, x + sw + 12, y + sh + 12], 58, fill=INK)
    img.paste(raw, (x, y), mask)
    return img.convert("RGB")


def feature():
    w, h = 1024, 500
    img = icon.sky(w, False).crop((0, 0, w, h))
    art = icon.art(440, False)
    img.alpha_composite(art, (40, 40))
    d = ImageDraw.Draw(img)
    big = ImageFont.truetype(FONT, 150)
    d.text((500, 60), "SMASH", font=big, fill=CORAL)
    d.text((500, 205), "CITY", font=big, fill=INK)
    d.text((506, 380), "도시를 시원하게 부수는 벽돌깨기", font=ImageFont.truetype(FONT, 36), fill=INK)
    return img.convert("RGB")


def main():
    OUT.mkdir(exist_ok=True)
    icon.art(512, True).convert("RGB").save(OUT / "icon_512.png")
    feature().save(OUT / "feature_1024x500.png")
    for i, (name, head, sub) in enumerate(SHOTS, 1):
        screenshot(name, head, sub).save(OUT / f"shot_{i}.png")
    print("그림", 2 + len(SHOTS), "개를 store/ 에 씀")


if __name__ == "__main__":
    main()
