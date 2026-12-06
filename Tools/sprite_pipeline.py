"""
Nano Banana 시트 → 게임용 스프라이트.

칸으로 자르기 → 마젠타 배경 지우기 → 작은 조각(워터마크 등) 버리기 → 목표 픽셀 크기로 줄이기
→ 고정 캔버스(발 기준선, 몸 무게중심을 가운데)에 놓기.

사용: python Tools/sprite_pipeline.py            (모든 시트)
      python Tools/sprite_pipeline.py hero       (이름에 hero가 들어간 작업만)
결과는 Assets/Art/<폴더>/<이름>.png. Unity 가져오기 설정은 Assets/Editor/ArtImporter.cs가 맞춘다
(PPU 32, Point, 압축 없음, 피벗 = 캔버스 아래 가운데에서 BASELINE 픽셀 위).
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "ClaudeWorkingSpace"
DST = ROOT / "Assets" / "Art"

CANVAS = 128      # 캐릭터 한 동작의 캔버스 (정사각형, 픽셀)
BASELINE = 8      # 캔버스 아래에서 발까지 (피벗 높이). ArtImporter와 같아야 한다

HERO_HEIGHT = 58  # 주인공이 서 있을 때 키 (픽셀) = 약 1.8칸


def load_rgba(path):
    return np.asarray(Image.open(path).convert("RGBA")).astype(np.float32)


def key_magenta(a):
    """마젠타 배경과 마젠타가 섞인 가장자리를 투명하게. a: HxWx4 float."""
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    # 배경: 빨강과 파랑이 높고 초록이 낮다
    mag = (r > 150) & (b > 140) & (g < 110) & (np.abs(r - b) < 90)
    # 가장자리 섞임: 초록보다 빨강, 파랑이 훨씬 큰 보라빛 (어두운 외곽선은 남긴다)
    fringe = (r - g > 70) & (b - g > 70) & (r + b > 260)
    alpha = np.where(mag | fringe, 0.0, 255.0)
    out = a.copy()
    out[..., 3] = alpha
    return out


def keep_main(a, min_ratio=0.03):
    """가장 큰 덩어리에 비해 아주 작은 조각(워터마크, 먼지)을 지운다."""
    mask = a[..., 3] > 0
    lab, n = ndimage.label(mask)
    if n <= 1:
        return a
    sizes = ndimage.sum(mask, lab, range(1, n + 1))
    keep = np.zeros(n + 1, bool)
    keep[1:] = sizes >= sizes.max() * min_ratio
    out = a.copy()
    out[..., 3] = np.where(keep[lab], out[..., 3], 0)
    return out


def bbox(a):
    ys, xs = np.nonzero(a[..., 3] > 0)
    return xs.min(), ys.min(), xs.max() + 1, ys.max() + 1


def downscale(a, factor):
    """미리 곱한 알파로 평균내어 줄인 뒤 알파를 0/255로 자른다 (배경색이 번지지 않게)."""
    h, w = a.shape[:2]
    nw, nh = max(1, round(w * factor)), max(1, round(h * factor))
    img = Image.fromarray(a.astype(np.uint8), "RGBA").convert("RGBa")
    img = img.resize((nw, nh), Image.Resampling.BOX).convert("RGBA")
    out = np.asarray(img).astype(np.float32)
    out[..., 3] = np.where(out[..., 3] >= 110, 255, 0)
    return out


def cells(a, cols, rows):
    h, w = a.shape[:2]
    cw, ch = w // cols, h // rows
    for j in range(rows):
        for i in range(cols):
            yield a[j * ch:(j + 1) * ch, i * cw:(i + 1) * cw]


def place(a, canvas=CANVAS, baseline=BASELINE, center_x=None):
    """발(아래 끝)을 기준선에, 몸 무게중심을 가운데에 두고 캔버스에 놓는다."""
    x0, y0, x1, y1 = bbox(a)
    part = a[y0:y1, x0:x1]
    if center_x is None:
        xs = np.nonzero(part[..., 3] > 0)[1]
        cx = float(np.median(xs))
    else:
        cx = center_x - x0
    out = np.zeros((canvas, canvas, 4), np.float32)
    ph, pw = part.shape[:2]
    top = canvas - baseline - ph
    left = int(round(canvas / 2 - cx))
    # 캔버스 밖으로 나가는 부분은 자른다 (경고)
    sy0, sx0 = max(0, -top), max(0, -left)
    dy0, dx0 = max(0, top), max(0, left)
    hh = min(ph - sy0, canvas - dy0)
    ww = min(pw - sx0, canvas - dx0)
    if sy0 or sx0 or hh < ph or ww < pw:
        print(f"    ! 캔버스 밖으로 잘림 ({pw}x{ph})")
    out[dy0:dy0 + hh, dx0:dx0 + ww] = part[sy0:sy0 + hh, sx0:sx0 + ww]
    return out


def save(a, folder, name, root=None):
    d = (root or DST) / folder
    d.mkdir(parents=True, exist_ok=True)
    Image.fromarray(a.astype(np.uint8), "RGBA").save(d / f"{name}.png")


def prep(cell):
    return keep_main(key_magenta(cell))


def character_sheet(file, cols, rows, names, folder, factor):
    a = load_rgba(SRC / file)
    for name, cell in zip(names, cells(a, cols, rows)):
        if not name:
            continue
        c = prep(cell)
        c = downscale(c, factor)
        print(f"  {folder}/{name}")
        save(place(c), folder, name)


def height_factor(file, cols, rows, index, target):
    """시트의 index번 칸(서 있는 자세)의 키가 target 픽셀이 되는 축소 배율."""
    a = load_rgba(SRC / file)
    c = prep(list(cells(a, cols, rows))[index])
    x0, y0, x1, y1 = bbox(c)
    return target / (y1 - y0)


HERO_BODY = ["idle", "walk_a", "walk_b", "charge", "jump_crouch", "jump_up", "dive", "land",
             "attack1", "attack2_alt", "attack3_alt", "charge_hold", "throw", "pull_alt", "ledge", "sealed"]
HERO_ATTACKS = ["attack2", "attack3", "charge_hold_alt", "pull"]
# 02b 시트는 주인공이 약 1.83배 크게 그려졌다 (투구 너비로 잼)
HERO_ATTACK_SHEET_RATIO = 1.83


def items(file):
    """03 부품: 칸마다 목표 크기가 다르다. 캔버스는 부품 크기에 딱 맞춘다(피벗은 ArtImporter가 이름으로 정한다)."""
    a = load_rgba(SRC / file)
    spec = [("axe", "h", 30), ("axe_frost", "match_axe", 0), ("shield", "h", 50), ("chain", "h", 6)]
    axe_factor = None
    for (name, mode, size), cell in zip(spec, cells(a, 2, 2)):
        c = prep(cell)
        x0, y0, x1, y1 = bbox(c)
        if mode == "h":
            f = size / (y1 - y0)
        else:
            f = axe_factor
        if name == "axe":
            axe_factor = f
        c = downscale(c[y0:y1, x0:x1], f)
        x0, y0, x1, y1 = bbox(c)
        print(f"  Hero/{name} {x1 - x0}x{y1 - y0}")
        save(c[y0:y1, x0:x1], "Hero", name)


def mirror_legs(folder, name, out, hip_from_feet=22):
    """
    다리만 좌우로 뒤집어 앞뒤 다리가 바뀐 동작을 만든다 (걷기·달리기 짜깁기).
    엉덩이 높이(발에서 hip_from_feet 픽셀) 아래를 다리 영역의 가운데를 축으로 뒤집는다.
    """
    a = np.asarray(Image.open(DST / folder / f"{name}.png")).copy()
    feet = CANVAS - BASELINE
    hy = feet - hip_from_feet
    low = a[hy:].copy()
    xs = np.nonzero(low[..., 3] > 0)[1]
    cx = int(round((xs.min() + xs.max()) / 2))
    m = np.zeros_like(low)
    for x in range(CANVAS):
        sx = 2 * cx - x
        if 0 <= sx < CANVAS:
            m[:, x] = low[:, sx]
    a[hy:] = m
    Image.fromarray(a).save(DST / folder / f"{out}.png")
    print(f"  {folder}/{out} (legs of {name} mirrored)")


def hero():
    f = height_factor("02_hero_body_v2.png", 4, 4, 0, HERO_HEIGHT)
    print(f"hero body factor {f:.4f}")
    character_sheet("02_hero_body_v2.png", 4, 4, HERO_BODY, "Hero", f)
    character_sheet("02b_hero_attacks_v1.png", 2, 2, HERO_ATTACKS, "Hero", f / HERO_ATTACK_SHEET_RATIO)
    items("03_hero_items_v1.png")
    # 걷기·달리기 전용 시트 (2026-11-30): 지나가는 자세(2번)를 주인공 키에 맞춘다
    sheet("18_hero_walkrun_v1.png", 4, 2, ["walk1", "walk2", "walk3", "walk4", "run1", "run2", "run3", "run4"],
          "Hero", {0: (1, HERO_HEIGHT + 2)}, margin=10)
    # mirror_legs는 발끝·무릎 방향까지 뒤집혀 하반신이 반대를 보게 되어 쓰지 않는다 (2026-11-30)


# 등급별 키 (픽셀, 1칸 = 32px): 잡몹 1칸, 베테랑 1.45칸, 엘리트 1.6칸, 수장 1.75칸 (2026-11-30 등급 크기 바로잡기)
GRUNT, VETERAN, ELITE, BOSS = 32, 46, 51, 56


def sheet(file, cols, rows, names, folder, scale, margin=0, min_ratio=0.03):
    """
    여러 캐릭터가 섞인 시트. names[i]가 None이면 건너뛴다. 이름에 '/'가 있으면 하위 폴더.
    scale: {줄 번호: (기준 칸 번호, 목표 키)} 줄마다 크기 기준. 키가 없는 줄은 바로 위 줄의 배율.
    margin: 칸 가장자리를 잘라 낼 픽셀 (격자선이 그려진 시트).
    """
    a = load_rgba(SRC / file)
    cs = list(cells(a, cols, rows))
    if margin:
        cs = [c[margin:-margin, margin:-margin] for c in cs]
    factor = None
    for r in range(rows):
        if r in scale:
            idx, target = scale[r]
            c = keep_main(key_magenta(cs[idx]), min_ratio)
            x0, y0, x1, y1 = bbox(c)
            factor = target / (y1 - y0)
        for i in range(cols):
            n = names[r * cols + i]
            if not n:
                continue
            c = keep_main(key_magenta(cs[r * cols + i]), min_ratio)
            c = downscale(c, factor)
            sub, name = (n.split("/") + [None])[:2] if "/" in n else (None, n)
            out = folder + ("/" + sub if sub else "")
            print(f"  {out}/{name}")
            save(place(c), out, name)


REACT = ["hurt", "stagger", "crushed", "launched", "tumble", "dead", "stunned"]


def bandit():
    names = ["idle", "walk_a", "walk_b", "run", "surprised", "windup", "strike", "hurt",
             "stagger", "crushed", "launched", "tumble", "dead", "flee", "beg", "stunned"]
    sheet("04_bandit_v1.png", 4, 4, names, "Bandit", {0: (1, GRUNT)})


def forest_special():
    names = ["Archer/idle", "Archer/walk", "Archer/draw", "Archer/release",
             "Thief/taunt", "Thief/run", "Thief/beg", "Thief/throw",
             "ShieldBearer/idle", "ShieldBearer/walk", "ShieldBearer/attack", "ShieldBearer/broken",
             "Hunter/idle", "Hunter/walk", "Hunter/windup", "Hunter/throw"]
    sheet("05_forest_special_v1.png", 4, 4, names, "Forest",
          {0: (0, VETERAN), 1: (0, ELITE), 2: (0, ELITE), 3: (0, ELITE)})


def forest_elite():
    names = ["idle", "walk_a", "walk_b", "surprised", "cast_windup", "cast", "throw", "curse",
             "hurt", "stagger", "crushed", "launched", "tumble", None, "stunned", "hop"]
    # 다른 캐릭터 조각이 섞여 들어와 작은 조각을 더 세게 지운다
    sheet("06_forest_elite_v1.png", 4, 4, names, "ForestElite", {0: (0, ELITE)}, min_ratio=0.12)


def bosses():
    names = ["Kairo/idle", "Kairo/dash", "Kairo/finisher", "Kairo/dive",
             "Bartel/idle", "Bartel/toss", "Bartel/snatch", "Bartel/flee",
             "Serun/idle", "Serun/throw", "Serun/fan", "Serun/hop",
             "Kairo/wall", "Kairo/shadow", "Bartel/taunt", "Serun/hang"]
    # 셋이 같은 배율로 그려졌다: 똑바로 선 세룬을 수장 키로
    sheet("07_bosses_v1.png", 4, 4, names, "Bosses", {0: (8, BOSS)}, margin=10)


def knights():
    names = ["Knight/idle", "Knight/walk", "Knight/windup", "Knight/strike",
             "Crossbow/idle", "Crossbow/walk", "Crossbow/aim", "Crossbow/shoot",
             "ShieldKnight/idle", "ShieldKnight/walk", "ShieldKnight/attack", "ShieldKnight/broken",
             "Knight/hurt", "Knight/crushed", "Knight/launched", "Knight/tumble"]
    sheet("08_knights_v1.jpg", 4, 4, names, "Kingdom",
          {0: (0, GRUNT), 1: (0, GRUNT), 2: (0, ELITE), 3: (0, GRUNT)}, margin=6)


def paladin():
    names = ["idle", "walk_a", "walk_b", "spot", "cast_windup", "cast", "mace_windup", "mace_strike",
             "pray", "hurt", "stagger", "crushed", "launched", "tumble", "dead", "stunned"]
    sheet("09_paladin_v1.png", 4, 4, names, "Paladin", {0: (0, ELITE)}, margin=5)


# 아우렐 v2: 투구의 금색 세로줄과 꼭대기 장식이 십자가로 보여 강철색으로 바꾼다 (칸마다 투구 상자, 원본 픽셀)
AUREL_HELMS = [(220, 30, 300, 150), (710, 30, 790, 150), (1190, 30, 1275, 150), (1670, 55, 1760, 170),
               (130, 525, 210, 640), (700, 540, 790, 660), (1200, 550, 1290, 670), (1695, 600, 1800, 720),
               (210, 1015, 290, 1130), (700, 1030, 800, 1150), (1195, 1020, 1290, 1150), (1680, 1020, 1770, 1150),
               (210, 1490, 300, 1620), (735, 1530, 830, 1650), (1235, 1520, 1330, 1650), (1720, 1660, 1800, 1780)]


def degild(a, boxes, scale=1.06, pad=12):
    """상자 안의 금색 픽셀을 밝기를 살린 강철색으로."""
    a = a.copy()
    for x0, y0, x1, y1 in boxes:
        x0, y0 = int(x0 * scale) - pad, int(y0 * scale) - pad
        x1, y1 = int(x1 * scale) + pad, int(y1 * scale) + pad
        r = a[y0:y1, x0:x1]
        R, G, B = r[..., 0], r[..., 1], r[..., 2]
        gold = (R > 110) & (G > 70) & (B < R * 0.6) & (R - B > 60) & (G < R * 0.95)
        lum = 0.3 * R + 0.59 * G + 0.11 * B
        steel = np.stack([lum * 0.92, lum * 0.95, lum * 1.02], -1)
        r[..., :3] = np.where(gold[..., None], np.clip(steel, 0, 255), r[..., :3])
    return a


def aurel():
    names = ["idle", "walk_a", "walk_b", "brace", "recoil", "sentence", "slam_windup", "slam",
             "command", "shield_break", "idle2", "walk2", "slam_windup2", "slam2", "hurt", "defeated"]
    src = SRC / "10_aurel_v2.png"
    fixed = SRC / "_10_aurel_v2_degild.png"
    Image.fromarray(degild(load_rgba(src), AUREL_HELMS).astype(np.uint8), "RGBA").save(fixed)
    sheet(fixed.name, 4, 4, names, "Aurel", {0: (2, 62)}, margin=10)


# ---------- 배경 ----------

def seamless_opaque(a, overlap):
    """불투명 그림의 오른쪽 끝을 왼쪽 시작과 섞어 좌우로 이어지게 한다 (폭이 overlap만큼 준다)."""
    w = a.shape[1]
    out = a[:, :w - overlap].copy()
    t = np.linspace(0, 1, overlap)[None, :, None]
    out[:, :overlap, :3] = a[:, w - overlap:, :3] * (1 - t) + a[:, :overlap, :3] * t
    return out


def trim_to_gaps(a, search=0.25):
    """투명 층: 양 끝에서 가장 비어 있는 세로줄을 찾아 거기서 잘라 이어 붙여도 끊기지 않게 한다."""
    w = a.shape[1]
    fill = (a[..., 3] > 0).mean(0)
    n = int(w * search)
    left = int(np.argmin(fill[:n]))
    right = w - n + int(np.argmin(fill[w - n:]))
    return a[:, left:right + 1]


def background(file, folder, far_box, mid_box=None, overlap=48, inpaint=None):
    """far_box/mid_box: (x0, y0, x1, y1) 원본 픽셀. 먼 층은 불투명, 가까운 층은 마젠타를 지운다."""
    a = load_rgba(SRC / file)
    if inpaint:
        import cv2
        rgb = a[..., :3].astype(np.uint8)[..., ::-1].copy()
        m = np.zeros(rgb.shape[:2], np.uint8)
        for x0, y0, x1, y1 in inpaint:
            m[y0:y1, x0:x1] = 255
        rgb = cv2.inpaint(rgb, m, 9, cv2.INPAINT_TELEA)
        a[..., :3] = rgb[..., ::-1]
    x0, y0, x1, y1 = far_box
    far = a[y0:y1, x0:x1].copy()
    far[..., 3] = 255
    save(seamless_opaque(far, overlap), folder, "far")
    print(f"  {folder}/far")
    if mid_box:
        x0, y0, x1, y1 = mid_box
        mid = key_magenta(a[y0:y1, x0:x1])
        # 배경 층은 가장자리에 보랏빛이 남기 쉽다: 빨강·파랑이 초록보다 뚜렷이 큰 픽셀은 지운다
        r, g, b = mid[..., 0], mid[..., 1], mid[..., 2]
        purple = (r - g > 35) & (b - g > 35)
        mid[..., 3] = np.where(purple, 0, mid[..., 3])
        save(trim_to_gaps(mid), folder, "mid")
        print(f"  {folder}/mid")


# ---------- 지형과 소품 ----------
def unwatermark(a):
    """Gemini 시트 오른쪽 아래의 반짝이 표시를 주변 픽셀로 메운다 (2048px 시트 기준 위치)."""
    import cv2
    h, w = a.shape[:2]
    if w < 2000:
        return a
    # 반짝이는 늘 같은 자리, 같은 크기다: 둥근 영역을 통째로 메운다
    m = np.zeros((h, w), np.uint8)
    cv2.circle(m, (int(w * 0.946), int(h * 0.946)), int(w * 0.026), 255, -1)
    rgb = cv2.inpaint(a[..., :3].astype(np.uint8)[..., ::-1].copy(), m, 7, cv2.INPAINT_TELEA)
    out = a.copy()
    out[..., :3] = rgb[..., ::-1]
    return out


TERRAIN_SCALE = 1 / 8  # Gemini가 대략 8픽셀을 한 덩어리로 그린다 → 게임 픽셀 1개


def seamless_tile(a, overlap=6, vertical=True):
    """작게 줄인 무늬를 가장자리끼리 섞어 반복해도 이음매가 덜 보이게."""
    a = seamless_opaque(a, overlap)
    if vertical:
        a = np.transpose(seamless_opaque(np.transpose(a, (1, 0, 2)), overlap), (1, 0, 2))
    return a


def kit(file, cols, rows, names, folder, region=None, margin=0, textures=(), wrap_v=(), scale=TERRAIN_SCALE):
    """
    지형 부품: names[i]가 textures에 있으면 칸을 꽉 채운 반복 무늬(마젠타가 있으면 위쪽만 투명),
    아니면 마젠타 위의 물건(작은 조각을 지우고 꼭 맞게 자른다). wrap_v: 위아래로도 반복하는 무늬.
    region: 시트 안에서 칸들이 있는 영역 (x0, y0, x1, y1).
    """
    a = unwatermark(load_rgba(SRC / file))
    if region:
        x0, y0, x1, y1 = region
        a = a[y0:y1, x0:x1]
    for n, c in zip(names, cells(a, cols, rows)):
        if not n:
            continue
        if margin:
            c = c[margin:-margin, margin:-margin]
        k = key_magenta(c)
        if n in textures:
            t = downscale(k, scale)
            # Gemini가 칸 가장자리에 그린 테두리 선이 반복될 때마다 세로줄(이음매)로 보인다: 가장자리를 2px 잘라 낸다
            t = t[2:-2, 2:-2] if n in wrap_v else t[:, 2:-2]
            t = seamless_tile(t, vertical=n in wrap_v)
            out = t
        else:
            k = keep_main(k, 0.02)
            # 물건 가장자리의 보랏빛(마젠타가 섞인 픽셀)을 지운다
            r_, g_, b_ = k[..., 0], k[..., 1], k[..., 2]
            k[..., 3] = np.where((r_ - g_ > 40) & (b_ - g_ > 40), 0, k[..., 3])
            x0, y0, x1, y1 = bbox(k)
            t = downscale(k[y0:y1, x0:x1], scale)
            bx0, by0, bx1, by1 = bbox(t)
            out = t[by0:by1, bx0:bx1]
        print(f"  {folder}/{n} {out.shape[1]}x{out.shape[0]}")
        save(out, folder, n)


def forest():
    background("11_forest_bg_v1.png", "BG/Forest", (0, 0, 1200, 446), (0, 450, 1200, 896), overlap=40)
    names = ["ground_top", "earth", "rock", "rock_top", None, "log",
             "palisade", "palisade_cracked", "cave_door", "cave_door_cracked", "hut_door", "hut_door_cracked",
             "rotten_floor", "rotten_floor_cracked", "notice_board", "donation_box"]
    kit("12_forest_terrain_v1.png", 4, 4, names, "Terrain/Forest",
        textures=("ground_top", "earth", "rock", "rock_top"), wrap_v=("earth", "rock"))


def cave():
    background("13_cave_v1.png", "BG/Cave", (0, 0, 2048, 1010))
    names = ["floor_top", "rock", "scaffold", "plank_wall", "plank_wall_cracked", "portcullis", "torch", "loot"]
    kit("13_cave_v1.png", 4, 2, names, "Terrain/Cave", region=(0, 1030, 2048, 2048), margin=8,
        textures=("floor_top", "rock"), wrap_v=("rock",))


def kingdom():
    background("14_kingdom_bg_v1.png", "BG/Kingdom", (0, 0, 2528, 846), (0, 850, 2528, 1696))
    names = ["street_top", "stone", "castle_wall", "castle_wall_top", "roof_floor", "roof_floor_cracked",
             "cart", "cart_cracked", "outpost_gate", "outpost_gate_cracked", "castle_gate", "castle_gate_cracked",
             "moat", "stall", "watchtower", "rooftop"]
    kit("15_kingdom_terrain_v1.png", 4, 4, names, "Terrain/Kingdom",
        textures=("street_top", "stone", "castle_wall", "castle_wall_top", "moat"),
        wrap_v=("stone", "castle_wall"))


# 전당 배경의 7갈래 촛대(메노라 모양)를 지운다 (원본 픽셀, 대략)
HALL_CANDLES = [(520, 690, 700, 905), (760, 720, 820, 840), (1250, 720, 1310, 840), (1350, 690, 1530, 905)]


def hall():
    background("16_hall_v1.png", "BG/Hall", (0, 0, 2048, 1010), inpaint=HALL_CANDLES)
    names = ["marble_top", "marble", "balcony", None, None, None, "chains", "lectern"]
    kit("16_hall_v1.png", 4, 2, names, "Terrain/Hall", region=(0, 1030, 2048, 2048), margin=8,
        textures=("marble_top", "marble"), wrap_v=("marble",))


# 17 소품: 칸을 지키지 않아 물건마다 상자로 자른다 (원본 픽셀 y0, x0, y1, x1), 목표 높이(픽셀)
PROPS = [
    ("poster_criminal", (9, 39, 596, 483), 36),
    ("poster_hero", (9, 561, 596, 996), 36),
    ("poster_torn", (9, 1063, 626, 1528), 38),
    ("coin", (70, 1616, 463, 1988), 10),
    ("candle_stand", (479, 1698, 1159, 1947), 48),
    ("bundle", (613, 70, 1036, 452), 18),
    ("charm", (664, 643, 995, 903), 12),
    ("greatsword", (705, 940, 965, 1681), 14),
    ("chapel_door", (1053, 8, 1763, 514), 96),
    ("chapel_door_cracked", (1053, 530, 1763, 1026), 96),
    ("smoke_bomb", (1065, 1165, 1538, 1495), 14),
    ("poison_vial", (1176, 1708, 1507, 1927), 12),
    ("harpoon", (1790, 1043, 2029, 1589), 8),
    ("seal_slab", (1534, 1606, 2040, 2019), 26),
    ("arrow", (1842, 19, 1968, 524), 4),
]


RESOURCES = ROOT / "Assets" / "Resources"  # 실행 중에 이름으로 불러 쓰는 그림 (소품, UI)


def props():
    # 소품은 게임 코드가 이름으로 불러 쓰므로 Resources/Props에 둔다 (금화, 보따리, 투사체 등)
    a = unwatermark(load_rgba(SRC / "17_props_v1.png"))
    for name, (y0, x0, y1, x1), h in PROPS:
        k = keep_main(key_magenta(a[y0:y1, x0:x1]), 0.05)
        bx0, by0, bx1, by1 = bbox(k)
        k = k[by0:by1, bx0:bx1]
        t = downscale(k, h / k.shape[0])
        bx0, by0, bx1, by1 = bbox(t)
        t = t[by0:by1, bx0:bx1]
        print(f"  Props/{name} {t.shape[1]}x{t.shape[0]}")
        save(t, "Props", name, RESOURCES)


def upscale(a, k):
    """픽셀을 k배로 (가장 가까운 픽셀). UI는 그림 1픽셀 = 화면 기준(1080p) k픽셀."""
    return np.repeat(np.repeat(a, k, axis=0), k, axis=1)


# 20 UI 시트: 칸을 지키지 않아 덩어리마다 자른다. 원본 픽셀에서 각 부품의 대략 가운데
UI_PARTS = [
    ("button", (254, 254)), ("button_sel", (765, 254)), ("panel", (1280, 254)), ("dialog", (1791, 254)),
    ("cursor", (254, 774)), ("header", (767, 767)), ("track", (1534, 687)), ("fill_src", (1534, 846)),
    ("knob", (254, 1277)), ("check", (767, 1277)), ("check_on", (1279, 1277)), ("key", (1791, 1277)),
    ("key_wait", (254, 1791)), ("boss_frame", (1023, 1701)), ("boss_fill_src", (1023, 1881)), ("divider", (1791, 1791)),
]
UI_ART = 1 / 8   # Gemini 8픽셀 = 그림 1픽셀
UI_PIXEL = 3     # 그림 1픽셀 = 1080p 화면 3픽셀


def ui():
    a = unwatermark(load_rgba(SRC / "20_ui_kit.png"))
    k = key_magenta(a)
    mask = k[..., 3] > 0
    lab, n = ndimage.label(mask)
    sizes = ndimage.sum(mask, lab, range(1, n + 1))
    centers = ndimage.center_of_mass(mask, lab, range(1, n + 1))
    big = [i + 1 for i in range(n) if sizes[i] > 400]
    for name, (cx, cy) in UI_PARTS:
        # 가운데에 가장 가까운 큰 덩어리 + 그 덩어리와 겹치는 작은 덩어리(빛, 장식)
        best = min(big, key=lambda i: (centers[i - 1][1] - cx) ** 2 + (centers[i - 1][0] - cy) ** 2)
        sl = ndimage.find_objects((lab == best).astype(int))[0]
        y0, y1, x0, x1 = sl[0].start, sl[0].stop, sl[1].start, sl[1].stop
        part = k[y0:y1, x0:x1].copy()
        if name.endswith("_src"):
            # 막대 안의 붉은 부분만 (채움 막대)
            r_, g_, b_ = part[..., 0], part[..., 1], part[..., 2]
            red = (part[..., 3] > 0) & (r_ - g_ > 45) & (r_ - b_ > 25) & (r_ > 70)  # 마젠타 가장자리는 빼고
            red = ndimage.binary_opening(red, iterations=2)
            ys, xs = np.nonzero(red)
            part = part[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
            part[..., 3] = 255
            name = name[:-4]
        t = downscale(part, UI_ART)
        bx0, by0, bx1, by1 = bbox(t)
        t = upscale(t[by0:by1, bx0:bx1], UI_PIXEL)
        print(f"  UI/{name} {t.shape[1]}x{t.shape[0]}")
        save(t, "UI", name, RESOURCES)

    # 19 로고: Gemini 약 9픽셀 = 그림 1픽셀, 화면에는 2배
    a = unwatermark(load_rgba(SRC / "19_title_logo.png"))
    h, w = a.shape[:2]
    import cv2
    m = np.zeros((h, w), np.uint8)
    cv2.circle(m, (int(w * 0.968), int(h * 0.905)), int(h * 0.05), 255, -1)  # 이 그림은 가로가 길어 반짝이 자리가 다르다
    rgb = cv2.inpaint(a[..., :3].astype(np.uint8)[..., ::-1].copy(), m, 7, cv2.INPAINT_TELEA)
    a[..., :3] = rgb[..., ::-1]
    lg = keep_main(key_magenta(a), 0.002)
    x0, y0, x1, y1 = bbox(lg)
    t = downscale(lg[y0:y1, x0:x1], 1 / 9)
    bx0, by0, bx1, by1 = bbox(t)
    t = upscale(t[by0:by1, bx0:bx1], 2)
    print(f"  UI/logo {t.shape[1]}x{t.shape[0]}")
    save(t, "UI", "logo", RESOURCES)


# 21 디버프 그림: 4x4 칸 (행, 열), 목표 높이(그림 픽셀). 얼음(도끼째 그려짐), 빛기둥(번짐), 문양 A(X 모양), 일곱 별(시계처럼 보임)은 쓰지 않는다
DEBUFF_FX = [
    ("fx_bounty", (0, 0), 22), ("fx_band", (0, 1), 7), ("fx_knot", (0, 2), 12),
    ("fx_cuff", (1, 0), 9), ("fx_stake", (1, 1), 16), ("fx_rope", (1, 3), 4),
    ("fx_lantern", (2, 0), 14), ("fx_smoke", (2, 1), 24), ("fx_smoke_small", (2, 2), 12),
    ("fx_rune", (3, 1), 12), ("fx_rune2", (3, 2), 12),
]


def debuff_fx():
    a = unwatermark(load_rgba(SRC / "21_debuff_fx.png"))
    cs = a.shape[0] // 4
    for name, (r, c), h in DEBUFF_FX:
        cell = a[r * cs:(r + 1) * cs, c * cs:(c + 1) * cs]
        k = keep_main(key_magenta(cell), 0.01)
        x0, y0, x1, y1 = bbox(k)
        k = k[y0:y1, x0:x1]
        t = downscale(k, h / k.shape[0])
        if name in ("fx_band", "fx_knot", "fx_cuff"):
            # 문양이 영어 R처럼 읽힌다: 밝은 문양 픽셀을 바탕(띠·쇠) 색으로 덮는다
            op = t[..., 3] > 0
            lum = t[..., :3].mean(axis=2)
            base = np.median(t[op][:, :3], axis=0)
            glyph = op & ((lum > np.percentile(lum[op], 85)) | ((t[..., 0] > 150) & (t[..., 1] < 90)))
            t[glyph, :3] = base
        bx0, by0, bx1, by1 = bbox(t)
        t = t[by0:by1, bx0:bx1]
        print(f"  Props/{name} {t.shape[1]}x{t.shape[0]}")
        save(t, "Props", name, RESOURCES)


# 어두운 배경에서 묻히는 그림: 테두리용 흰 실루엣 (<이름>_sil). PropArt.Outline이 1픽셀씩 밀어 뒤에 깐다
SILHOUETTES = ["arrow", "harpoon", "poison_vial", "smoke_bomb", "coin", "fx_rune", "fx_rune2", "fx_stake", "fx_cuff", "fx_lantern"]


def silhouettes():
    src = [(RESOURCES / "Props" / f"{n}.png", n) for n in SILHOUETTES]
    src.append((DST / "Hero" / "chain.png", "chain"))  # 족쇄·봉인 사슬 고리 (주인공 사슬 그림)
    for path, n in src:
        a = load_rgba(path)
        a[..., :3] = 255
        a[..., 3] = np.where(a[..., 3] > 0, 255, 0)
        print(f"  Props/{n}_sil {a.shape[1]}x{a.shape[0]}")
        save(a, "Props", f"{n}_sil", RESOURCES)


JOBS = {"debuff_fx": debuff_fx, "silhouettes": silhouettes, "hero": hero, "bandit": bandit, "forest_special": forest_special, "forest_elite": forest_elite,
        "bosses": bosses, "knights": knights, "paladin": paladin, "aurel": aurel,
        "forest": forest, "cave": cave, "kingdom": kingdom, "hall": hall, "props": props, "ui": ui}

if __name__ == "__main__":
    want = sys.argv[1:]
    for key, job in JOBS.items():
        if not want or any(w in key for w in want):
            print(f"[{key}]")
            job()
