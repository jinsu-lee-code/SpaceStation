# sp4_builder: 지구급 상징 모듈 항성 프리즘 내부 템플릿 "빛 꽃잎 연꽃" (4단계 성운 키트 — tycoon 전용, 결과 = BlenderWork/Interior_StellarPrism.blend)
#  칸 = 1 ~ 3층 5 × 5 + 4층 십자 5 + 5 ~ 7층 기둥 3 = 83칸, 원점 = 칸 (0,0,0) 가운데 · 칸 8 m, 모듈 가운데 (16, 16). 외형 × 8 (높이 = 외형 y × 8 + 0.78 — F −1.3 = 받침 윗면).
#  사용자 결정 (2026-12-05): 배치 시안 "이 배치로 진행", 꽃잎 = "빛 꽃잎" (은빛 테 + 옅게 빛나는 성운 막), 체험 = 빛 모아 해 밝히기 · 해 전망대 승강기 · 연꽃 배 뱃놀이,
#  미니게임 = 프리즘 빛길 퍼즐 · 연꽃 배 경주.
#  외형과 다른 곳 (걷기 · 머리 높이 때문, 내부만):
#   · 홀 바닥 1.95 (외형 1.53) = 정원 꽃잎 밑동 윗면과 같은 높이 (턱 없이 정원으로 올라감)
#   · 정원 꽃잎 기울기 2 → 12° (외형 22°) — 끝 비탈 20° 안, 끝 가까이 빛 장치 마루 (평평), 가장자리 난간
#   · 가운데 · 대각 빛 꽃잎은 씨방 어깨에서 솟게 (대각 r0 0.6 → 0.38 · y0 0.1 → 0.4, 가운데 r0 0.4 → 0.36 · y0 + 0.33) — 홀 · 다리 입구 위 머리 높이 2.2 m 넘게
#   · 수정 · 첨탑 = 승강기 관 (육각 수정 관 반지름 1.4)이 꿰뚫음 — 수정 위아래 끝은 관으로 이어짐, 해 = 반지름 3.0 (칸 위 경계 51.95 안)
#   · 꽃받침 = 유리 꽃잎 바닥 전망대 (외형 꽃받침은 전망대를 2 m 벽으로 막았음 — 내려다보게)
import bpy, bmesh, math, random
from mathutils import Vector, Matrix, noise
import numpy as np
g = globals()
exec(bpy.data.texts["int_common"].as_string(), g)
exec(bpy.data.texts["evo_kit"].as_string(), g)
exec(bpy.data.texts["evo2_kit"].as_string(), g)
import ast as _ast
def _load(text, names):
    t = bpy.data.texts.get(text)
    for node in _ast.parse(t.as_string()).body:
        if isinstance(node, (_ast.FunctionDef, _ast.ClassDef)) and node.name in names:
            exec(compile(_ast.Module([node], []), text, "exec"), g)
_load("oc_builder", {"planar_uv", "taper_tube"})
_load("sg3_builder", {"Batch", "revolve", "torus_u"})
_load("od3_builder", {"cr_curve", "relax", "arc_samples", "line_pts", "ebox", "pip", "seg_dist", "poly_dist"})

NAME = "EvoStellarPrism"
COLL = "INT_" + NAME
g["COLL"] = COLL
S, LIFT, F = 8.0, 0.78, -1.3
CX = CZ = 16.0
UP = Vector((0.0, 1.0, 0.0))
def H(ey):
    return ey * S + LIFT
EX0, EX1, EZ0, EZ1 = -3.95, 35.95, -3.95, 35.95
ROOM = [(EX0, EZ0), (EX1, EZ0), (EX1, EZ1), (EX0, EZ1)]
TOP0 = 19.95                                       # 1 ~ 3층 (5 × 5) 하늘 천장
CELLS = [(x, z) for x in range(5) for z in range(5)]
CELLS3 = set([(x, y, z) for y in range(3) for x in range(5) for z in range(5)] +
             [(2, 3, 2), (1, 3, 2), (3, 3, 2), (2, 3, 1), (2, 3, 3), (2, 4, 2), (2, 5, 2), (2, 6, 2)])
def top_at(x, z):
    # 그 자리 하늘 천장 (계단꼴: 바닥 5 × 5 = 19.95 · 4층 십자 = 27.95 · 기둥 = 51.95)
    inx, inz = 12.05 <= x <= 19.95, 12.05 <= z <= 19.95
    if inx and inz:
        return 51.95
    if (inx and 4.05 <= z <= 27.95) or (inz and 4.05 <= x <= 27.95):
        return 27.95
    return TOP0
DOORS = ([((c, 0, 0), (0, 0, -1)) for c in range(5)] + [((c, 0, 4), (0, 0, 1)) for c in range(5)] +
         [((0, 0, c), (-1, 0, 0)) for c in range(5)] + [((4, 0, c), (1, 0, 0)) for c in range(5)])   # 1층 둘레 스무 면 모두 (체크리스트 258)
RAIL_H = 1.05
SPOTS, PLANTS, BLOCK, MOVERS, EXP = [], [], [], [], []
rnd = random.Random(1205)

# 높이 · 반지름 (외형 × 8)
WATER = F - 0.35                                   # 은하수 연못 수면 (잔디보다 0.35 낮게 — 외형은 받침과 같은 높이)
POND_R, RIM_R0, RIM_R1, RIM_Y = 17.6, 17.55, 17.95, F + 0.12
DRUM_R = 8.4                                       # 외형 북 1.05
HALL_Y = 1.95                                      # 홀 바닥 (외형 1.53 + 0.42 — 정원 꽃잎 밑동과 같은 높이)
HALL_R = 8.3
POD = [(3.8, HALL_Y - 0.03), (3.84, 2.38), (3.44, 3.66), (2.72, 4.78), (1.52, 5.58), (0.0, 5.84)]   # 씨방 (외형 단면 × 8)
SHAFT, CAR_R, LIFT_HW = 0.85, 0.75, 0.5            # 승강기 (궤도 도시 틀을 줄임 — 두 사람) — 유리 관 · 칸 · 문 반폭
TUBE_R = 1.05                                      # 육각 수정 관 (꼭짓점 반지름 — 평면까지 0.91, 외형 첨탑 0.1 × 8 = 0.8에 가깝게)
DECK_Y = 43.08                                     # 해 전망대 바닥 (외형 꽃받침 5.25 + 0.3)
STOPS = (HALL_Y, DECK_Y)
SUN_C, SUN_R = Vector((CX, H(6.0), CZ)), 3.0       # 해 (외형 0.4 × 8 = 3.2 → 칸 위 경계 51.95 안으로 3.0)
BRIDGE_A = [45.0, 135.0, 225.0, 315.0]             # 다리 넷 (대각 — 정원 꽃잎 사이)
BR_HW = 1.05                                       # 다리 반폭 (홀 끝에서 정원 꽃잎 가장자리까지 0.33 m)
BR_PROF = [(23.5, F + 0.02), (19.5, -0.2), (15.6, 0.6), (12.4, 0.95), (DRUM_R + 0.2, HALL_Y)]   # 다리 윗면 (반지름 → 높이): 배 길 (12.6 ~ 15.4) 위 갑판 밑 ≥ 수면 + 1.9
LANE_R, LANE_HW = 14.0, 1.4                         # 연꽃 배 길 (뱃놀이 · 경주)
DOCK_A = -118.0                                     # 선착장 (앞 왼쪽, 다리 225°에서 17° 비킴)

def P(r, deg, y=0.0):
    a = math.radians(deg)
    return Vector((CX + r * math.cos(a), y, CZ + r * math.sin(a)))

def spot(kind, x, y, z, yaw):
    SPOTS.append((kind, round(x, 3), round(y, 3), round(z, 3), round(yaw % 360.0, 1)))

def block(x, z, r, y0=-99.0, y1=99.0):
    BLOCK.append((x, z, r, y0, y1))

def free(x, z, r, y0=-99.0, y1=99.0):
    for bx, bz, br, b0, b1 in BLOCK:
        if y1 >= b0 and y0 <= b1 and (x - bx) ** 2 + (z - bz) ** 2 <= (r + br) ** 2:
            return False
    return True

def in_room(x, z, m=0.3):
    return EX0 + m <= x <= EX1 - m and EZ0 + m <= z <= EZ1 - m

def sstep(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)

def door_zone(x, z, deep=1.3, half=1.9):
    for (c, d) in DOORS:
        cx_, cz_ = c[0] * 8.0, c[2] * 8.0
        if d[0] != 0:
            if abs(z - cz_) < half and abs(x - (cx_ + d[0] * 3.95)) < deep:
                return True
        elif abs(x - cx_) < half and abs(z - (cz_ + d[2] * 3.95)) < deep:
            return True
    return False

def mm_obj(name, bm, mats):
    # 면마다 material_index를 정해 둔 bmesh (Unity 좌표) → 여러 재질 물체
    to_blender(bm)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me)
    col().objects.link(o)
    for m in mats:
        me.materials.append(mat(m))
    return o

def smooth_all(o, deg=35.0):
    me = o.data
    for p in me.polygons:
        p.use_smooth = True
    try:
        me.set_sharp_from_angle(angle=math.radians(deg))
    except Exception:
        pass
    return o

# ---------------- 꽃잎 (외형 _SpPetal 식 그대로, 외형 단위로 계산 → × 8) ----------------
class Petal:
    def __init__(s, a, r0, L, W, t0, t1, curl, y0, thick, wpow=0.75, taper=0.55, curl_tip=0.0, curl_root=None):
        s.a = a
        s.d = Vector((math.cos(a), 0.0, math.sin(a))); s.side = Vector((-math.sin(a), 0.0, math.cos(a)))
        s.r0, s.L, s.W, s.t0, s.t1, s.curl, s.y0, s.thick, s.wpow, s.taper = r0, L, W, math.radians(t0), math.radians(t1), curl, y0, thick, wpow, taper
        s.curl_tip = curl_tip                        # 끝으로 갈수록 말림을 줄임 (빛 꽃잎 끝이 칸 천장 19.95를 넘었음 — 내부만)
        s.curl_root = curl_root                      # (u0, u1) — 밑동 쪽 말림을 0에서 키움 (정원 꽃잎: 홀 안에서 가장자리가 0.8 m 말려 올라가 홀 → 정원 들머리를 V자로 막았음)
        s.flats = []                                # (가운데 x, z, 안 반지름, 바깥 반지름, 목표 높이, "down" | "level") — 끝 마루 자리 접시 (낮추기만) · 동물 빈터 (수평으로 고름)
    def dy(s, p):
        out = 0.0
        for (x, z, r_in, r_out, yt, mode) in s.flats:
            d = math.hypot(p.x - x, p.z - z)
            if d >= r_out:
                continue
            f = 1.0 if d <= r_in else 1.0 - sstep(r_in, r_out, d)
            out += -f * max(0.0, p.y - yt) if mode == "down" else f * (yt - p.y)
        return out
    def width(s, u):
        return max(0.003, s.W * (max(0.0, math.sin(math.pi * min(u * 1.05, 1.0))) ** s.wpow) * (1 - 0.15 * u))
    def P(s, u, v):
        w = s.width(u); t = s.t0 + (s.t1 - s.t0) * u; L = s.L * u
        cu = s.curl * (1.0 - s.curl_tip * u * u) * (sstep(s.curl_root[0], s.curl_root[1], u) if s.curl_root else 1.0)
        e = s.d * (s.r0 + L * math.cos(t)) + UP * (s.y0 + L * math.sin(t)) + s.side * (v * w) + UP * (cu * v * v) - s.d * (cu * 0.6 * v * v)
        p = Vector((CX + e.x * S, e.y * S + LIFT, CZ + e.z * S))
        if s.flats:
            p.y += s.dy(p)
        return p
    def N(s, u, v):
        e = 1e-3
        du = s.P(min(u + e, 1.0), v) - s.P(max(u - e, 0.0), v); dv = s.P(u, min(v + e, 1.0)) - s.P(u, max(v - e, -1.0))
        n = dv.cross(du)
        return n.normalized() if n.length > 1e-12 else UP.copy()
    def th(s, u, v):
        return s.thick * S * math.sqrt(max(0.0, 1 - v * v)) * min(1.0, s.width(u) / 0.08) * (1 - s.taper * u)
    def top(s, u, v, lift=0.0):
        n = s.N(u, v)
        return s.P(u, v) + n * (s.th(u, v) / 2 + lift), n
    def half_w(s, u):
        return s.width(u) * S

def petal_solid(name, pt, top_m, bot_m, NU=30, NV=16, u0=0.0):
    # 닫힌 꽃잎 덩어리 (윗면 top_m · 아랫면 · 끝면 bot_m, 양옆 가장자리에서 위 · 아래가 만남)
    bm = bmesh.new(); T, B = {}, {}
    for i in range(NU + 1):
        u = u0 + (1 - u0) * i / NU
        for j in range(NV + 1):
            v = -1 + 2 * j / NV; p = pt.P(u, v)
            if j in (0, NV):
                T[i, j] = B[i, j] = bm.verts.new(tuple(p))
            else:
                n = pt.N(u, v); h = max(0.004, pt.th(u, v) / 2)
                T[i, j] = bm.verts.new(tuple(p + n * h)); B[i, j] = bm.verts.new(tuple(p - n * h))
    for i in range(NU):
        for j in range(NV):
            f = bm.faces.new((T[i, j], T[i + 1, j], T[i + 1, j + 1], T[i, j + 1])); f.material_index = 0
            f = bm.faces.new((B[i, j + 1], B[i + 1, j + 1], B[i + 1, j], B[i, j])); f.material_index = 1
    for i in (0, NU):
        loop = [T[i, j] for j in range(NV + 1)] + [B[i, j] for j in range(NV - 1, 0, -1)]
        f = bm.faces.new(loop if i == NU else list(reversed(loop))); f.material_index = 1
    o = mm_obj(name, bm, [top_m, bot_m])
    return smooth_all(o, 50.0)

def petal_rims(B, pt, m, r, NU=40, u0=0.0, u1=1.0, mid=False):
    # 양옆 은빛 테 (+ 가운데 잎맥 하나) — 관은 테 위 점을 그대로 지남 (빛 꽃잎은 밑동 쪽을 비워 씨방 둘레가 창살처럼 모이지 않게)
    for v in ((-1.0, 1.0) + ((0.0,) if mid else ())):
        pts = [pt.P(u0 + (u1 - u0) * i / NU, v) for i in range(NU + 1)]
        if v == 0.0:
            pts = pts[:int(NU * 0.96) + 1]
        B.tube(m, [tuple(p) for p in pts], r, segs=5)

def membrane(B, pt, m, NU=28, NV=12, u0=0.0):
    # 빛 꽃잎 막 = 한 장 (양면 재질 — Unity 성운 막 Evo4Petal)
    bm = B.bm(m)
    rows = [[bm.verts.new(tuple(pt.P(u0 + (1 - u0) * i / NU, -1 + 2 * j / NV))) for j in range(NV + 1)] for i in range(NU + 1)]
    for a_, b_ in zip(rows, rows[1:]):
        for j in range(NV):
            bm.faces.new((a_[j], a_[j + 1], b_[j + 1], b_[j]))

