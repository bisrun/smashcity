#!/usr/bin/env python3
"""판 둘레의 풍경을 굽는다.

판(벽돌이 놓이는 자리)의 좌우와 위쪽 바깥에 있는 실제 건물, 길, 물, 공원을 받아 map.json 의 "rim" 에 넣는다.
화면이 판보다 넓게 보일 때(조작 띠를 두거나 화면이 넓은 기기) 옆이 비어 보이지 않게 하려는 것이다.
그림일 뿐이고 판정과는 무관하다. 판 안쪽 데이터(셀, 통로)는 건드리지 않는다.

    python3 tools/stage_baker/rim.py seoul/jamsil      한 스테이지
    python3 tools/stage_baker/rim.py all               전부

받은 원본은 .cache/<도시>__<스테이지>__rim.json 에 둔다(커밋하지 않는다).
"""
import json
import math
import sys
import time
import urllib.parse
import urllib.request

from shapely.geometry import LineString, Polygon, box
from shapely.ops import unary_union
from shapely.validation import make_valid

import bake

W, H = bake.W, bake.H
SIDE = 330     # 좌우로 더 받는 폭 (m)
TOP = 200      # 위로 더 받는 폭
BOARD = box(0, 0, W, H)
AREA = box(-SIDE, 0, W + SIDE, H + TOP).difference(BOARD.buffer(2))
ROAD_W = dict(trunk=30, primary=30, secondary=24, tertiary=14, residential=9, unclassified=9, living_street=7, pedestrian=7)
MAX_BUILDINGS = 900


def fetch(stage):
    path = bake.CACHE / (stage["key"].replace("/", "__") + "__rim.json")
    if path.exists() and path.stat().st_size > 1000:
        return json.loads(path.read_text())["elements"]
    bake.CACHE.mkdir(exist_ok=True)
    kx, ky = 111320 * math.cos(math.radians(stage["lat"])), 110950
    th = math.radians(stage["rot"])
    cs, sn = math.cos(th), math.sin(th)
    lats, lons = [], []
    for x, y in ((-SIDE, 0), (W + SIDE, 0), (W + SIDE, H + TOP), (-SIDE, H + TOP)):
        dx, dy = x - W / 2, y - H / 2
        e, n = dx * cs + dy * sn, -dx * sn + dy * cs
        lats.append(stage["lat"] + n / ky)
        lons.append(stage["lon"] + e / kx)
    b = "%.5f,%.5f,%.5f,%.5f" % (min(lats), min(lons), max(lats), max(lons))
    q = f"""[out:json][timeout:120];
(
  way["building"]({b});
  way["highway"~"^(trunk|primary|secondary|tertiary|residential|unclassified|living_street|pedestrian)$"]({b});
  way["natural"~"^(water|wood)$"]({b}); relation["natural"="water"]({b});
  way["leisure"~"^(park|garden)$"]({b});
  way["landuse"~"^(grass|forest|meadow)$"]({b});
);
out geom({b});"""
    last = None
    for attempt in range(6):
        url = bake.ENDPOINTS[attempt % len(bake.ENDPOINTS)]
        try:
            req = urllib.request.Request(url, data=urllib.parse.urlencode({"data": q}).encode(), headers={"User-Agent": "stage-baker/1.0"})
            with urllib.request.urlopen(req, timeout=150) as r:
                text = r.read().decode("utf-8")
            data = json.loads(text)
            if data.get("elements"):
                path.write_text(text)
                time.sleep(2)
                return data["elements"]
            last = "빈 결과"
        except Exception as e:
            last = repr(e)[:120]
        time.sleep(4 + attempt * 4)
    raise RuntimeError("OSM 을 받지 못했다: %s (%s)" % (stage["key"], last))


def build(stage, raw):
    kx, ky = 111320 * math.cos(math.radians(stage["lat"])), 110950
    th = math.radians(stage["rot"])
    cs, sn = math.cos(th), math.sin(th)

    def P(p):
        e, n = (p["lon"] - stage["lon"]) * kx, (p["lat"] - stage["lat"]) * ky
        return (W / 2 + e * cs - n * sn, H / 2 + e * sn + n * cs)

    def poly_of(e):
        if e["type"] == "way":
            pts = [P(p) for p in e.get("geometry", []) if p]
            if len(pts) < 4:
                return None
            g = make_valid(Polygon(pts))
        else:
            rings = []
            for m in e.get("members", []):
                pts = [P(p) for p in (m.get("geometry") or []) if p]
                if m.get("role") != "inner" and len(pts) >= 4 and pts[0] == pts[-1]:
                    rings.append(make_valid(Polygon(pts)))
            if not rings:
                return None
            g = unary_union(rings)
        g = g.intersection(AREA)
        return None if g.is_empty else g

    def polys(g):
        return [p for p in getattr(g, "geoms", [g]) if p.geom_type == "Polygon" and not p.is_empty]

    def ring(p):
        return [int(round(v)) for xy in list(p.exterior.coords)[:-1] for v in xy]

    buildings, roads, greens, waters = [], [], [], []
    for e in raw:
        t = e.get("tags") or {}
        if e["type"] == "way" and t.get("highway") in ROAD_W:
            pts = [P(p) for p in e.get("geometry", []) if p]
            if len(pts) >= 2:
                ln = LineString(pts).intersection(AREA)
                for l in getattr(ln, "geoms", [ln]):
                    if l.geom_type == "LineString" and l.length > 25:
                        l = l.simplify(1.5)
                        roads.append(dict(l=[int(round(v)) for xy in l.coords for v in xy], w=ROAD_W[t["highway"]]))
            continue
        g = poly_of(e)
        if g is None:
            continue
        if "building" in t:
            lv = 3
            try:
                lv = max(1, int(float(t.get("building:levels", 3))))
            except ValueError:
                pass
            for p in polys(g):
                if p.area >= 120:
                    buildings.append((p, lv))
        elif t.get("natural") == "water":
            waters.append(g)
        else:
            greens.append(g)
    buildings.sort(key=lambda b: -b[0].area)
    water = unary_union(waters) if waters else None
    green = unary_union(greens) if greens else None
    return dict(
        side=SIDE, top=TOP,
        buildings=[dict(p=ring(p.simplify(1.5)), lv=lv) for p, lv in buildings[:MAX_BUILDINGS] if len(p.simplify(1.5).exterior.coords) >= 4],
        roads=roads,
        water=[ring(p.simplify(2.0)) for p in polys(water) if p.area > 600] if water is not None else [],
        parks=[ring(p.simplify(2.5)) for p in polys(green) if p.area > 1200] if green is not None else [],
    )


def main():
    want = sys.argv[1:] or ["all"]
    for stage in bake.all_stages():
        if "all" not in want and stage["key"] not in want:
            continue
        target = bake.STAGES / stage["region"] / stage["id"] / "map.json"
        if not target.exists():
            continue
        rim = build(stage, fetch(stage))
        m = json.loads(target.read_text())
        m["rim"] = rim
        target.write_text(json.dumps(m, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
        print(stage["key"], "건물", len(rim["buildings"]), "길", len(rim["roads"]), "물", len(rim["water"]), "공원", len(rim["parks"]),
              len(json.dumps(rim, separators=(",", ":"))) // 1024, "KB", flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