def pod_r(y):
    # 씨방 바깥 반지름 (높이 y)
    if y < POD[0][1] or y > POD[-1][1]:
        return 0.0
    for (r0, y0), (r1, y1) in zip(POD, POD[1:]):
        if y0 <= y <= y1:
            return r0 + (r1 - r0) * (y - y0) / (y1 - y0)
    return 0.0

def u_exit(pt, m=-0.08):
    # 씨방 밖으로 나오는 u (그 안쪽 밑동은 씨방 속이라 만들지 않음)
    for i in range(400):
        u = i / 400
        p = pt.P(u, 0.0)
        if math.hypot(p.x - CX, p.z - CZ) > pod_r(p.y) + m:
            return u
    return 0.0

# 정원 꽃잎 넷 (오른쪽 미로 · 뒤 숲 · 왼쪽 궤도 도시 · 앞 별꽃 밭) — 외형 (0.55, 1.86, 0.98, 2, 22, 0.1, 0.12, 0.06)에서 기울기 22 → 12°
GARDEN = {}
for _nm, _a in (("right", 0.0), ("back", math.pi / 2), ("left", math.pi), ("front", -math.pi / 2)):
    GARDEN[_nm] = Petal(_a, 0.55, 1.86, 0.98, 2, 12, 0.1, 0.12, 0.06, curl_root=(0.2, 0.42))
TERRACE_U = 0.8                                    # 빛 장치 마루 (꽃잎 끝 가까이)
DIAG = [Petal(math.radians(45 + 90 * q), 0.38, 2.3, 0.9, 20, 55, 0.22, 0.34, 0.05, curl_tip=0.5) for q in range(4)]
MID = [Petal(math.radians(22.5 + 45 * q), 0.36, 2.05, 0.55, 38, 70, 0.12, 0.43, 0.04, curl_tip=0.5) for q in range(8)]
INNER = [Petal(math.radians(15 + 60 * q), 0.22, 1.85, 0.42, 55, 80, 0.07, 0.25, 0.035, curl_tip=0.5) for q in range(6)]

# ---------------- 땅 · 연못 · 물가 테 ----------------
def ground(ps, low, water):
    # 잔디 = 방 네모 − 연못 원 (밑 = 하늘 밑면 위), 물가 = 잔디 옆면 (짙은 받침) + 낮은 은빛 테
    n = 160
    bm = bmesh.new()
    def sq(a):
        c, s_ = math.cos(a), math.sin(a)
        t = min(19.95 / max(abs(c), 1e-9), 19.95 / max(abs(s_), 1e-9))
        return (CX + c * t, CZ + s_ * t)
    out_ = [sq(2 * math.pi * k / n) for k in range(n)]
    for (cx_, cz_) in ((EX0, EZ0), (EX1, EZ0), (EX1, EZ1), (EX0, EZ1)):   # 모서리 점이 빠지지 않게 가장 가까운 각에 붙임
        a = math.atan2(cz_ - CZ, cx_ - CX) % (2 * math.pi)
        k = int(round(a / (2 * math.pi) * n)) % n
        out_[k] = (cx_, cz_)
    inn = [(CX + RIM_R0 * math.cos(2 * math.pi * k / n), CZ + RIM_R0 * math.sin(2 * math.pi * k / n)) for k in range(n)]
    y0, y1 = F - 0.56, F
    ot = [bm.verts.new((x, y1, z)) for x, z in out_]; ob = [bm.verts.new((x, y0, z)) for x, z in out_]
    it = [bm.verts.new((x, y1, z)) for x, z in inn]; ib = [bm.verts.new((x, y0, z)) for x, z in inn]
    mi = {}
    for k in range(n):
        j = (k + 1) % n
        f = bm.faces.new((ot[j], ot[k], it[k], it[j])); f.material_index = 0
        f = bm.faces.new((ob[k], ob[j], ib[j], ib[k])); f.material_index = 1
        f = bm.faces.new((ob[j], ob[k], ot[k], ot[j])); f.material_index = 1
        f = bm.faces.new((it[k], ib[k], ib[j], it[j])); f.material_index = 1
    o = mm_obj("SP_Ground", bm, ["Evo4Lawn", "Evo4Low"])
    ps.append(o)
    # 물가 테 (잔디 안쪽 가장자리를 덮는 낮은 은빛 턱) · 연못 바닥 (짙은 받침)
    ps.append(lathe_loop("SP_Rim", CX, CZ, [(RIM_R0 - 0.06, WATER - 0.25), (RIM_R1, WATER - 0.25), (RIM_R1, F - 0.004), (RIM_R1 - 0.05, RIM_Y), (RIM_R0 - 0.06, RIM_Y)], "Evo4Trim", segs=192))
    ps.append(lathe_loop("SP_PondBed", CX, CZ, [(DRUM_R - 0.05, F - 0.56), (RIM_R0 - 0.02, F - 0.56), (RIM_R0 - 0.02, WATER - 0.3), (DRUM_R - 0.05, WATER - 0.3)], "Evo4Low", segs=160))
    # 은하수 연못 물 (UV 강: u = 둘레 m · v = 가운데 반지름에서 가로 m — Unity MilkyRiver _UseUV, 체크리스트 233)
    bm = bmesh.new(); NA, NR = 192, 6
    r_in, r_out = DRUM_R - 0.03, POND_R + 0.02
    rm = (r_in + r_out) / 2
    rows = []
    for i in range(NR + 1):
        r = r_in + (r_out - r_in) * i / NR
        rows.append([bm.verts.new((CX + r * math.cos(2 * math.pi * k / NA), WATER, CZ + r * math.sin(2 * math.pi * k / NA))) for k in range(NA)])
    uvl = bm.loops.layers.uv.new("UVMap")
    for i in range(NR):
        for k in range(NA):
            j = (k + 1) % NA
            f = bm.faces.new((rows[i][j], rows[i][k], rows[i + 1][k], rows[i + 1][j]))
            for l in f.loops:
                v_ = l.vert.co
                ang = math.atan2(v_.z - CZ, v_.x - CX) % (2 * math.pi)
                if k == NA - 1 and ang < 1.0:
                    ang += 2 * math.pi
                l[uvl].uv = (ang * rm, math.hypot(v_.x - CX, v_.z - CZ) - rm)
    to_blender(bm)
    o = new_obj("SP_Water", bm, "Evo4Galaxy")
    water.append(o)

def lake_hit(hits):
    # 물 막이 (보이지 않는 벽 — 연못에 빠지면 못 나옴, 둑 0.47 m): 물가 테 안쪽 고리 + 북 둘레는 홀 난간이 막음
    gap = math.degrees(1.05 / RIM_R0)                                   # 선착장 입구 (반폭 0.95 + 여유) — 선착장은 양옆 · 끝 난간이 막음
    hits.append(sector("SP_LakeHit", CX, CZ, RIM_R0 - 0.2, RIM_R0 - 0.08, DOCK_A + gap, DOCK_A - gap + 360.0, WATER - 0.4, WATER + 1.2, "Evo2Sky", steps=96))

# ---------------- 북 · 홀 · 씨방 ----------------
def arch_pts(w, h, n=12):
    # 아치 창 · 문 윤곽 (가로 w · 높이 h, 밑 가운데 원점 — (가로, 높이))
    r = w / 2
    pts = [(-r, 0.0)]
    for i in range(n + 1):
        a = math.pi * (1 - i / n)
        pts.append((r * math.cos(a), h - r + r * math.sin(a)))
    pts.append((r, 0.0))
    return pts

def place_poly(name, pts2, org, right, n, d0, d1, m):
    # 평면 다각형 (가로 right · 위 UP)을 법선 n 방향 d0 ~ d1로 민 덩어리
    bm = bmesh.new()
    lo = [bm.verts.new(tuple(org + right * x + UP * y + n * d0)) for x, y in pts2]
    hi = [bm.verts.new(tuple(org + right * x + UP * y + n * d1)) for x, y in pts2]
    bm.faces.new(lo[::-1]); bm.faces.new(hi)
    for i in range(len(pts2)):
        j = (i + 1) % len(pts2)
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    to_blender(bm)
    return new_obj(name, bm, m)

def drum_hall(ps, fx):
    # 북 (연못 위로 솟은 홀 받침, 외형 북 1.05 · 덮개 1.0 · 테 0.98 ~ 1.072) + 연못 쪽 아치 창 여덟 (금빛 빛 — 외형 FX_FluorGold) + 물띠
    ps.append(lathe("SP_Drum", CX, CZ, [(0.0, WATER - 0.3), (DRUM_R, WATER - 0.3), (DRUM_R, HALL_Y - 0.36), (0.0, HALL_Y - 0.36)], "Evo4Wall", segs=128, smooth=False))
    ps.append(lathe("SP_HallFloor", CX, CZ, [(0.0, HALL_Y - 0.4), (HALL_R, HALL_Y - 0.4), (HALL_R, HALL_Y), (0.0, HALL_Y)], "Evo4Deck", segs=128, smooth=False))
    ps.append(lathe_loop("SP_HallRim", CX, CZ, [(HALL_R - 0.12, HALL_Y - 0.34), (DRUM_R + 0.18, HALL_Y - 0.34), (DRUM_R + 0.18, HALL_Y + 0.05), (HALL_R - 0.12, HALL_Y + 0.05)], "Evo4Trim", segs=128))
    ps.append(lathe_loop("SP_Waterline", CX, CZ, [(DRUM_R - 0.02, WATER + 0.06), (DRUM_R + 0.09, WATER + 0.06), (DRUM_R + 0.09, WATER + 0.3), (DRUM_R - 0.02, WATER + 0.3)], "Evo4Cyan", segs=128))
    for q in range(8):
        a = math.radians(22.5 + 45 * q); o = Vector((math.cos(a), 0, math.sin(a))); r_ = Vector((o.z, 0, -o.x))
        org = Vector((CX, 0, CZ)) + o * DRUM_R + UP * (WATER + 0.62)
        ps.append(place_poly("SP_DrumWinRecess", arch_pts(1.04, 1.72), org, r_, o, -0.05, 0.035, "Evo4Low"))
        fx.append(place_poly("SP_DrumWin", arch_pts(0.74, 1.44), org + UP * 0.13, r_, o, 0.035, 0.06, "Light"))
        fr = [org + r_ * (0.52 * math.cos(math.pi * (1 - i / 14))) + UP * (1.2 + 0.52 * math.sin(math.pi * (1 - i / 14))) + o * 0.05 for i in range(15)]
        fr = [org + r_ * -0.52 + o * 0.05] + fr + [org + r_ * 0.52 + o * 0.05]
        ps.append(tube("SP_DrumWinFrame", [tuple(p) for p in fr], 0.045, "Evo4Trim", segs=8))

def pod(ps, fx):
    # 씨방 (속 = 둥근 방 — 빛길 퍼즐 · 승강기 아래 정류장): 바깥 단면 그대로 · 두께 0.22 껍질, 꼭대기 구멍 = 수정 관
    out_ = [(3.82, HALL_Y - 0.03), (3.84, 2.38), (3.44, 3.66), (2.72, 4.78), (1.86, 5.42), (TUBE_R + 0.12, 5.62)]
    inn = [(TUBE_R + 0.06, 5.42), (1.7, 5.24), (2.52, 4.62), (3.22, 3.6), (3.6, 2.4), (3.6, HALL_Y - 0.03)]
    o = smooth_all(lathe_loop("SP_Pod", CX, CZ, out_ + inn, "Evo4Deck", segs=64), 40.0)
    # 앞 (−z) 문간: 아치 (폭 1.2 · 높이 2.3) 기둥을 바깥으로 민 자르개
    cutter = place_poly("SP_PodDoorCut", arch_pts(1.2, 2.3), Vector((CX, HALL_Y - 0.08, CZ)), Vector((1, 0, 0)), Vector((0, 0, -1)), 2.6, 4.5, "Evo4Deck")
    cut(o, cutter)
    clean(o)
    smooth_all(o, 40.0)
    ps.append(o)
    # 문간 테 (바깥 면을 따라 휜 은빛 아치)
    pts = []
    for (x, y) in arch_pts(1.32, 2.36, 16):
        yy = HALL_Y - 0.08 + y
        r = max(pod_r(min(max(yy, POD[0][1]), 5.5)), 1.0)
        z = CZ - math.sqrt(max(0.0, (r + 0.03) ** 2 - x * x))
        pts.append((CX + x, yy, z))
    ps.append(tube("SP_PodDoorFrame", pts, 0.06, "Evo4Trim", segs=8))
    # 금빛 씨앗 등불 (씨방 윗면 고리 셋 — 외형 FX_FluorGold) + 고리
    seeds = []
    for (n_, r_, s_) in ((7, 0.8, 0.17), (13, 1.64, 0.18), (19, 2.4, 0.17)):
        for q in range(n_):
            a = 2 * math.pi * (q + 0.5 * (n_ % 2)) / n_
            if r_ < TUBE_R + 0.35:
                continue
            y = None
            for k in range(200):
                yy = POD[-1][1] - k * 0.02
                if pod_r(yy) >= r_:
                    y = yy; break
            if y is None:
                continue
            fx.append(sphere("SP_Seed", (CX + r_ * math.cos(a), y + 0.02, CZ + r_ * math.sin(a)), s_, "Light", segs=10, rings=5, sy=0.7))
    fx.append(torus_u("SP_SeedRing", (CX, H(0.455) + 0.42, CZ), (0, 1, 0), 2.98, 0.09, "Light", segs=96, tube_segs=6))

# ---------------- 다리 넷 (잔디 → 홀, 배 길 위) ----------------
def br_y(r):
    # 다리 윗면 높이 (반지름 r) — 점들을 매끈하게
    pts = [Vector((rr, yy, 0.0)) for rr, yy in BR_PROF]
    cv = cr_curve(pts, 0.05)
    best = min(cv, key=lambda q: abs(q.x - r))
    return best.y

BR_CURVE = cr_curve([Vector((rr, yy, 0.0)) for rr, yy in BR_PROF], 0.05)

def bridge(ps, rails, deg):
    a = math.radians(deg); d = Vector((math.cos(a), 0, math.sin(a))); sd = Vector((-d.z, 0, d.x))
    c0 = Vector((CX, 0, CZ))
    cv = cr_curve([Vector((rr, yy, 0.0)) for rr, yy in BR_PROF], 0.25)
    bm = bmesh.new(); rows = []
    TH = 0.3
    for q in cv:
        base = c0 + d * q.x
        yb = F - 0.1 if q.x >= RIM_R0 - 0.25 else q.y - TH
        rows.append([bm.verts.new(tuple(base + sd * s * BR_HW + UP * (yy_))) for (s, yy_) in ((-1, yb), (1, yb), (1, q.y), (-1, q.y))])
    mats_ = []
    for A, Bq in zip(rows, rows[1:]):
        for j in range(4):
            f = bm.faces.new((A[j], A[(j + 1) % 4], Bq[(j + 1) % 4], Bq[j]))
            f.material_index = 0 if j == 2 else 1
    f = bm.faces.new(list(reversed(rows[0]))); f.material_index = 1
    f = bm.faces.new(rows[-1]); f.material_index = 1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ps.append(mm_obj("SP_Bridge", bm, ["Evo4Deck", "Evo4Wall"]))
    # 다리 옆 은빛 띠 (판 옆면 위쪽)
    for s in (-1, 1):
        pts = [tuple(c0 + d * q.x + sd * s * (BR_HW + 0.015) + UP * (q.y - 0.06)) for q in cv[::2] + ([cv[-1]] if len(cv) % 2 == 0 else [])]
        ps.append(tube("SP_BridgeBand", pts, 0.05, "Evo4Trim", segs=6))
    # 난간 (손잡이 = 판 + 1.05, 매끈한 한 줄 — 홀 쪽 끝은 홀 테 위 기둥, 잔디 쪽 끝 = 첫 기둥)
    for s in (-1, 1):
        line = [c0 + d * q.x + sd * s * (BR_HW - 0.08) + UP * (q.y + RAIL_H) for q in cr_curve([Vector((rr, yy, 0.0)) for rr, yy in BR_PROF], 0.2)]
        rails.append((line, lambda p, _d=d, _c=c0: br_y((p - _c).dot(_d))))
    block_line = [c0 + d * q.x for q in cv]
    for p in block_line[::4]:
        block(p.x, p.z, BR_HW + 0.3, F - 1.0, 4.0)

def railing(B, line, floor_of, spacing=2.0, step=0.4, posts=True):
    # 난간 (손잡이 굵기 0.035 한 줄 · 기둥 — 은빛 Evo4Trim, 손잡이 높이 = 바닥 + 1.05, 체크리스트 92)
    curve = cr_curve([Vector(p) for p in line], step)
    B.tube("Evo4Trim", [tuple(p) for p in curve], 0.035, segs=5)
    if posts:
        for p in arc_samples(curve, spacing):
            y0 = floor_of(p)
            B.cyl("Evo4Trim", (p.x, y0 - 0.03, p.z), (p.x, p.y, p.z), 0.03, 0.026, segs=6)
    return curve

# ---------------- 정원 꽃잎 · 빛 꽃잎 ----------------
def petals(ps, pet, soft):
    for nm, pt in GARDEN.items():
        ps.append(petal_solid("SP_Garden_" + nm, pt, "Evo4Lawn", "Evo4Wall", 48, 18))
    Bp = Batch()
    for pt in GARDEN.values():
        petal_rims(Bp, pt, "Evo4Trim", 0.09, 34)
    pet.extend(Bp.objects("SP_GardenRim"))                              # 충돌 없음 (울타리 = 가장자리 난간) — 홀 안 밑동 테가 들머리를 막았음
    B = Batch()
    for pt in DIAG:
        u0 = u_exit(pt)
        membrane(B, pt, "Evo4Petal", 30, 14, u0)
        petal_rims(B, pt, "Evo4Trim", 0.055, 22, max(u0, 0.28), 1.0, mid=True)
    for pt in MID:
        u0 = u_exit(pt)
        membrane(B, pt, "Evo4Petal", 26, 10, u0)
        petal_rims(B, pt, "Evo4Trim", 0.045, 18, max(u0, 0.3), 1.0)
    for pt in INNER:
        u0 = u_exit(pt)
        membrane(B, pt, "Evo4Petal", 22, 8, u0)
        petal_rims(B, pt, "Evo4Trim", 0.04, 14, max(u0, 0.32), 1.0)
    pet.extend(B.objects("SP_LightPetal"))

def hall_gap_rails(B):
    # 홀 가장자리 이음 난간 (다리 난간 끝 ↔ 정원 가장자리 난간 시작 사이 — 연못으로 떨어지는 틈 0.3 ~ 0.9 m를 막음)
    for deg in BRIDGE_A:
        a = math.radians(deg); d = Vector((math.cos(a), 0, math.sin(a))); sd = Vector((-d.z, 0, d.x))
        for s_ in (-1, 1):
            start = Vector((CX, 0, CZ)) + d * (DRUM_R + 0.2) + sd * s_ * (BR_HW - 0.08)
            start.y = HALL_Y + RAIL_H
            # 그 쪽 정원 = 다리 각 ± 45°
            nm = {0: "right", 90: "back", 180: "left", 270: "front"}[int(round((deg + s_ * 45.0) % 360.0)) % 360]
            pt = GARDEN[nm]
            v = 0.9 if (pt.side.dot(d) > 0) else -0.9
            end, _ = pt.top(0.22, v)
            end = end + UP * RAIL_H
            mid = (start + end) / 2
            mid_r = (Vector((mid.x - CX, 0, mid.z - CZ))).length
            mid = Vector((CX, 0, CZ)) + Vector((mid.x - CX, 0, mid.z - CZ)).normalized() * max(mid_r, DRUM_R + 0.05) + UP * mid.y
            railing(B, [start, mid, end], lambda p_: HALL_Y, 0.9)

def garden_rails(B):
    # 정원 가장자리 난간 (v = ±0.9, 홀 테 밖 u 0.22 ~ 끝, 끝에서 이어짐)
    for nm, pt in GARDEN.items():
        line = []
        for i in range(61):
            u = 0.22 + (0.985 - 0.22) * i / 60
            p, n = pt.top(u, -0.9)
            line.append(p + UP * RAIL_H)
        for i in range(60, -1, -1):
            u = 0.22 + (0.985 - 0.22) * i / 60
            p, n = pt.top(u, 0.9)
            line.append(p + UP * RAIL_H)
        railing(B, line, lambda p_: p_.y - RAIL_H)

# ---------------- 수정 · 수정 관 · 십자 팔 · 은빛 실 · 무지개 고리 · 전망대 · 해 ----------------
def hexring(r, y, rot=math.pi / 6):
    return [(CX + r * math.cos(rot + k * math.pi / 3), y, CZ + r * math.sin(rot + k * math.pi / 3)) for k in range(6)]

def crystal(cry, ps, fx, arms):
    # 큰 프리즘 수정 (외형 _obip r 0.3 · 위 0.82 · 아래 2.15, 2.6) = 승강기 수정 관을 두른 육각 구슬 (반지름이 관보다 커지는 데만)
    yc, R = H(2.6), 0.3 * S
    up_, dn_ = 0.82 * S, 2.15 * S
    rt = TUBE_R + 0.12
    yb = yc - dn_ * (1 - rt / R); yt = yc + up_ * (1 - rt / R)
    bm = bmesh.new()
    rings = [hexring(TUBE_R + 0.02, yb), hexring(rt, yb), hexring(R, yc), hexring(rt, yt), hexring(TUBE_R + 0.02, yt)]
    V = [[bm.verts.new(p) for p in rg] for rg in rings]
    for i in range(len(V)):
        A, Bv = V[i], V[(i + 1) % len(V)]
        for k in range(6):
            bm.faces.new((A[k], A[(k + 1) % 6], Bv[(k + 1) % 6], Bv[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    to_blender(bm)
    cry.append(new_obj("SP_Crystal", bm, "Evo3Prism"))
    # 수정 관 (씨방 꼭대기 → 전망대 위, 육각 — 수정 꼭대기 · 밑 끝이 관으로 이어짐)
    bm = bmesh.new()
    y0_, y1_ = 5.45, DECK_Y + 2.66
    rings = [hexring(TUBE_R, y0_), hexring(TUBE_R + 0.06, y0_), hexring(TUBE_R + 0.06, y1_), hexring(TUBE_R, y1_)]
    V = [[bm.verts.new(p) for p in rg] for rg in rings]
    for i in range(4):
        A, Bv = V[i], V[(i + 1) % 4]
        for k in range(6):
            bm.faces.new((A[k], A[(k + 1) % 6], Bv[(k + 1) % 6], Bv[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    to_blender(bm)
    cry.append(new_obj("SP_CrystalTube", bm, "Evo3Prism"))
    # 금빛 별빛 핵 (외형 수정 속 금빛 덩어리 → 관을 두른 빛 고리) · 허리 은빛 띠
    fx.append(torus_u("SP_Core", (CX, yc - 0.3, CZ), (0, 1, 0), 1.75, 0.22, "Light", segs=48, tube_segs=10))
    ps.append(lathe_loop("SP_CrystalBelt", CX, CZ, [(0.258 * S - 0.12, yc - 0.15), (0.326 * S + 0.02, yc - 0.15), (0.326 * S + 0.02, yc + 0.15), (0.258 * S - 0.12, yc + 0.15)], "Evo4Trim", segs=6))
    # 십자 수정 팔 넷 (외형: 가운데 0.66 · 높이 2.95 · 4° 위, r 0.14 · 바깥 0.72 · 안 0.54 → 안 끝을 관 밖에서 멈춤)
    for q in range(4):
        dq = Vector((math.cos(math.pi / 2 * q), 0.0, math.sin(math.pi / 2 * q)))
        f = (dq * math.cos(math.radians(4)) + UP * math.sin(math.radians(4))).normalized()
        Wc = Vector((CX, H(2.95), CZ)) + dq * 0.66 * S
        a_ = f.cross(UP).normalized(); b_ = f.cross(a_)
        bm = bmesh.new()
        tip_o = bm.verts.new(tuple(Wc + f * 0.72 * S)); tip_i = bm.verts.new(tuple(Wc - f * 4.15))   # 안 끝 = 수정 구슬 속 · 관 밖 (r 1.12)
        rg = [bm.verts.new(tuple(Wc + (a_ * math.cos(k * math.pi / 3) + b_ * math.sin(k * math.pi / 3)) * 0.14 * S)) for k in range(6)]
        for k in range(6):
            kk = (k + 1) % 6
            bm.faces.new((tip_o, rg[k], rg[kk])); bm.faces.new((tip_i, rg[kk], rg[k]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        to_blender(bm)
        arms.append(new_obj("SP_Arm%d" % q, bm, "Evo3Prism"))
        ring_ = revolve_ring_axis(Wc, f, 0.128 * S, 0.166 * S + 0.02, 0.18)
        ps.append(ring_)
    # 은빛 실 넷 (수정 허리 → 전망대 밑, 위에서 0.9바퀴 꼬임 — 관 밖 반지름 1.6 아래로는 안 감)
    Y0, Y1, Y2, Y3 = 2.6, 3.16, 4.95, 5.25
    def fil_r(y):
        if y < Y1: r = 0.292 + 0.02 * (y - Y0) / (Y1 - Y0)
        elif y < 3.8:
            t = (y - Y1) / (3.8 - Y1); r = 0.312 - 0.112 * (t * t * (3 - 2 * t))
        elif y < Y2: r = 0.2
        else:
            t = (y - Y2) / (Y3 - Y2); r = 0.2 - 0.08 * t
        return max(r * S, TUBE_R + 0.3)
    TW = 2 * math.pi * 0.9
    def fil_a(q, y):
        return math.pi / 4 + math.pi / 2 * q + (0.0 if y < Y1 else TW * (y - Y1) / (Y3 - Y1))
    B = Batch()
    for q in range(4):
        pts = []; y = Y0
        while y < Y3 + 1e-6:
            a = fil_a(q, y); r = fil_r(y); pts.append((CX + r * math.cos(a), H(y), CZ + r * math.sin(a))); y += 0.03
        pts[-1] = (pts[-1][0], DECK_Y - 0.2, pts[-1][2])
        B.tube("Evo4Trim", pts, 0.0115 * S, segs=6)
    # 무지개 고리 둘 (외형 4.25 · 4.9, 은빛 고리 + 무지개 띠 일곱 + 바큇살 넷 — 바큇살은 관에서)
    for (yr_, R_) in ((4.25, 0.345), (4.9, 0.339)):
        yr = H(yr_); RR = R_ * S
        ps.append(torus_u("SP_HaloRing", (CX, yr, CZ), (0, 1, 0), RR, 0.0165 * S, "Evo4Trim", segs=64, tube_segs=8))
        for i in range(7):
            ro = RR - 0.021 * S - 0.0135 * S * i; yy = yr + 0.006 * (i % 2)
            fx.append(lathe_loop("SP_Rainbow%d" % i, CX, CZ, [(ro - 0.09, yy - 0.02), (ro, yy - 0.02), (ro, yy + 0.02), (ro - 0.09, yy + 0.02)], "Evo3Rainbow%d" % i, segs=64))
        for q in range(4):
            a = fil_a(q, yr_) + math.pi / 4; o = Vector((math.cos(a), 0, math.sin(a)))
            B.tube("Evo4Trim", [tuple(Vector((CX, yr, CZ)) + o * (TUBE_R * 0.87 - 0.02)), tuple(Vector((CX, yr, CZ)) + o * (RR + 0.03))], 0.044, segs=6)
    ps.extend(B.objects("SP_Filament"))

def revolve_ring_axis(c, ax, r0, r1, hw):
    # 축 ax 둘레 납작한 고리 (단면 직사각형)
    ax = Vector(ax).normalized()
    u = ax.cross(UP if abs(ax.y) < 0.9 else Vector((1, 0, 0))).normalized(); v = ax.cross(u)
    bm = bmesh.new(); n = 36
    prof = [(r0, -hw), (r1, -hw), (r1, hw), (r0, hw)]
    rows = [[bm.verts.new(tuple(Vector(c) + (u * math.cos(2 * math.pi * k / n) + v * math.sin(2 * math.pi * k / n)) * r_ + ax * h_)) for k in range(n)] for (r_, h_) in prof]
    for i in range(4):
        A, Bv = rows[i], rows[(i + 1) % 4]
        for k in range(n):
            bm.faces.new((A[k], A[(k + 1) % n], Bv[(k + 1) % n], Bv[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    to_blender(bm)
    return new_obj("SP_ArmCollar", bm, "Evo4Trim")

def deck(ps, glass, fx, sun):
    # 해 전망대 (꽃받침 = 유리 꽃잎 바닥): 관 둘레 단단한 고리 (r 1.6 ~ 2.1) + 꽃잎 꼴 유리 판 여섯 (은빛 테 · 잎맥) + 유리 난간, 밑 = 외형 꽃받침 목 (은빛 깃)
    ps.append(lathe_loop("SP_DeckRing", CX, CZ, [(TUBE_R + 0.08, DECK_Y - 0.42), (2.15, DECK_Y - 0.42), (2.15, DECK_Y), (TUBE_R + 0.08, DECK_Y)], "Evo4Deck", segs=48))
    ps.append(lathe_loop("SP_DeckNeck", CX, CZ, [(TUBE_R + 0.1, H(5.15)), (0.152 * S, H(5.22)), (2.18, DECK_Y - 0.44), (TUBE_R + 0.1, DECK_Y - 0.44)], "Evo4Trim", segs=48))
    R0, R1 = 2.1, 3.55
    B = Batch(); G = Batch()
    for q in range(6):
        a0 = math.radians(60 * q + 2); a1 = math.radians(60 * (q + 1) - 2)
        am = (a0 + a1) / 2
        # 꽃잎 꼴 판: 안 r R0 (부채꼴) → 바깥 끝은 둥근 꽃잎 끝 (r R1 + 0.25 가운데)
        outline = []
        for i in range(13):
            a = a0 + (a1 - a0) * i / 12
            t = (a - am) / ((a1 - a0) / 2)
            rr = R1 + 0.28 * max(0.0, math.cos(t * math.pi / 2)) ** 1.5
            outline.append((CX + rr * math.cos(a), CZ + rr * math.sin(a)))
        for i in range(12, -1, -1):
            a = a0 + (a1 - a0) * i / 12
            outline.append((CX + R0 * math.cos(a), CZ + R0 * math.sin(a)))
        G.prism("Evo2ClearGlass", outline, DECK_Y - 0.06, DECK_Y - 0.004)
        # 테 (바깥 꽃잎 끝 + 양옆) · 가운데 잎맥
        rim = [(x, DECK_Y - 0.03, z) for (x, z) in outline[:13]]
        B.tube("Evo4Trim", rim, 0.045, segs=6)
        for a in (a0, a1):
            B.tube("Evo4Trim", [(CX + 2.05 * math.cos(a), DECK_Y - 0.03, CZ + 2.05 * math.sin(a)), (CX + (R1 + 0.02) * math.cos(a), DECK_Y - 0.03, CZ + (R1 + 0.02) * math.sin(a))], 0.045, segs=6)
        B.tube("Evo4Trim", [(CX + 2.05 * math.cos(am), DECK_Y - 0.065, CZ + 2.05 * math.sin(am)), (CX + (R1 + 0.2) * math.cos(am), DECK_Y - 0.065, CZ + (R1 + 0.2) * math.sin(am))], 0.03, segs=6)
    # 난간 (r 3.45 — 유리 판 + 은빛 손잡이 · 기둥 열둘, 승강기 앞 (−z) 트임 없음: 승강기 문은 관 쪽)
    line = [(CX + 3.42 * math.cos(2 * math.pi * k / 96), DECK_Y + RAIL_H, CZ + 3.42 * math.sin(2 * math.pi * k / 96)) for k in range(97)]
    B.tube("Evo4Trim", line, 0.04, segs=8)
    for k in range(12):
        a = 2 * math.pi * (k + 0.5) / 12
        B.cyl("Evo4Trim", (CX + 3.42 * math.cos(a), DECK_Y - 0.04, CZ + 3.42 * math.sin(a)), (CX + 3.42 * math.cos(a), DECK_Y + RAIL_H, CZ + 3.42 * math.sin(a)), 0.035, 0.035, segs=8)
    glass.append(lathe_loop("SP_DeckRailGlass", CX, CZ, [(3.40, DECK_Y + 0.1), (3.425, DECK_Y + 0.1), (3.425, DECK_Y + RAIL_H - 0.06), (3.40, DECK_Y + RAIL_H - 0.06)], "Evo2ClearGlass", segs=96))
    ps.extend(B.objects("SP_DeckTrim"))
    glass.extend(G.objects("SP_DeckGlass"))
    # 관 꼭대기 은빛 왕관 + 해를 받치는 목
    ps.append(lathe("SP_TubeCrown", CX, CZ, [(0.0, DECK_Y + 2.62), (TUBE_R + 0.22, DECK_Y + 2.62), (TUBE_R + 0.22, DECK_Y + 2.74), (0.0, DECK_Y + 2.74)], "Evo4Trim", segs=48, smooth=False))
    ps.append(lathe("SP_SunStem", CX, CZ, [(0.0, DECK_Y + 2.72), (0.55, DECK_Y + 2.72), (0.42, SUN_C.y - SUN_R + 0.2), (0.0, SUN_C.y - SUN_R + 0.25)], "Evo4Trim", segs=24, smooth=False))
    sun.append(sphere("SP_Sun", tuple(SUN_C), SUN_R, "Evo4Sun", segs=48, rings=24))

# ---------------- 하늘 (계단꼴 — 바닥 5 × 5 · 4층 십자 · 기둥, 문 자리 구멍) ----------------
def sky():
    s = box("SP_SkyA", EX0, EX1, F - 0.58, TOP0, EZ0, EZ1, "Evo2Sky")
    union(s, box("SP_SkyB", 4.05, 27.95, TOP0 - 0.05, 27.95, 12.05, 19.95, "Evo2Sky"))
    union(s, box("SP_SkyC", 12.05, 19.95, TOP0 - 0.05, 27.95, 4.05, 27.95, "Evo2Sky"))
    union(s, box("SP_SkyD", 12.05, 19.95, 27.9, 51.95, 12.05, 19.95, "Evo2Sky"))
    for (c, d) in DOORS:
        cx_, cz_ = c[0] * 8.0, c[2] * 8.0
        if d[0] != 0:
            wx = cx_ + d[0] * 3.95
            a0, a1 = sorted((wx - d[0] * 0.07, wx + d[0] * 0.3))
            cut(s, box("SP_SkyHole", a0, a1, F - 0.2, F + 2.5, cz_ - 0.8, cz_ + 0.8, "Evo2Sky"))
        else:
            wz = cz_ + d[2] * 3.95
            a0, a1 = sorted((wz - d[2] * 0.07, wz + d[2] * 0.3))
            cut(s, box("SP_SkyHole", cx_ - 0.8, cx_ + 0.8, F - 0.2, F + 2.5, a0, a1, "Evo2Sky"))
    bm = bmesh.new(); bm.from_mesh(s.data)
    bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(s.data); bm.free()
    s.name = "INT_%s_Sky" % NAME
    return s

# ================= 2부: 길 · 정원 · 빛 장치 · 연못 · 선착장 · 배 · 등불 · 승강기 =================
def stone_slab(B, m, quad_top, quad_bot, inset=0.015, drop=0.012):
    # 판석 하나 (윗면 네 점 · 밑면 네 점, 윗모서리 다듬음 = 윗면을 안으로 inset · 밑으로 drop 비스듬히)
    bm = B.bm(m)
    c = sum(quad_top, Vector()) / 4
    t_in = [c + (p - c) * max(0.0, 1 - inset / max(0.05, (p - c).length)) for p in quad_top]
    up_n = (quad_top[1] - quad_top[0]).cross(quad_top[3] - quad_top[0]).normalized()
    if up_n.y < 0:
        up_n = -up_n
    t_mid = [p - up_n * drop for p in quad_top]
    a = [bm.verts.new(tuple(p)) for p in quad_bot]
    b = [bm.verts.new(tuple(p)) for p in t_mid]
    t = [bm.verts.new(tuple(p)) for p in t_in]
    bm.faces.new(a)
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((a[i], a[j], b[j], b[i]))
        bm.faces.new((b[i], b[j], t[j], t[i]))
    bm.faces.new(t)

def flag_band(B, m, center_fn, total, hw, row=0.48, joint=0.03, seed=0, th=0.03):
    # 맞물린 판석 길 (center_fn(s) → (가운데 점, 옆 방향, 위 방향), s = 0 ~ total m): 0.48 m마다 가로 이음 · 가운데 이음 흔들림 · 좌우 엇갈림
    rr = random.Random(seed)
    n = max(1, int(total / row))
    cuts = [total * i / n for i in range(n + 1)]
    for i in range(n):
        s0, s1 = cuts[i] + joint / 2, cuts[i + 1] - joint / 2
        mid = rr.uniform(-0.18, 0.18) * hw
        for (w0, w1) in ((-hw, mid - joint / 2), (mid + joint / 2, hw)):
            q = []
            for (s_, w_) in ((s0, w0), (s1, w0), (s1, w1), (s0, w1)):
                c, sd_, up_ = center_fn(s_)
                q.append((c + sd_ * w_, up_))
            top = [c + u_ * th for (c, u_) in q]
            bot = [c - u_ * 0.025 for (c, u_) in q]
            stone_slab(B, m, top, bot)

def ring_path_r(th_deg):
    d_ = (th_deg - 45.0) % 90.0
    d_ = min(d_, 90.0 - d_)
    return 18.95 + 5.0 * max(0.0, math.cos(math.radians(2 * d_))) ** 4

def ring_path(low):
    # 잔디 고리 판석 길 (연못 둘레 r 18.95, 다리 발치 (대각)는 r 23.95까지 바깥으로 돌아감) + 문마다 이어지는 짧은 길
    B = Batch()
    N_ = 720
    pts = [P(ring_path_r(360.0 * k / N_), 360.0 * k / N_, F) for k in range(N_ + 1)]
    L = [0.0]
    for a_, b_ in zip(pts, pts[1:]):
        L.append(L[-1] + (b_ - a_).length)
    total = L[-1]
    def cf(s_):
        s_ = s_ % total
        i = max(0, min(N_ - 1, int(np.searchsorted(L, s_)) - 1))
        f = (s_ - L[i]) / max(1e-6, L[i + 1] - L[i])
        c = pts[i].lerp(pts[i + 1], f)
        t = (pts[i + 1] - pts[i]).normalized()
        return c, Vector((-t.z, 0, t.x)), UP.copy()
    flag_band(B, "Evo4Stone", cf, total, 0.65, row=0.7, seed=3, th=0.025)
    for k in range(0, N_, 6):
        p_ = pts[k]; block(p_.x, p_.z, 0.75, F - 0.2, F + 0.3)
    for (c, d) in DOORS:
        x0, z0 = c[0] * 8.0 + d[0] * 3.9, c[2] * 8.0 + d[2] * 3.9
        inward = Vector((-d[0], 0, -d[2]))
        best = None
        for k in range(N_):
            q = pts[k]
            rel = Vector((q.x - x0, 0, q.z - z0))
            if abs(rel.cross(inward).y) < 0.06 and rel.dot(inward) > 0:
                if best is None or rel.length < best:
                    best = rel.length
        if best is None or best < 0.75:
            continue
        ln = best - 0.5
        def cfd(s_, _x=x0, _z=z0, _i=inward):
            return Vector((_x, F, _z)) + _i * s_, Vector((-_i.z, 0, _i.x)), UP.copy()
        flag_band(B, "Evo4Stone", cfd, ln, 0.6, seed=int(x0 * 7 + z0 * 13) % 997, th=0.025)
    low.extend(B.objects("SP_PathStone"))

def garden_center(pt, u, m):
    # 정원 꽃잎 윗면 위 (가운데선에서 옆으로 m 미터) 점 · 법선
    v = max(-0.98, min(0.98, m / max(0.05, pt.half_w(u))))
    return pt.top(u, v)

def petal_path(B, pt, u0, u1, m0=0.0, hw=0.8, seed=0):
    # 정원 꽃잎 위 판석 길 (u 따라, 가운데선에서 m0 옆)
    N_ = 120
    us = [u0 + (u1 - u0) * i / N_ for i in range(N_ + 1)]
    pts = [garden_center(pt, u, m0)[0] for u in us]
    L = [0.0]
    for a_, b_ in zip(pts, pts[1:]):
        L.append(L[-1] + (b_ - a_).length)
    def cf(s_):
        i = max(0, min(N_ - 1, int(np.searchsorted(L, s_)) - 1))
        f = (s_ - L[i]) / max(1e-6, L[i + 1] - L[i])
        u = us[i] + (us[i + 1] - us[i]) * f
        c, n = garden_center(pt, u, m0)
        t = (pts[i + 1] - pts[i]).normalized()
        return c, n.cross(t).normalized(), n
    flag_band(B, "Evo4Stone", cf, L[-1], hw, seed=seed, th=0.045)
    for u in us[::6]:
        c, n = garden_center(pt, u, m0)
        block(c.x, c.z, hw + 0.35, c.y - 0.3, c.y + 2.2)

TERR = {}
def terraces(ps, low, movers_out):
    # 정원 끝 빛 장치 마루 (평평한 판석 원판 r 2.1 — 앞 가장자리 = 꽃잎 윗면 높이, 뒤쪽은 꽃잎을 접시로 낮춤 (run에서 정함)) + 은빛 받침 + 수정 렌즈 (Lens{k} — 체험 ① 빛 모아 해 밝히기)
    for k, nm in enumerate(("front", "right", "back", "left")):
        pt = GARDEN[nm]
        x, z, yt = TERR[nm]
        ps.append(lathe("SP_Terrace", x, z, [(0.0, yt - 1.4), (2.1, yt - 1.4), (2.1, yt), (0.0, yt)], "Evo4Stone", segs=48, smooth=False))
        ps.append(lathe_loop("SP_TerraceEdge", x, z, [(2.06, yt - 0.25), (2.16, yt - 0.25), (2.16, yt + 0.04), (2.06, yt + 0.04)], "Evo4Trim", segs=48))
        dvec = pt.d
        px, pz = x + dvec.x * 0.7, z + dvec.z * 0.7
        ps.append(lathe("SP_Pedestal", px, pz, [(0.0, yt - 0.02), (0.55, yt - 0.02), (0.55, yt + 0.1), (0.32, yt + 0.24), (0.2, yt + 1.02), (0.4, yt + 1.14), (0.4, yt + 1.22), (0.0, yt + 1.24)], "Evo4Trim", segs=24, smooth=True))
        lc = Vector((px, yt + 1.6, pz))
        bm = bmesh.new()
        tip_u = bm.verts.new(tuple(lc + UP * 0.55)); tip_d = bm.verts.new(tuple(lc - UP * 0.38))
        rg = [bm.verts.new((lc.x + 0.33 * math.cos(q * math.pi / 3), lc.y, lc.z + 0.33 * math.sin(q * math.pi / 3))) for q in range(6)]
        for q in range(6):
            qq = (q + 1) % 6
            bm.faces.new((tip_u, rg[q], rg[qq])); bm.faces.new((tip_d, rg[qq], rg[q]))
        to_blender(bm)
        o = new_obj("SP_Lens%d" % k, bm, "Evo3Prism")
        movers_out.append((o, "Lens%d" % k, tuple(lc)))
        stand = Vector((x - dvec.x * 0.9, yt, z - dvec.z * 0.9))
        EXP.append(("Lens%d" % k, round(stand.x, 3), round(yt, 3), round(stand.z, 3), round(math.degrees(math.atan2(dvec.x, dvec.z)) % 360, 1)))
        block(x, z, 2.2, yt - 0.5, yt + 3.0)

def star_flower(L, Fx, base, h, s, rr):
    # 별꽃 (줄기 + 잎 둘 + 빛나는 다섯 모 별 머리)
    top = base + UP * h
    L.tube("Evo4Stem", [tuple(base - UP * 0.04), tuple(base + UP * h * 0.5 + Vector((rr.uniform(-0.03, 0.03), 0, rr.uniform(-0.03, 0.03)))), tuple(top)], 0.014 * s, segs=4)
    for q in range(2):
        L.leaf("Evo4Stem", tuple(base + UP * h * (0.25 + 0.2 * q)), rr.uniform(0, 6.28), 0.5, 0.18 * s, 0.06 * s, 0.6, segs=3)
    yaw = rr.uniform(0, math.pi)
    bm = Fx.bm("Evo4Star")
    c = bm.verts.new(tuple(top + UP * 0.012)); cb = bm.verts.new(tuple(top - UP * 0.012))
    ring_ = []
    for q in range(10):
        a = yaw + q * math.pi / 5; r_ = (0.17 if q % 2 == 0 else 0.07) * s
        ring_.append(bm.verts.new((top.x + r_ * math.cos(a), top.y, top.z + r_ * math.sin(a))))
    for q in range(10):
        qq = (q + 1) % 10
        bm.faces.new((c, ring_[q], ring_[qq])); bm.faces.new((cb, ring_[qq], ring_[q]))

def dish_flower(ps, Fx, L, base, s, aim):
    # 빛 모으는 꽃 = 작은 집광 접시 (깊게 오목한 은빛 포물면을 수정 쪽으로 기울임 + 초점의 금빛 봉오리를 가는 팔 셋이 받침) — 항성 발전망 외형 접시 꽃
    h = 0.95 * s
    top = base + UP * h
    ps.append(tube("SP_DishStem", [tuple(base - UP * 0.04), tuple(base + UP * h * 0.6), tuple(top + UP * 0.03)], 0.024 * s, "Evo4Trim", segs=6))   # 접시 받침 (몸체 — 잎 조각에 두면 접시가 떠 보임)
    n = (aim - top).normalized()
    n = (n + UP * 0.6).normalized()
    a_ = n.cross(UP).normalized(); b_ = n.cross(a_)
    bm = bmesh.new(); NR = 18; R = 0.42 * s; D = 0.17 * s; T = 0.025
    rows = []
    for i in range(6):
        r_ = R * i / 5
        z_ = D * (r_ / R) ** 2
        rows.append([bm.verts.new(tuple(top + n * z_ + (a_ * math.cos(2 * math.pi * k / NR) + b_ * math.sin(2 * math.pi * k / NR)) * r_)) for k in range(NR)] if i else [bm.verts.new(tuple(top))])
    back = [[bm.verts.new(tuple(Vector(v.co) - n * T)) for v in row] for row in rows]
    def strip(A, Bv, flip):
        if len(A) == 1:
            for k in range(NR):
                bm.faces.new((A[0], Bv[k], Bv[(k + 1) % NR]) if flip else (A[0], Bv[(k + 1) % NR], Bv[k]))
        else:
            for k in range(NR):
                q = (A[k], A[(k + 1) % NR], Bv[(k + 1) % NR], Bv[k])
                bm.faces.new(q[::-1] if flip else q)
    for i in range(5):
        strip(rows[i], rows[i + 1], False); strip(back[i], back[i + 1], True)
    for k in range(NR):
        kk = (k + 1) % NR
        bm.faces.new((rows[5][k], back[5][k], back[5][kk], rows[5][kk]))
    to_blender(bm)
    ps.append(new_obj("SP_DishFlower", bm, "Evo4Trim"))
    focus = top + n * (R * R / (4 * D)) * 0.9
    for q in range(3):
        aa = q * 2 * math.pi / 3
        rim = top + n * D + (a_ * math.cos(aa) + b_ * math.sin(aa)) * (R - 0.02)
        L.tube("Evo4Stem", [tuple(rim), tuple(focus)], 0.008, segs=4)
    Fx.ico("Light", tuple(focus), 0.055 * s, sub=1)

def garden_front(ps, low, fxl, leaves):
    # 앞: 항성 발전망 별꽃 밭 — 가운데 판석 길 + 양옆 별꽃 · 빛 접시 꽃
    pt = GARDEN["front"]; rr = random.Random(41)
    Bl = Batch(); Bf = Batch(); Bs = Batch()
    petal_path(Bs, pt, 0.16, TERRACE_U - 2.35 / (pt.L * S), 0.0, 0.75, seed=11)
    aim = Vector((CX, H(2.95), CZ))
    n_star = n_dish = 0
    for _ in range(900):
        if n_star >= 40 and n_dish >= 8:
            break
        u = rr.uniform(0.2, 0.74); half = pt.half_w(u)
        m_ = rr.choice((-1, 1)) * rr.uniform(1.25, max(1.3, half - 1.3))
        c, n = garden_center(pt, u, m_)
        if not free(c.x, c.z, 0.35, c.y, c.y + 1.2):
            continue
        if n_dish < 8 and rr.random() < 0.2:
            if not free(c.x, c.z, 0.75, c.y, c.y + 1.5):
                continue
            dish_flower(ps, Bf, Bl, c, rr.uniform(0.9, 1.1), aim); n_dish += 1; block(c.x, c.z, 0.6, c.y - 0.2, c.y + 1.6)
        elif n_star < 40:
            star_flower(Bl, Bf, c, rr.uniform(0.45, 0.85), rr.uniform(0.9, 1.15), rr); n_star += 1; block(c.x, c.z, 0.3, c.y - 0.2, c.y + 1.2)
    print("FRONT stars", n_star, "dishes", n_dish)
    low.extend(Bs.objects("SP_FrontPath")); leaves.extend(Bl.objects("SP_FrontLeaf")); fxl.extend(Bf.objects("SP_FrontFx"))

def h_window(out, body, prefix, x, y0, z0, ww, wh, glass_m="Evo2Window", frame_m="Evo4Trim", depth=0.05):
    # evo2_wall_window 틀 + 같은 평면 비킴 (틀 안쪽 면 = 창 자리 옆벽이었음 — 구멍을 4 mm 넓혀 틀이 구멍 가장자리를 덮음)
    cut(body, box(prefix + "WinCut", x - ww / 2 - 0.004, x + ww / 2 + 0.004, y0 - 0.004, y0 + wh + 0.004, z0 - depth, z0 + 0.2, "Evo3Pearl"))
    out.append(box(prefix + "WinGlass", x - ww / 2, x + ww / 2, y0, y0 + wh, z0 - depth - 0.01, z0 - depth + 0.006, glass_m))
    out.append(box(prefix + "WinBar", x - 0.016, x + 0.016, y0, y0 + wh, z0 - depth + 0.002, z0 - depth + 0.025, frame_m))
    out.append(box(prefix + "WinBar", x - ww / 2 + 0.002, x + ww / 2 - 0.002, y0 + wh * 0.5 - 0.016, y0 + wh * 0.5 + 0.016, z0 - depth + 0.003, z0 - depth + 0.024, frame_m))
    for (a0_, a1_, b0_, b1_) in ((-ww / 2 - 0.05, ww / 2 + 0.05, wh, wh + 0.05), (-ww / 2 - 0.05, -ww / 2, -0.01, wh + 0.01), (ww / 2, ww / 2 + 0.05, -0.01, wh + 0.01)):
        out.append(box(prefix + "WinFrame", x + a0_, x + a1_, y0 + b0_, y0 + b1_, z0 - 0.01, z0 + 0.015, frame_m))
    out.append(box(prefix + "WinSill", x - ww / 2 - 0.08, x + ww / 2 + 0.08, y0 - 0.05, y0 - 0.001, z0 - 0.012, z0 + 0.07, frame_m))

def h_door(out, body, prefix, x, y0, z0, dw, dh, door_m="Evo3Door", frame_m="Evo4Trim", depth=0.06):
    # evo2_wall_door 틀 + 같은 평면 비킴 (경첩이 문짝 옆면과 같은 면이었음)
    cut(body, box(prefix + "DoorCut", x - dw / 2 - 0.005, x + dw / 2 + 0.005, y0 - 0.05, y0 + dh + 0.005, z0 - depth - 0.01, z0 + 0.2, "Evo3Pearl"))
    zf = z0 - depth + 0.045
    out.append(box(prefix + "DoorLeaf", x - dw / 2 + 0.004, x + dw / 2 - 0.004, y0 + 0.003, y0 + dh - 0.004, z0 - depth - 0.005, zf, door_m))
    gw, gh, gy = dw * 0.46, min(0.3, dh * 0.2), y0 + dh - 0.3
    out.append(box(prefix + "DoorGlass", x - gw / 2, x + gw / 2, gy - gh / 2, gy + gh / 2, zf - 0.01, zf + 0.004, "Evo2Window"))
    for (a0_, a1_, b0_, b1_) in ((-gw / 2 - 0.03, gw / 2 + 0.03, gh / 2, gh / 2 + 0.03), (-gw / 2 - 0.03, gw / 2 + 0.03, -gh / 2 - 0.03, -gh / 2),
                                 (-gw / 2 - 0.03, -gw / 2, -gh / 2 - 0.01, gh / 2 + 0.01), (gw / 2, gw / 2 + 0.03, -gh / 2 - 0.01, gh / 2 + 0.01)):
        out.append(box(prefix + "DoorGlassRim", x + a0_, x + a1_, gy + b0_, gy + b1_, zf - 0.005, zf + 0.012, frame_m))
    p_lo, p_hi = y0 + 0.12, gy - gh / 2 - 0.1
    for s_ in (-1, 1):
        out.append(box(prefix + "DoorPanel", x + s_ * dw * 0.22 - dw * 0.17, x + s_ * dw * 0.22 + dw * 0.17, p_lo, p_hi, zf - 0.005, zf + 0.012, door_m))
    kx = x + dw / 2 - 0.09; ky = y0 + min(0.95, dh * 0.5)
    out.append(box(prefix + "DoorKnobPlate", kx - 0.02, kx + 0.02, ky - 0.08, ky + 0.08, zf - 0.003, zf + 0.008, frame_m))
    out.append(pipe(prefix + "DoorKnobNeck", (kx, ky, zf), (kx, ky, zf + 0.04), 0.01, frame_m, segs=8))
    out.append(sphere(prefix + "DoorKnob", (kx, ky, zf + 0.05), 0.024, frame_m, segs=10, rings=6))
    for yy in (y0 + 0.25, y0 + dh - 0.25):
        out.append(box(prefix + "DoorHinge", x - dw / 2 + 0.008, x - dw / 2 + 0.04, yy - 0.06, yy + 0.06, zf - 0.003, zf + 0.006, frame_m))
    for s_ in (-1, 1):
        out.append(box(prefix + "DoorJamb", x + s_ * (dw / 2 + 0.03) - 0.03, x + s_ * (dw / 2 + 0.03) + 0.03, y0 - 0.005, y0 + dh + 0.06, z0 - 0.02, z0 + 0.02, frame_m))
    out.append(box(prefix + "DoorHead", x - dw / 2 - 0.09, x + dw / 2 + 0.09, y0 + dh, y0 + dh + 0.07, z0 - 0.02, z0 + 0.03, frame_m))

def house(ps, fx, c, yaw_deg, w=2.8, d=2.8, hw=2.4):
    # 궤도 도시 집 (밝은 진주 벽 + 남보라 네모뿔 지붕 · 은빛 꼭지 별 + 앞 문 · 창 둘 — 문간 · 창 자리를 판 벽, 체크리스트 96 · 115)
    #  c = 앞면 가운데 아래 꽃잎 윗면, 받침 = 꽃잎 속까지 내린 판석 받침 (비탈에서 평평). 원점에 지은 뒤 돌려 옮김 (앞 = +z → yaw)
    loc = []
    y0 = c.y + 0.12
    body = box("SP_HouseBody", -w / 2, w / 2, y0 - 0.02, y0 + hw, -d, 0.0, "Evo3Pearl")
    h_door(loc, body, "SP_H", 0.0, y0, 0.0, 0.95, 2.05)
    for xs in (-0.95, 0.95):
        h_window(loc, body, "SP_H", xs, y0 + 1.0, 0.0, 0.5, 0.8)
    loc.append(body)
    loc.append(box("SP_HouseBase", -w / 2 - 0.2, w / 2 + 0.2, y0 - 1.4, y0, -d - 0.2, 0.25, "Evo4Stone"))
    loc.append(box("SP_HouseEave", -w / 2 - 0.12, w / 2 + 0.12, y0 + hw - 0.02, y0 + hw + 0.1, -d - 0.12, 0.12, "Evo4Trim"))
    bm = bmesh.new()
    ap = bm.verts.new((0.0, y0 + hw + 1.45, -d / 2))
    rc = [bm.verts.new(p_) for p_ in ((-w / 2 - 0.18, y0 + hw + 0.08, 0.18), (w / 2 + 0.18, y0 + hw + 0.08, 0.18), (w / 2 + 0.18, y0 + hw + 0.08, -d - 0.18), (-w / 2 - 0.18, y0 + hw + 0.08, -d - 0.18))]
    for q in range(4):
        bm.faces.new((rc[q], rc[(q + 1) % 4], ap))
    bm.faces.new(rc[::-1])
    to_blender(bm)
    loc.append(new_obj("SP_HouseRoof", bm, "Evo4Wall"))
    loc.append(cyl("SP_HouseFinial", 0.0, -d / 2, 0.05, y0 + hw + 1.3, y0 + hw + 1.85, "Evo4Trim", segs=8))
    star = sphere("SP_HouseStar", (0.0, y0 + hw + 1.9, -d / 2), 0.09, "Evo4Star", segs=10, rings=6)
    loc.append(box("SP_HouseStep", -0.7, 0.7, y0 - 0.4, y0 - 0.0, 0.2, 0.62, "Evo4Stone"))
    for o in loc + [star]:
        rot_y(o, 0.0, 0.0, -yaw_deg)
        o.data.transform(Matrix.Translation(U(c.x, 0.0, c.z)))
    ps.extend(loc); fx.append(star)

def garden_left(ps, low, fxl, leaves, canal):
    # 왼쪽: 궤도 도시 — 가운데 은하수 물길 (은빛 둑) + 양옆 판석 길 + 집 여섯 (물길을 봄) + 물길 건너는 작은 다리 둘
    pt = GARDEN["left"]
    u0, u1 = 0.14, 0.7
    Bs = Batch(); Bt = Batch()
    for s_ in (-1, 1):
        petal_path(Bs, pt, 0.16, TERRACE_U - 2.35 / (pt.L * S), s_ * 1.75, 0.55, seed=21 + s_)
    bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")
    N_ = 60; rows = []; acc = 0.0; prev = None; S_ = []
    for i in range(N_ + 1):
        u = u0 + (u1 - u0) * i / N_
        cc, n = garden_center(pt, u, 0.0)
        if prev is not None:
            acc += (cc - prev).length
        prev = cc; S_.append(acc)
        row = []
        for m_ in (-0.55, 0.0, 0.55):
            p_, n_ = garden_center(pt, u, m_)
            row.append(bm.verts.new(tuple(p_ + n_ * 0.035)))
        rows.append(row)
    for i in range(N_):
        for j in range(2):
            f = bm.faces.new((rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j]))
            for l, (ii, jj) in zip(f.loops, ((i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j))):
                l[uvl].uv = (S_[ii], (-0.55, 0.0, 0.55)[jj])
    to_blender(bm)
    canal.append(new_obj("SP_Canal", bm, "Evo4Galaxy"))
    for s_ in (-1, 1):
        pts = [garden_center(pt, u0 + (u1 - u0) * i / 40, s_ * 0.66) for i in range(41)]
        Bt.tube("Evo4Trim", [tuple(p_ + n_ * 0.07) for p_, n_ in pts], 0.09, segs=6)
    for (uu, s_) in ((0.3, -1), (0.56, -1), (0.36, 1), (0.62, 1)):
        c, n = garden_center(pt, uu, s_ * 3.4)
        face = (garden_center(pt, uu, 0.0)[0] - c); face.y = 0; face.normalize()
        yaw = math.degrees(math.atan2(face.x, face.z))
        house(ps, fxl, c, yaw, w=2.8, d=2.4)
        bc = c - face * 1.2
        block(bc.x, bc.z, 2.3, c.y - 0.5, c.y + 4.5)
    low.extend(Bs.objects("SP_LeftPath")); ps.extend(Bt.objects("SP_LeftTrim"))

def garden_back(ps, low, fxl, leaves):
    # 뒤: 바이오스피어 숲 — 가운데 길 + 양옆 나무 (Unity 식물 모델 자리) · 덤불 + 길 위 달무지개 아치 (Unity SoftRainbow)
    pt = GARDEN["back"]; rr = random.Random(43)
    Bs = Batch(); Bl = Batch()
    petal_path(Bs, pt, 0.16, TERRACE_U - 2.35 / (pt.L * S), 0.0, 0.75, seed=31)
    for (uu, m_, kind, sc) in ((0.3, -3.2, "Blossom", 0.85), (0.38, 3.4, "Blossom", 0.8), (0.6, -4.3, "Blossom", 0.9), (0.54, 3.1, "Blossom", 0.8),
                               (0.62, -3.0, "Blossom", 0.75), (0.66, 4.0, "Blossom", 0.75), (0.26, 4.2, "Blossom", 0.7)):
        c, n = garden_center(pt, uu, m_)
        du = 0.8 / (pt.L * S)
        yb = min(garden_center(pt, uu + du * math.cos(a_), m_ + 0.8 * math.sin(a_))[0].y for a_ in [k_ * math.pi / 8 for k_ in range(16)] + [0.0]) - 0.06
        PLANTS.append((kind, round(c.x, 3), round(yb, 3), round(c.z, 3), sc))
        block(c.x, c.z, 1.1 * sc * 1.6, yb - 0.3, yb + 5.0)
    for _ in range(26):
        u = rr.uniform(0.2, 0.72); m_ = rr.choice((-1, 1)) * rr.uniform(1.3, max(1.4, pt.half_w(u) - 1.2))
        c, n = garden_center(pt, u, m_)
        if not free(c.x, c.z, 0.45, c.y, c.y + 0.8):
            continue
        for q in range(9):
            Bl.leaf(rr.choice(("Evo3Leaf", "Evo3Leaf2")), tuple(c + UP * 0.02), q * 0.7 + rr.uniform(-0.2, 0.2), rr.uniform(0.5, 0.9), rr.uniform(0.3, 0.45), rr.uniform(0.12, 0.18), 0.9, segs=4)
        if rr.random() < 0.5:
            for q in range(3):
                Bl.ico("Evo3Lilac", tuple(c + UP * rr.uniform(0.25, 0.38) + Vector((rr.uniform(-0.15, 0.15), 0, rr.uniform(-0.15, 0.15)))), 0.06, sub=1)
        block(c.x, c.z, 0.5, c.y - 0.2, c.y + 0.9)
    c0, n0 = garden_center(pt, 0.48, 0.0)
    bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap"); NA = 40
    rows = []
    for i in range(NA + 1):
        t = math.pi * i / NA
        rows.append([(bm.verts.new(tuple(c0 + pt.side * (rr_ * math.cos(t)) + UP * (rr_ * math.sin(t) * 1.05))), vv, i / NA) for (rr_, vv) in ((3.0, 0.0), (3.55, 1.0))])
    for A, Bv in zip(rows, rows[1:]):
        f = bm.faces.new((A[0][0], A[1][0], Bv[1][0], Bv[0][0]))
        for l, q_ in zip(f.loops, (A[0], A[1], Bv[1], Bv[0])):
            l[uvl].uv = (q_[2], q_[1])
    to_blender(bm)
    fxl.append(new_obj("SP_MoonRainbow", bm, "Evo3SoftRainbow"))
    for s_ in (-1, 1):
        bc = c0 + pt.side * (s_ * 3.27)
        ps.append(lathe("SP_RainbowFoot", bc.x, bc.z, [(0.0, bc.y - 0.3), (0.42, bc.y - 0.3), (0.42, bc.y + 0.06), (0.25, bc.y + 0.16), (0.0, bc.y + 0.18)], "Evo4Trim", segs=20, smooth=False))
        block(bc.x, bc.z, 0.6, bc.y - 0.3, bc.y + 4)
    low.extend(Bs.objects("SP_BackPath")); leaves.extend(Bl.objects("SP_BackLeaf"))

def hedge_seg(B, pt, a, b, hgt=1.3, wd=0.42):
    # 정원 꽃잎 위 생울타리 토막 (a, b = (u, m)) — 밑은 꽃잎 면을 따라 · 윗면 둥근 어깨
    N_ = max(2, int(math.hypot((b[0] - a[0]) * pt.L * S, b[1] - a[1]) / 0.6) + 1)
    bm = B.bm("Evo3Hedge")
    rows = []
    for i in range(N_ + 1):
        f = i / N_
        u = a[0] + (b[0] - a[0]) * f; m_ = a[1] + (b[1] - a[1]) * f
        c, n = garden_center(pt, u, m_)
        c2, _ = garden_center(pt, a[0] + (b[0] - a[0]) * min(1, f + 0.01), a[1] + (b[1] - a[1]) * min(1, f + 0.01))
        c1, _ = garden_center(pt, a[0] + (b[0] - a[0]) * max(0, f - 0.01), a[1] + (b[1] - a[1]) * max(0, f - 0.01))
        t = (c2 - c1); t.y = 0; t.normalize(); sd_ = Vector((-t.z, 0, t.x))
        prof = [(-wd / 2, -0.06), (wd / 2, -0.06), (wd / 2, hgt - 0.12), (wd / 2 - 0.08, hgt), (-wd / 2 + 0.08, hgt), (-wd / 2, hgt - 0.12)]
        rows.append([bm.verts.new(tuple(c + sd_ * x_ + UP * y_)) for (x_, y_) in prof])
    for A, Bv in zip(rows, rows[1:]):
        for j in range(6):
            bm.faces.new((A[j], A[(j + 1) % 6], Bv[(j + 1) % 6], Bv[j]))
    bm.faces.new(rows[0][::-1]); bm.faces.new(rows[-1])

def garden_right(ps, low, fxl, leaves):
    # 오른쪽: AI 중추 생울타리 미로 (칸 넷 × 셋, 보랏빛 길 = 풀이 길)
    pt = GARDEN["right"]
    Bh = Batch(); Bs = Batch(); Bp = Batch()
    U0, U1 = 0.2, 0.56                                # 끝 마루 접시 (u 0.6부터 낮아짐) 앞에서 끝남, 칸 3 × 3 (길 폭 1.37 m — 걷기 1.3 m 넘게)
    NI = 3
    us = [U0 + (U1 - U0) * i / NI for i in range(NI + 1)]
    def m_at(u, j):
        hw_ = min(pt.half_w(u) - 1.0, 4.2)
        return -hw_ + 2 * hw_ * j / 3
    walls = []
    for j in (0, 3):                                  # 양옆 바깥 벽
        for i in range(NI):
            walls.append(((us[i], m_at(us[i], j)), (us[i + 1], m_at(us[i + 1], j))))
    for i in (0, NI):                                 # 아래 · 위 벽 (입구 · 출구 = 가운데 칸만 열림)
        for j in range(3):
            if j == 1:
                continue
            walls.append(((us[i], m_at(us[i], j)), (us[i], m_at(us[i], j + 1))))
    # 속 벽 (가로 = 줄 경계 i의 칸 j) — 풀이 길 (0,1) → (0,0) → (1,0) → (1,1) → (1,2) → (2,2) → (2,1) → 출구, 막다른 칸 (0,2) · (2,0)
    for (i, j) in ((1, 1), (1, 2), (2, 0), (2, 1)):
        walls.append(((us[i], m_at(us[i], j)), (us[i], m_at(us[i], j + 1))))
    for (a, b) in walls:
        hedge_seg(Bh, pt, a, b)
        for f in (0.0, 0.5, 1.0):
            c, n = garden_center(pt, a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f)
            block(c.x, c.z, 0.45, c.y - 0.2, c.y + 1.5)
    pts = [(us[0] + 0.006, (m_at(us[0], 1) + m_at(us[0], 2)) / 2)]                    # 빛 길 = 입구 벽 선 안쪽부터 (앞 판석과 겹치지 않게)
    for (i, j) in ((0, 1), (0, 0), (1, 0), (1, 1), (1, 2), (2, 2), (2, 1)):
        uc = (us[i] + us[i + 1]) / 2
        pts.append((uc, (m_at(uc, j) + m_at(uc, j + 1)) / 2))
    pts.append((us[NI] - 0.006, (m_at(us[NI], 1) + m_at(us[NI], 2)) / 2))
    seg_pts = []
    for (a, b) in zip(pts, pts[1:]):
        for k in range(10):
            f = k / 10
            seg_pts.append((a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f))
    seg_pts.append(pts[-1])
    Ls = pt.L * S                                                     # 꺾이는 곳 둥글게 (직각이면 안쪽 가장자리가 스스로 겹침 — ZFIGHT)
    sm = relax([Vector((u_ * Ls, m_, 0.0)) for (u_, m_) in seg_pts], 10)
    seg_pts = [(q.x / Ls, q.y) for q in sm]
    bm = Bp.bm("Evo3NeuronPurple")
    rows = []
    for k, (u, m_) in enumerate(seg_pts):
        c, n = garden_center(pt, u, m_)
        ca, _ = garden_center(pt, *seg_pts[max(0, k - 1)]); cb, _ = garden_center(pt, *seg_pts[min(len(seg_pts) - 1, k + 1)])
        t = cb - ca                                                  # 앞뒤 점 (꺾이는 곳 = 두 방향 평균)
        if t.length < 1e-6:
            t = pt.d.copy()
        t.normalize(); sd_ = n.cross(t).normalized()                 # 가로 = 꽃잎 면을 따라 (수평으로 잡으면 비탈에서 가장자리가 면 속에 묻힘)
        rows.append([bm.verts.new(tuple(c + sd_ * x_ + n * h_)) for (x_, h_) in ((-0.22, -0.014), (0.22, -0.014), (0.22, 0.026), (-0.22, 0.026))])
    for A, Bv in zip(rows, rows[1:]):
        for j in range(4):
            bm.faces.new((A[j], A[(j + 1) % 4], Bv[(j + 1) % 4], Bv[j]))
    bm.faces.new(rows[0][::-1]); bm.faces.new(rows[-1])
    petal_path(Bs, pt, 0.12, U0 - 0.035, (m_at(U0, 1) + m_at(U0, 2)) / 2, 0.75, seed=41)
    ps.extend(Bh.objects("SP_Hedge")); low.extend(Bs.objects("SP_RightPath")); low.extend(Bp.objects("SP_MazeGlow"))
    g["MAZE_ROUTE"] = [tuple(round(c_, 3) for c_ in garden_center(pt, u, m_)[0]) for (u, m_) in pts]

def pond_decor(leaves, fxl):
    # 연잎 · 핀 연꽃 (배 길 · 다리 · 선착장 비킴, 무리로 — 흩어진 어두운 점 금지 (체크리스트 220))
    rr = random.Random(57); Bl = Batch(); Bf = Batch()
    clusters = []
    for _ in range(400):
        if len(clusters) >= 14:
            break
        r_ = rr.choice((rr.uniform(9.4, 12.0), rr.uniform(15.9, 17.0))); a = rr.uniform(0, 360)
        if any(abs(((a - b) + 180) % 360 - 180) < 9.5 for b in BRIDGE_A) or abs(((a - DOCK_A) + 180) % 360 - 180) < 14:
            continue
        if any((P(r_, a) - P(rr2, a2)).length < 3.2 for (rr2, a2) in clusters):
            continue
        clusters.append((r_, a))
    k_all = 0
    for (r_, a) in clusters:
        c = P(r_, a, WATER)
        for k in range(rr.randint(3, 6)):
            p_ = c + Vector((rr.uniform(-1.1, 1.1), 0, rr.uniform(-1.1, 1.1)))
            rp = math.hypot(p_.x - CX, p_.z - CZ)
            if not (DRUM_R + 0.6 < rp < RIM_R0 - 0.5) or abs(rp - LANE_R) < LANE_HW + 0.6 or not free(p_.x, p_.z, 0.9, WATER - 0.2, WATER + 0.5):
                continue
            k_all += 1
            s_ = rr.uniform(0.45, 0.8); yy = WATER + 0.006 + 0.0012 * (k_all % 7)
            bm = Bl.bm("Evo3Leaf2")
            ctr = bm.verts.new((p_.x, yy + 0.006, p_.z)); cb = bm.verts.new((p_.x, yy - 0.01, p_.z))
            n0 = rr.uniform(0, 6.28); rg = []
            for q in range(17):
                aa = n0 + 0.35 + (2 * math.pi - 0.7) * q / 16
                rg.append(bm.verts.new((p_.x + s_ * math.cos(aa), yy, p_.z + s_ * math.sin(aa))))
            for q in range(16):
                bm.faces.new((ctr, rg[q], rg[q + 1])); bm.faces.new((cb, rg[q + 1], rg[q]))
            bm.faces.new((ctr, rg[16], cb)); bm.faces.new((ctr, cb, rg[0]))
            if rr.random() < 0.4:
                bc = Vector((p_.x + rr.uniform(-0.1, 0.1), yy + 0.03, p_.z + rr.uniform(-0.1, 0.1)))
                for q in range(8):
                    Bl.leaf("Evo4Moonflower", tuple(bc), q * math.pi / 4 + rr.uniform(-0.1, 0.1), 0.75, 0.26, 0.15, 0.5, segs=3, cup=0.5)
                for q in range(5):
                    Bl.leaf("Evo3Lilac", tuple(bc + UP * 0.02), q * 2 * math.pi / 5 + 0.3, 1.15, 0.2, 0.12, 0.3, segs=3, cup=0.6)
                Bf.ico("Light", tuple(bc + UP * 0.12), 0.06, sub=1)
    leaves.extend(Bl.objects("SP_PondLeaf")); fxl.extend(Bf.objects("SP_PondFx"))

def dock(ps, rails):
    # 선착장 (앞 왼쪽 물가 → 배 길 가장자리, 갑판 = 잔디 + 0.05, 은빛 기둥 · 양옆 난간 · 끝 둥근 참)
    a = math.radians(DOCK_A); d = Vector((math.cos(a), 0, math.sin(a))); sd = Vector((-d.z, 0, d.x))
    r0, r1, hw = RIM_R1 + 1.1, LANE_R + 1.12 + 1.25 + 0.28, 0.95        # 끝 둥근 참 (r1 − 1.25)이 배 테 (반지름 1.12)에서 0.28 m
    y = F + 0.05
    c0 = Vector((CX, 0, CZ))
    pts2 = [c0 + d * r0 + sd * hw, c0 + d * r1 + sd * hw]
    for k in range(1, 12):
        t = math.pi * k / 12
        pts2.append(c0 + d * (r1 - 1.25 * math.sin(t)) + sd * (hw * math.cos(t)))
    pts2 += [c0 + d * r1 - sd * hw, c0 + d * r0 - sd * hw]
    ps.append(prism_y("SP_Dock", [(p_.x, p_.z) for p_ in pts2], y - 0.22, y, "Evo4Deck"))
    for (rr_, s_) in ((r0 + 0.3, 1), (r0 + 0.3, -1), ((r0 + r1) / 2, 1), ((r0 + r1) / 2, -1), (r1, 1), (r1, -1)):
        q = c0 + d * rr_ + sd * s_ * (hw - 0.12)
        ps.append(cyl("SP_DockPost", q.x, q.z, 0.1, WATER - 0.4, y - 0.2, "Evo4Trim", segs=10))
    line = [c0 + d * (r0 + (r1 - r0) * i / 10) + sd * (hw - 0.08) + UP * (y + RAIL_H) for i in range(11)]
    for k in range(1, 12):
        t = math.pi * k / 12
        line.append(c0 + d * (r1 - (1.25 - 0.08) * math.sin(t)) + sd * ((hw - 0.08) * math.cos(t)) + UP * (y + RAIL_H))
    line += [c0 + d * (r0 + (r1 - r0) * i / 10) - sd * (hw - 0.08) + UP * (y + RAIL_H) for i in range(10, -1, -1)]
    rails.append((line, lambda p_: y))                                  # 양옆 + 끝 둥근 참 = 한 줄 (배는 바라보고 F로 탐)
    ep = c0 + d * (r1 - 0.6)
    EXP.append(("Dock", round(ep.x, 3), round(y, 3), round(ep.z, 3), round(math.degrees(math.atan2(-d.x, -d.z)) % 360, 1)))
    mc = c0 + d * ((r0 + r1) / 2)
    block(mc.x, mc.z, (r1 - r0) / 2 + 1.2, F - 1, F + 3)

def lotus_boat(name, c, fwd):
    # 연잎 배 (속 빈 그릇 — 바닥 = 수면 위 9 cm, 테 = 위로 말린 연잎 가장자리 · 뒤 앉음판 · 앞 연꽃 봉오리 등 (앉은 눈보다 45 cm 낮게), 체크리스트 130 · 195)
    fwd = Vector(fwd).normalized(); side = fwd.cross(UP).normalized(); c = Vector(c)
    parts = []
    NR = 40
    prof = [(0.25, -0.12), (0.8, -0.08), (1.0, 0.08), (1.08, 0.32), (1.12, 0.42), (1.06, 0.42), (1.0, 0.33), (0.92, 0.16), (0.75, 0.09)]
    bm = bmesh.new()
    rows = [[bm.verts.new(tuple(c + (fwd * math.cos(2 * math.pi * k / NR) + side * math.sin(2 * math.pi * k / NR)) * r_ * (1.0 + 0.08 * math.cos(2 * math.pi * k / NR)) + UP * y_)) for k in range(NR)] for (r_, y_) in prof]
    bot = bm.verts.new(tuple(c + UP * -0.12)); topc = bm.verts.new(tuple(c + UP * 0.09))
    for A, Bv in zip(rows, rows[1:]):
        for k in range(NR):
            bm.faces.new((A[k], A[(k + 1) % NR], Bv[(k + 1) % NR], Bv[k]))
    for k in range(NR):
        bm.faces.new((bot, rows[0][(k + 1) % NR], rows[0][k]))
        bm.faces.new((topc, rows[-1][k], rows[-1][(k + 1) % NR]))
    to_blender(bm)
    parts.append(new_obj(name + "Hull", bm, "Evo3Leaf2"))
    seat = c - fwd * 0.42 + UP * 0.3
    parts.append(obox(name + "Seat", seat.x, seat.y, seat.z, 0.9, 0.12, 0.42, "Evo3Pearl", ry=math.degrees(math.atan2(fwd.x, fwd.z)) + 90))
    for s_ in (-1, 1):
        lg = c - fwd * 0.42 + side * s_ * 0.32
        parts.append(cyl(name + "SeatLeg", lg.x, lg.z, 0.04, c.y + 0.07, c.y + 0.26, "Evo4Trim", segs=8))
    stem_b = c + fwd * 0.62 + UP * 0.07
    parts.append(tube(name + "Stem", [tuple(stem_b), tuple(stem_b + UP * 0.32 + fwd * 0.04), tuple(stem_b + UP * 0.48 + fwd * 0.1)], 0.025, "Evo4Stem", segs=6))
    bud = stem_b + UP * 0.56 + fwd * 0.12
    parts.append(sphere(name + "Bud", tuple(bud), 0.1, "Light", segs=12, rings=8, sy=1.3))
    for q in range(5):
        aa = q * 2 * math.pi / 5
        o = Vector((math.cos(aa), 0, math.sin(aa)))
        parts.append(sphere(name + "BudPetal", tuple(bud + o * 0.065 - UP * 0.03), 0.06, "Evo3Lilac", segs=8, rings=5, sy=1.6))
    return join(parts, name)

def boats(movers_out):
    for k, deg in enumerate((DOCK_A, DOCK_A + 180.0)):
        c = P(LANE_R, deg, WATER)
        fwd = P(LANE_R, deg + 5, WATER) - c
        o = lotus_boat("SP_Boat%d" % k, c, fwd)
        movers_out.append((o, "Boat%d" % k, (c.x, WATER, c.z)))
    g["COURSE"] = [(round(P(LANE_R, a_).x, 3), round(P(LANE_R, a_).z, 3)) for a_ in range(0, 360, 3)]

def lamps(ps, fxl):
    # 별 등불 (다리 발치 양옆 — 은빛 기둥 + 빛나는 별 둘을 엇갈림, 외형 모서리 등불)
    B = Batch()
    for deg in BRIDGE_A:
        a = math.radians(deg); d = Vector((math.cos(a), 0, math.sin(a))); sd = Vector((-d.z, 0, d.x))
        for s_ in (-1, 1):
            q = Vector((CX, F, CZ)) + d * 23.6 + sd * s_ * 1.75
            ps.append(lathe("SP_Lamp", q.x, q.z, [(0.0, F - 0.02), (0.24, F - 0.02), (0.24, F + 0.09), (0.13, F + 0.18), (0.075, F + 2.55), (0.12, F + 2.66), (0.0, F + 2.72)], "Evo4Trim", segs=16))
            top = Vector((q.x, F + 2.92, q.z))                                   # 별 아래 꼭지 (−0.24)가 기둥 머리 속
            bm = B.bm("Evo4Star")
            for (ax, sz) in ((sd, 0.0), (d, 0.004)):
                nrm = ax.cross(UP).normalized()
                cf = bm.verts.new(tuple(top + nrm * (0.03 + sz))); cb = bm.verts.new(tuple(top - nrm * (0.03 + sz)))
                rg = []
                for k in range(10):
                    aa = math.pi / 2 + k * math.pi / 5; r_ = 0.3 if k % 2 == 0 else 0.12
                    rg.append(bm.verts.new(tuple(top + ax * (r_ * math.cos(aa)) + UP * (r_ * math.sin(aa)))))
                for k in range(10):
                    kk = (k + 1) % 10
                    bm.faces.new((cf, rg[k], rg[kk])); bm.faces.new((cb, rg[kk], rg[k]))
            block(q.x, q.z, 0.45, F - 0.2, F + 3.4)
    fxl.extend(B.objects("SP_LampStar"))

def lift(ps, glass, out):
    # 해 전망대 승강기 (궤도 도시 틀 — 유리 관 · 앞 (−z) 미닫이 유리 문 · 정류장마다 문틀 · 호출 판, 칸 안 단추 둘): 아래 = 씨방 속 홀 바닥, 위 = 전망대
    gap = math.degrees(math.asin(LIFT_HW / SHAFT)) + 1.5
    zf = CZ - SHAFT - 0.06
    tops = {0: 5.5, 1: DECK_Y + 2.62}
    for k, yk in enumerate(STOPS):
        top = tops[k]
        glass.append(sector("SP_ShaftGlass", CX, CZ, SHAFT, SHAFT + 0.03, 270 + gap, 270 - gap + 360, yk, yk + 2.56, "Evo2ClearGlass", steps=40))
        glass.append(lathe_loop("SP_ShaftGlassTop", CX, CZ, [(SHAFT + 0.002, yk + 2.552), (SHAFT + 0.028, yk + 2.552), (SHAFT + 0.028, top), (SHAFT + 0.002, top)], "Evo2ClearGlass", segs=48))
        ps.append(sector("SP_ShaftFoot", CX, CZ, SHAFT - 0.01, SHAFT + 0.12, 270 + gap, 270 - gap + 360, yk - 0.01, yk + 0.08, "Evo4Trim", steps=40))
        for s in (-1, 1):
            ps.append(box("SP_ShaftJamb", CX + s * LIFT_HW - (0.24 if s < 0 else 0), CX + s * LIFT_HW + (0.24 if s > 0 else 0), yk - 0.01, yk + 2.53, zf - 0.04, zf + 0.25, "Evo4Trim"))
        ps.append(box("SP_ShaftLintel", CX - LIFT_HW - 0.24, CX + LIFT_HW + 0.24, yk + 2.5, yk + 2.62, zf - 0.04, zf + 0.25, "Evo4Trim"))
        ps.append(box("SP_ShaftSign", CX - 0.3, CX + 0.3, yk + 2.54, yk + 2.58, zf - 0.046, zf - 0.039, "Accent"))
        ps.append(box("SP_ShaftSill", CX - LIFT_HW - 0.02, CX + LIFT_HW + 0.02, yk - 0.03, yk + 0.004, CZ - SHAFT - 0.16, CZ - CAR_R - 0.015, "Evo4Trim"))
        for s in (-1, 1):
            x0, x1 = sorted((CX, CX + s * LIFT_HW))
            leaf = [box("SP_LDoorGlass", x0 + 0.01, x1 - 0.01, yk + 0.02, yk + 2.45, zf + 0.018, zf + 0.042, "Evo2ClearGlass"),
                    box("SP_LDoorEdge", (x1 - 0.04) if s > 0 else x0, x1 if s > 0 else (x0 + 0.04), yk + 0.02, yk + 2.45, zf + 0.01, zf + 0.05, "Evo4Trim"),
                    box("SP_LDoorMeet", x0 if s > 0 else (x1 - 0.03), (x0 + 0.03) if s > 0 else x1, yk + 0.02, yk + 2.45, zf + 0.01, zf + 0.05, "Evo4Trim")]
            out.append(join(leaf, "INT_%s_LiftDoor%d%s" % (NAME, k + 1, "R" if s > 0 else "L")))
        zc = zf - 0.04 + 0.003
        call = [box("SP_CallPlate", CX + LIFT_HW + 0.06, CX + LIFT_HW + 0.22, yk + 1.05, yk + 1.35, zc - 0.02, zc, "Evo3Pearl"),
                box("SP_CallLight", CX + LIFT_HW + 0.1, CX + LIFT_HW + 0.18, yk + 1.15, yk + 1.25, zc - 0.026, zc - 0.019, "Accent")]
        out.append(join(call, "INT_%s_LiftCall%d" % (NAME, k + 1)))
    cp, cg = [], []
    yc = STOPS[0] + 0.005
    cp.append(cyl("SP_CarFloor", CX, CZ, CAR_R, yc, yc + 0.08, "Evo4Trim", segs=40))
    cgap = math.degrees(math.asin(0.52 / CAR_R)) + 1
    cg.append(sector("SP_CarGlass", CX, CZ, CAR_R - 0.03, CAR_R - 0.01, 270 + cgap, 270 - cgap + 360, yc + 0.075, yc + 2.405, "Evo2ClearGlass", steps=36))
    cp.append(cyl("SP_CarRoof", CX, CZ, CAR_R + 0.01, yc + 2.4, yc + 2.5, "Evo3Pearl", segs=40))
    cp.append(cyl("SP_CarLamp", CX, CZ, 0.4, yc + 2.385, yc + 2.401, "Light", segs=24))
    cp.append(sector("SP_CarRail", CX, CZ, CAR_R - 0.12, CAR_R - 0.08, 312, 588, yc + 0.95, yc + 1.0, "Evo4Trim", steps=28))
    a = math.radians(270 + cgap + 10)
    p = Vector((CX, 0, CZ)) + Vector((math.cos(a), 0, math.sin(a))) * (CAR_R - 0.045)
    dd = Vector((CX - p.x, 0.0, CZ - p.z)).normalized()
    cp.append(obox("SP_CarPanel", p.x, yc + 1.32, p.z, 0.22, 0.6, 0.03, "Evo3Pearl", ry=math.degrees(math.atan2(dd.x, dd.z))))
    out.append(join(cp, "INT_%s_LiftCar" % NAME))
    out.append(join(cg, "INT_%s_LiftCarGlass" % NAME))
    for k in range(len(STOPS)):
        q = p + dd * 0.02
        y = yc + 1.2 + 0.16 * k
        out.append(join([obox("SP_CarBtn", q.x, y, q.z, 0.1, 0.1, 0.012, "Accent", ry=math.degrees(math.atan2(dd.x, dd.z)))], "INT_%s_LiftBtn%d" % (NAME, k + 1)))
    block(CX, CZ, SHAFT + 0.4, -99, 99)
    block(CX, CZ - SHAFT - 0.9, 0.7, HALL_Y - 0.2, HALL_Y + 2.5)

def puzzle_console(ps, out):
    # 프리즘 빛길 퍼즐 대 (씨방 속 둥근 방 뒤쪽 — 승강기 관을 등지고 바라봄): 은빛 받침 + 기운 짙은 판 (Unity가 판 위에 빛길 그림)
    c = Vector((CX, HALL_Y, CZ + 2.55))
    ps.append(lathe("SP_PuzzleBase", c.x, c.z, [(0.0, HALL_Y - 0.02), (0.42, HALL_Y - 0.02), (0.42, HALL_Y + 0.08), (0.18, HALL_Y + 0.2), (0.14, HALL_Y + 0.82), (0.3, HALL_Y + 0.9), (0.0, HALL_Y + 0.92)], "Evo4Trim", segs=20))
    board = [obox("SP_PuzzleBoard", c.x, HALL_Y + 1.02, c.z, 1.1, 0.04, 0.7, "ScreenDark", rx=-32),
             obox("SP_PuzzleRim", c.x, HALL_Y + 1.0, c.z, 1.18, 0.05, 0.78, "Evo4Trim", rx=-32)]
    out.append(join(board, "INT_%s_PuzzleBoard" % NAME))
    EXP.append(("Puzzle", round(c.x, 3), HALL_Y, round(c.z - 0.95, 3), 0.0))
    block(c.x, c.z, 0.7, HALL_Y - 0.2, HALL_Y + 1.6)

def lawn_decor(ps, leaves, fxl):
    # 잔디 모서리 달 바위 · 운석 수정 무리 + 은빛 풀 · 달맞이꽃 · 라일락 (길 · 문 · 다리 · 등 비킴)
    rr = random.Random(77); Bl = Batch(); Bf = Batch(); Br = Batch()
    for deg in BRIDGE_A:
        for (off, rad) in ((-18.0, 25.8), (16.0, 26.2)):
            c = P(rad, deg + off, F)
            if not in_room(c.x, c.z, 1.2) or door_zone(c.x, c.z) or not free(c.x, c.z, 0.9, F, F + 1):
                continue
            Br.ico("Evo4MoonRock", tuple(c + UP * 0.12), 0.55, s=(1.0, 0.55, 0.85), sub=2)
            for q in range(3):
                aa = q * 2.1 + rr.uniform(0, 1)
                dv = Vector((math.cos(aa) * 0.4, 1, math.sin(aa) * 0.4)).normalized()
                base = c + Vector((math.cos(aa) * 0.25, 0.32, math.sin(aa) * 0.25))
                tip = base + dv * rr.uniform(0.55, 0.8)
                bmq = Bf.bm("Evo3Prism")
                a_v = dv.cross(UP).normalized(); b_v = dv.cross(a_v)
                t_ = bmq.verts.new(tuple(tip)); b0 = bmq.verts.new(tuple(base - dv * 0.15))
                rg = [bmq.verts.new(tuple(base + (a_v * math.cos(k * math.pi / 3) + b_v * math.sin(k * math.pi / 3)) * 0.1)) for k in range(6)]
                for k in range(6):
                    bmq.faces.new((t_, rg[k], rg[(k + 1) % 6])); bmq.faces.new((b0, rg[(k + 1) % 6], rg[k]))
            block(c.x, c.z, 1.0, F - 0.2, F + 1.4)
    n = 0
    for _ in range(4000):
        if n >= 95:
            break
        x, z = rr.uniform(EX0 + 0.4, EX1 - 0.4), rr.uniform(EZ0 + 0.4, EZ1 - 0.4)
        if math.hypot(x - CX, z - CZ) < RIM_R1 + 0.35 or door_zone(x, z) or not free(x, z, 0.28, F - 0.1, F + 0.6):
            continue
        n += 1
        for q in range(rr.randint(4, 6)):
            a = rr.uniform(0, 6.28)
            Bl.leaf("Evo4SilverGrass", (x + 0.03 * math.cos(a), F, z + 0.03 * math.sin(a)), a, rr.uniform(1.0, 1.35), rr.uniform(0.3, 0.45), 0.035, 0.9, segs=2, cup=0.2)
        if rr.random() < 0.45:
            fc = Vector((x + rr.uniform(-0.08, 0.08), F + rr.uniform(0.22, 0.34), z + rr.uniform(-0.08, 0.08)))
            Bl.tube("Evo4Stem", [(fc.x, F - 0.02, fc.z), tuple(fc)], 0.008, segs=4)
            m_ = "Evo4Moonflower" if rr.random() < 0.6 else "Evo3Lilac"
            for q in range(5):
                Bl.leaf(m_, tuple(fc), q * 1.2566 + rr.uniform(-0.1, 0.1), 0.35, 0.07, 0.05, 0.3, segs=2, cup=0.4)
            Bl.ico("Evo4Pollen", tuple(fc + UP * 0.012), 0.014, sub=1)
        block(x, z, 0.22, F - 0.1, F + 0.5)
    print("LAWN tufts", n)
    leaves.extend(Bl.objects("SP_LawnLeaf")); fxl.extend(Bf.objects("SP_LawnFx")); ps.extend(Br.objects("SP_MoonRock"))

# ================= 3부: 동물 · 위아래 장치 자리 (풀꽃보다 먼저 비움) · 주민 자리 =================
CRITTER_AT = [("Bunny", "front", 0.35, -2.6, 60.0), ("Bunny", "front", 0.43, 2.9, 130.0), ("Deer", "back", 0.42, -2.9, 20.0), ("Fawn", "back", 0.37, -3.7, 35.0)]
SOLE = {"Bunny": 0.004, "Deer": -0.005, "Fawn": -0.005}           # 원점 = 땅 + (모델 발바닥 가장 낮은 점이 면 속 1 cm 안, 체크리스트 171)
GLADES = [("front", 0.35, -2.6, 0.55, 1.5), ("front", 0.43, 2.9, 0.55, 1.5), ("back", 0.4, -3.3, 1.2, 2.0)]   # 사슴 빈터 = 길 가장자리에서 2.5 m 밖 (빈터 비탈이 길 판석 밑까지 오면 꽃잎 격자 사이에서 판석이 묻힘)   # 동물 빈터 (꽃잎 · u · m · 평평한 반지름 · 바깥 반지름)
GLADE_T = []
TRANSIT = (34.75, F, 34.75)                         # 위아래 이동 장치 (4단계 성운 은 원판, 85 %) — 뒤 오른쪽 모서리 (문 패널 · 고리 길 밖, 체크리스트 265)
CRITTERS = []                                       # (종류, x, y, z, 바라보는 수학 각 φ) — Unity yaw = 180 − φ (체크리스트 147)

def reserve():
    block(TRANSIT[0], TRANSIT[2], 1.4, F - 0.2, F + 3.2)
    CRITTERS[:] = []
    for (k, deg, face) in (("Swan", 150.0, 240.0), ("Swan", 154.5, 250.0)):   # 연못 바깥 띠 (배 길 · 다리 · 연잎 비킴)
        p_ = P(16.45, deg, WATER)
        CRITTERS.append((k, round(p_.x, 3), round(WATER, 3), round(p_.z, 3), face))
        block(p_.x, p_.z, 0.75, WATER - 0.3, WATER + 1.2)
    for (k, nm, u, m_, face) in CRITTER_AT:
        pt = GARDEN[nm]
        c, n = garden_center(pt, u, m_)
        CRITTERS.append((k, round(c.x, 3), round(c.y + SOLE[k], 3), round(c.z, 3), face))
        block(c.x, c.z, 0.75 if k == "Deer" else 0.5, c.y - 0.3, c.y + 1.6)
    print("CRITTERS", CRITTERS)

def residents():
    # 주민 자리 (서는 자리 25 — 걸어서 닿음 · 문 · 길 · 장치 비킴, 바라보는 곳 = 수정 · 경치)
    want = []
    for c_deg in (-90.0, 0.0, 90.0, 180.0):                                      # 잔디 띠 (물가 테 ~ 고리 길 사이, 폭 1.5 m 넘는 곳)
        for o in (-33.0, 33.0):
            th = c_deg + o
            r_in = ring_path_r(th) - 0.65
            if r_in - RIM_R1 < 1.5:
                continue
            p_ = P((RIM_R1 + r_in) / 2, th, F)
            want.append((p_.x, F, p_.z, (CX, CZ), None))
    for (nm, u, m_) in (("front", 0.32, -2.0), ("front", 0.56, 2.3), ("left", 0.72, -3.0),
                        ("back", 0.3, 1.7), ("back", 0.57, -1.8), ("right", 0.15, -1.9), ("right", 0.73, 2.1)):
        c, n = garden_center(GARDEN[nm], u, m_)
        want.append((c.x, c.y, c.z, (CX, CZ), nm))
    for nm in ("front", "right", "back", "left"):                                 # 빛 장치 마루 옆 (경치 쪽)
        x, z, yt = TERR[nm]; pt = GARDEN[nm]
        q = Vector((x, yt, z)) + pt.side * 1.35 - pt.d * 0.2
        want.append((q.x, yt, q.z, (q.x + pt.d.x * 5, q.z + pt.d.z * 5), "terrace"))
    for s_ in (-1, 1):                                                            # 씨방 속 둥근 방
        want.append((CX + s_ * 2.05, HALL_Y, CZ + 0.9, (CX, CZ), None))
    for a_ in (40.0, 200.0):                                                      # 해 전망대 (유리 바닥, 바깥을 봄)
        q = P(2.75, a_, DECK_Y)
        want.append((q.x, DECK_Y, q.z, (CX + (q.x - CX) * 5, CZ + (q.z - CZ) * 5), None))
    q = P(RIM_R1 + 0.9, DOCK_A + 9.0, F)                                          # 선착장 옆 물가
    want.append((q.x, F, q.z, (CX, CZ), None))
    n_ok = 0
    for (x, y, z, look, gname) in want:
        done = False
        for (dx, dz) in [(0.0, 0.0)] + [(r_ * math.cos(math.pi * k_ / 6), r_ * math.sin(math.pi * k_ / 6)) for r_ in (0.25, 0.5) for k_ in range(12)]:
            px, pz = x + dx, z + dz
            if gname == "terrace":                                                # 마루 (장치 1.6 m · 서는 자리 1.5 m 밖 — 마루 전체를 막아 둔 자리)
                if dx or dz:
                    continue
            elif not in_room(px, pz, 0.6) or door_zone(px, pz) or not free(px, pz, 0.38, y - 0.1, y + 1.8):
                continue
            yy = y
            if gname not in (None, "terrace"):                                                  # 정원 위 = 옮긴 자리의 꽃잎 윗면 높이 (가장 가까운 (u, m))
                pt = GARDEN[gname]; best2 = None
                for i in range(90):
                    u = 0.05 + 0.85 * i / 89
                    for k_ in range(25):
                        m_ = -6.0 + 0.5 * k_
                        c_, _ = garden_center(pt, u, m_)
                        d_ = math.hypot(c_.x - px, c_.z - pz)
                        if best2 is None or d_ < best2[0]:
                            best2 = (d_, c_.y)
                yy = best2[1]
            spot("Stand", px, yy, pz, math.degrees(math.atan2(look[0] - px, look[1] - pz)))
            block(px, pz, 0.4, yy - 0.2, yy + 1.8)
            done = True; n_ok += 1
            break
        if not done:
            print("SPOT miss", round(x, 2), round(z, 2))
    print("SPOTS_N", n_ok)

# ---------------- 조립 ----------------
def build_a():
    ps, low, fx, soft, pet, glass, water, cry, arms, sun, hits = [], [], [], [], [], [], [], [], [], [], []
    for L_ in (SPOTS, PLANTS, BLOCK, MOVERS, EXP):
        L_.clear()
    ground(ps, low, water)
    lake_hit(hits)
    drum_hall(ps, fx)
    pod(ps, fx)
    rails = []
    for deg in BRIDGE_A:
        bridge(ps, rails, deg)
    B = Batch()
    for (line, fl) in rails:
        railing(B, line, fl)
    garden_rails(B)
    hall_gap_rails(B)
    ps.extend(B.objects("SP_Rail"))
    petals(ps, pet, soft)
    crystal(cry, ps, fx, arms)
    deck(ps, glass, fx, sun)
    return ps, low, fx, soft, pet, glass, water, cry, arms, sun, hits

def build_b(ps, low, fx, glass, leaves, canal, out):
    terraces(ps, low, MOVERS)
    lift(ps, glass, out)
    puzzle_console(ps, out)
    rails = []
    dock(ps, rails)
    B = Batch()
    for (line, fl) in rails:
        railing(B, line, fl, 1.6)
    ps.extend(B.objects("SP_DockRail"))
    boats(MOVERS)
    reserve()
    lamps(ps, fx)
    garden_left(ps, low, fx, leaves, canal)
    garden_right(ps, low, fx, leaves)
    garden_back(ps, low, fx, leaves)
    garden_front(ps, low, fx, leaves)
    ring_path(low)
    pond_decor(leaves, fx)
    lawn_decor(ps, leaves, fx)
    residents()

SP_PREVIEW = {"Evo4Lawn": (0.05, 0.12, 0.2, 1), "Evo4Wall": (0.17, 0.14, 0.36, 1), "Evo4Deck": (0.24, 0.2, 0.44, 1), "Evo4Low": (0.06, 0.05, 0.14, 1),
              "Evo4Trim": (0.82, 0.86, 0.95, 1), "Evo4Stone": (0.72, 0.75, 0.86, 1), "Evo4Galaxy": (0.06, 0.08, 0.25, 1), "Evo4Cyan": (0.45, 0.9, 1.0, 1),
              "Evo4Star": (1.0, 0.98, 0.9, 1), "Light": (1.0, 0.85, 0.5, 1), "Evo3Prism": (0.86, 0.95, 1.0, 1), "Evo4Petal": (0.55, 0.5, 1.0, 1),
              "Evo2ClearGlass": (0.8, 0.9, 1.0, 1), "Evo4Sun": (1.0, 0.82, 0.5, 1), "Evo2Sky": (0.012, 0.015, 0.04, 1)}

def run():
    for o in list(bpy.data.objects):
        if o.name.startswith(("SP_", "INT_" + NAME)):
            bpy.data.objects.remove(o, do_unlink=True)
    for m, c in SP_PREVIEW.items():
        mat(m).diffuse_color = c
    for nm in GARDEN:
        GARDEN[nm].flats = []
    leaves, canal, out = [], [], []
    TERR.clear()
    GLADE_T.clear()
    for (nm, u, m_, r_in, r_out) in GLADES:                         # 동물 빈터 = 꽃잎 가운데 면을 그 자리 높이로 수평 (비탈 5 ~ 10°에선 발 넷이 1.2 cm 안으로 닿지 않음, 체크리스트 232)
        pt = GARDEN[nm]
        c = pt.P(u, max(-0.98, min(0.98, m_ / pt.half_w(u))))
        GLADE_T.append((nm, c.x, c.z, r_in, r_out, c.y))
    for nm in ("front", "right", "back", "left"):                  # 끝 마루 접시를 먼저 정함 (꽃잎 · 난간 · 길이 같은 면을 씀)
        pt = GARDEN[nm]
        c, n = pt.top(TERRACE_U, 0.0)
        near, _ = pt.top(TERRACE_U - 2.1 / (pt.L * S), 0.0)
        yt = near.y + 0.02
        TERR[nm] = (c.x, c.z, yt)
        pt.flats.append((c.x, c.z, 2.25, 3.9, yt - pt.th(TERRACE_U, 0.0) / 2 - 0.05, "down"))
    for (nm, x, z, r_in, r_out, yt) in GLADE_T:
        GARDEN[nm].flats.append((x, z, r_in, r_out, yt, "level"))
    parts = build_a()
    ps, low, fx, soft, pet, glass, water, cry, arms, sun, hits = parts
    build_b(ps, low, fx, glass, leaves, canal, out)
    agg = {}
    for lst in (ps, low, fx, soft, pet, glass, water, cry, sun, hits, leaves, canal):
        for o in lst:
            k_ = o.name.split(".")[0]
            agg[k_] = agg.get(k_, 0) + sum(len(p.vertices) - 2 for p in o.data.polygons)
    print("PARTTRIS", sorted(agg.items(), key=lambda kv: -kv[1])[:24])
    res = []
    def J(lst, nm):
        if lst:
            o = join(lst, "INT_%s_%s" % (NAME, nm)); res.append(o); return o
    J(ps, "Shell"); J(low, "Low"); J(fx, "Fx"); J(soft, "Soft"); J(pet, "Petals"); J(glass, "Glass"); J(water, "Water")
    J(cry, "Crystal"); J(sun, "Sun"); J(hits, "LakeHit"); J(leaves, "Leaves"); J(canal, "Canal")
    for o in out:
        res.append(o)
    for (o, nm, p_) in MOVERS:
        if p_ is not None:
            w = U(*p_)
            o.data.transform(Matrix.Translation(-w)); o.location = w
        o.name = "INT_%s_%s" % (NAME, nm); res.append(o)
    g["SPOTS_OUT"], g["EXP_OUT"], g["PLANTS_OUT"] = list(SPOTS), list(EXP), list(PLANTS)
    print("EXP", EXP)
    print("PLANTS", PLANTS)
    print("SPOTS", SPOTS)
    print("TRANSIT", TRANSIT)
    g["CRITTERS_OUT"] = list(CRITTERS)
    for q, o in enumerate(arms):
        o.name = "INT_%s_Arm%d" % (NAME, q); res.append(o)
    res.append(sky())
    g["RESULT"] = res
    return res

run()
