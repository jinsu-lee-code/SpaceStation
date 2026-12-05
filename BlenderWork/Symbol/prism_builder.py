# 항성 프리즘 (지구급 상징 모듈 · 4단계 "우주 · 별빛", 성운 남보라) 정식 외형 — 사용자 2026-12-05: 탑형 "연꽃 + 솟은 해", 성운 테마.
# 칸 (Unity 좌표, 원점 칸 (0,0,0) 가운데 = 0): 0~2층 x · z 0~4 (5×5) / 3층 십자 = (2,3,2) ± x · z 한 칸 / 4~6층 가운데 기둥 (2, y, 2) = 83칸.
# 모델은 바깥 경계에서 0.08 안. evo_builder 이름공간 안에서 exec (Kit · _s3_start · _s4_base · _rmf_sweep · _obip · _blob · _ai_dots · CritterSet …).
# 구성: 4단계 받침 (남보라 옹벽 · 하늘빛 줄 · 별 넷 배지) 위 은하수 연못 (연잎 · 봉오리 · 별빛 점 · 백조) + 둘레 밤 잔디 (은빛 풀 · 달맞이꽃 · 별 등탑 넷)
#   + 가운데 연꽃: 북 (아치 창 여덟 · 모듈 색 물띠) · 씨방 → 바깥 넓은 꽃잎 넷 = 재료 정원 넷 (앞 항성 발전망 별꽃 밭 · 왼쪽 궤도 도시 · 뒤 바이오스피어 숲 · 오른쪽 AI 중추 미로)
#   · 대각 꽃잎 넷 (남보라 겉 · 밝은 안) · 가운데 꽃잎 여덟 (월장석 보라) · 안 꽃잎 여섯 (밝은 라벤더) · 꽃잎마다 은빛 테
#   + 씨방에서 솟은 큰 프리즘 수정 (속 금빛 별빛 핵) · 3층 십자 = 네 방향 수정 팔 + 4~6층 = 수정 첨탑 · 은빛 실 넷 · 무지개 고리 둘 · 꽃받침이 받친 작은 해 (빛살 열둘)
#   · 해를 도는 작은 행성 `SpinOrbit_StellarPrism`.
import bpy, bmesh, math, random
from mathutils import Vector, Matrix

SP_KEY = "Evo_StellarPrism"
SP_C = Vector((2.0, 0.0, 2.0))
SP_UP = Vector((0.0, 1.0, 0.0))
SP_YT = -0.26                      # 받침 윗면 (4단계 공통)
SP_WT = SP_YT + 0.01               # 연못 물 윗면
SP_COLORS = ((1.0, 0.79, 0.43), (0.32, 0.21, 0.08))      # 모듈 색 #FFE6B0 (선형) · 짙은 모듈 색
SP_BADGES = (((2.0, -0.29, -0.42 - 0.003), (0, 0, -1), (1, 0, 0)), ((-0.42 - 0.003, -0.29, 2.0), (-1, 0, 0), (0, 0, -1)))
SP_SUN = Vector((2.0, 6.04, 2.0)); SP_SUN_R = 0.27
SP_CELLS = set([(x, y, z) for y in range(3) for x in range(5) for z in range(5)] +
               [(2, 3, 2), (1, 3, 2), (3, 3, 2), (2, 3, 1), (2, 3, 3), (2, 4, 2), (2, 5, 2), (2, 6, 2)])
SP_SM = {}                         # id(kit) → [(첫 면, 끝 면)] 부드러운 음영으로 둘 면 범위


# ───────── 키트 도우미 ─────────
class _SpAcc:
    """키트 흉내: _add가 재질별 bmesh에 모았다가 flush 때 한 번에 키트에 넣음 (Kit._add는 매번 모든 면을 훑어 느림).
    smooth=True면 flush한 면 범위를 SP_SM에 적어 부드러운 음영으로."""
    def __init__(s, kit, smooth=False):
        s.kit = kit; s.mats = kit.mats; s.acc = {}; s.smooth = smooth
    def _add(s, tmp, mat, group=None):
        me = bpy.data.meshes.new("_spacc"); tmp.to_mesh(me); tmp.free()
        b = s.acc.get(mat)
        if b is None: b = s.acc[mat] = bmesh.new()
        b.from_mesh(me); bpy.data.meshes.remove(me)
    def box(s, *a, **kw): return Kit.box(s, *a, **kw)
    def cyl(s, *a, **kw): return Kit.cyl(s, *a, **kw)
    def flush(s):
        for mat, b in s.acc.items():
            n0 = len(s.kit.bm.faces)
            s.kit._add(b, mat, None)
            if s.smooth: SP_SM.setdefault(id(s.kit), []).append((n0, len(s.kit.bm.faces)))
        s.acc = {}

def _sp_add_multi(kit, bm, mats):
    """면마다 재질이 다른 닫힌 덩어리를 키트에 (mats = 면 만든 순서대로 재질 이름). 큰 n각형은 삼각형으로."""
    names = list(dict.fromkeys(mats)); lay = bm.faces.layers.int.new("spm")
    for f, m in zip(bm.faces, mats): f[lay] = names.index(m) + 1
    bm.normal_update()
    big = [f for f in bm.faces if len(f.verts) > 4]
    if big: bmesh.ops.triangulate(bm, faces=big)
    order = [names[max(0, f[lay] - 1)] for f in bm.faces]
    bm.faces.layers.int.remove(lay)
    if isinstance(kit, _SpAcc):      # 모아 두는 키트 = 재질별 bmesh라 면마다 재질을 못 둠
        raise RuntimeError("_sp_add_multi는 실제 Kit에만")
    n = len(order); kit._add(bm, order[0], None)
    kit.bm.faces.ensure_lookup_table(); nf = len(kit.bm.faces)
    for q, m in enumerate(order): kit.bm.faces[nf - n + q].material_index = kit.mats.index(m)

def _sp_lathe(kit, mat, prof, c, n=32, axis=(0, 1, 0), a0=0.0):
    """닫힌 회전체 (prof = (r, h) 아래 → 위, r = 0 점은 극점). 열린 끝은 뚜껑."""
    ax = Vector(axis).normalized(); u = Vector((1, 0, 0)) if abs(ax.x) < 0.9 else Vector((0, 0, 1))
    u = (u - ax*u.dot(ax)).normalized(); w = ax.cross(u); c = Vector(c)
    bm = bmesh.new(); rows = []
    for (r, h) in prof:
        if r <= 1e-7: rows.append([bm.verts.new(tuple(c + ax*h))])
        else: rows.append([bm.verts.new(tuple(c + ax*h + (u*math.cos(a0 + 2*math.pi*i/n) + w*math.sin(a0 + 2*math.pi*i/n))*r)) for i in range(n)])
    for A, B in zip(rows, rows[1:]):
        if len(A) == 1 and len(B) == 1: continue
        for i in range(n):
            j = (i + 1) % n
            if len(A) == 1: bm.faces.new((A[0], B[j], B[i]))
            elif len(B) == 1: bm.faces.new((A[i], A[j], B[0]))
            else: bm.faces.new((A[i], A[j], B[j], B[i]))
    if len(rows[0]) > 1: bm.faces.new(list(reversed(rows[0])))
    if len(rows[-1]) > 1: bm.faces.new(rows[-1])
    bm.normal_update()
    big = [f for f in bm.faces if len(f.verts) > 4]
    if big: bmesh.ops.triangulate(bm, faces=big)
    kit._add(bm, mat, None)

def _sp_torus(kit, mat, c, n, R, r, segs=64, rs=8, a0=0.0, a1=None, u_hint=None):
    """고리 관 (중심 c, 축 n, 큰 반지름 R, 관 반지름 r). a1이 있으면 a0 → a1 호 (끝 막음)."""
    nv = Vector(n).normalized(); u = Vector(u_hint) if u_hint else (Vector((1, 0, 0)) if abs(nv.x) < 0.9 else Vector((0, 0, 1)))
    u = (u - nv*u.dot(nv)).normalized(); v = nv.cross(u); c = Vector(c)
    if a1 is None:
        pts = [c + (u*math.cos(2*math.pi*i/segs) + v*math.sin(2*math.pi*i/segs))*R for i in range(segs)]
        bm = bmesh.new(); rings = []
        for i, p in enumerate(pts):
            rad = (p - c).normalized()
            rings.append([bm.verts.new(tuple(p + (rad*math.cos(2*math.pi*j/rs) + nv*math.sin(2*math.pi*j/rs))*r)) for j in range(rs)])
        for i in range(segs):
            A, B = rings[i], rings[(i + 1) % segs]
            for j in range(rs): bm.faces.new((A[j], A[(j + 1) % rs], B[(j + 1) % rs], B[j]))
        kit._add(bm, mat, None)
    else:
        pts = [tuple(c + (u*math.cos(a0 + (a1 - a0)*i/segs) + v*math.sin(a0 + (a1 - a0)*i/segs))*R) for i in range(segs + 1)]
        _rmf_sweep(kit, mat, pts, r, rs)

def _sp_circ(r, n=96, cx=2.0, cz=2.0, a0=0.0):
    return [(cx + r*math.cos(a0 + 2*math.pi*i/n), cz + r*math.sin(a0 + 2*math.pi*i/n)) for i in range(n)]

def _sp_star(kit, mat, c, X, Y, R, t, ratio=0.44, pts=5):
    """별 판 (X · Y 평면, 두께 t, 위 꼭짓점 = +Y)."""
    X = Vector(X).normalized(); Y = Vector(Y).normalized(); Z = X.cross(Y)
    place_basis(kit, mat, poly_bm(star_pts(R, R*ratio, pts, 90), -t/2, t/2), tuple(c), tuple(X), tuple(Y), tuple(Z))

def _sp_arch_pts(w, h, n=10):
    """아래 네모 + 위 반원 아치 (가운데 아래 = 0, 반시계)."""
    out = [(-w/2, 0.0), (w/2, 0.0), (w/2, h - w/2)]
    for i in range(1, n):
        a = math.pi*i/n; out.append((w/2*math.cos(a), h - w/2 + w/2*math.sin(a)))
    out.append((-w/2, h - w/2))
    return out


# ───────── 꽃잎 ─────────
class _SpPetal:
    """연꽃 꽃잎 곡면 (가운데 면 P(u, v): u = 밑동 0 → 끝 1, v = 왼 -1 → 오른 +1). 위(안)쪽 법선 N, 두께 th (가장자리 · 끝으로 얇아짐)."""
    def __init__(s, a, r0, L, W, t0, t1, curl, y0, thick, c=SP_C, wpow=0.75, taper=0.55):
        s.d = Vector((math.cos(a), 0.0, math.sin(a))); s.side = Vector((-math.sin(a), 0.0, math.cos(a)))
        s.r0, s.L, s.W, s.t0, s.t1, s.curl, s.y0, s.thick, s.c, s.wpow, s.taper = r0, L, W, math.radians(t0), math.radians(t1), curl, y0, thick, Vector(c), wpow, taper
    def width(s, u):
        return max(0.003, s.W*(max(0.0, math.sin(math.pi*min(u*1.05, 1.0)))**s.wpow)*(1 - 0.15*u))
    def P(s, u, v):
        w = s.width(u); t = s.t0 + (s.t1 - s.t0)*u; L = s.L*u
        return s.c + s.d*(s.r0 + L*math.cos(t)) + SP_UP*(s.y0 + L*math.sin(t)) + s.side*(v*w) + SP_UP*(s.curl*v*v) - s.d*(s.curl*0.6*v*v)
    def N(s, u, v):
        e = 1e-3
        du = s.P(min(u + e, 1.0), v) - s.P(max(u - e, 0.0), v); dv = s.P(u, min(v + e, 1.0)) - s.P(u, max(v - e, -1.0))
        n = dv.cross(du)
        return n.normalized() if n.length > 1e-12 else SP_UP.copy()
    def th(s, u, v):
        return s.thick*math.sqrt(max(0.0, 1 - v*v))*min(1.0, s.width(u)/0.08)*(1 - s.taper*u)
    def top(s, u, v, lift=0.0):
        n = s.N(u, v); return s.P(u, v) + n*(s.th(u, v)/2 + lift), n

def _sp_petal(kit, rimkit, pt, top_mat, bot_mat, rim=None, rim_r=0.011, NU=24, NV=12):
    """닫힌 꽃잎 덩어리 (윗면 top_mat · 아랫면 · 끝면 bot_mat, 양옆 가장자리에서 위 · 아래가 만남) + 양옆 은빛 테 관."""
    bm = bmesh.new(); T, B = {}, {}
    for i in range(NU + 1):
        u = i/NU
        for j in range(NV + 1):
            v = -1 + 2*j/NV; p = pt.P(u, v)
            if j in (0, NV): T[i, j] = B[i, j] = bm.verts.new(tuple(p))
            else:
                n = pt.N(u, v); h = max(0.0006, pt.th(u, v)/2)
                T[i, j] = bm.verts.new(tuple(p + n*h)); B[i, j] = bm.verts.new(tuple(p - n*h))
    mats = []
    for i in range(NU):
        for j in range(NV):
            bm.faces.new((T[i, j], T[i + 1, j], T[i + 1, j + 1], T[i, j + 1])); mats.append(top_mat)
    for i in range(NU):
        for j in range(NV):
            bm.faces.new((B[i, j + 1], B[i + 1, j + 1], B[i + 1, j], B[i, j])); mats.append(bot_mat)
    for i in (0, NU):
        loop = [T[i, j] for j in range(NV + 1)] + [B[i, j] for j in range(NV - 1, 0, -1)]
        bm.faces.new(loop if i == NU else list(reversed(loop))); mats.append(bot_mat)
    n0 = len(kit.bm.faces)
    _sp_add_multi(kit, bm, mats)
    SP_SM.setdefault(id(kit), []).append((n0, len(kit.bm.faces)))
    if rim:
        for sg in (-1.0, 1.0):
            _rmf_sweep(rimkit, rim, [tuple(pt.P(i/NU, sg)) for i in range(NU + 1)], rim_r, 6)

def _sp_band(kit, mat, pt, uv, half_w, y0, y1):
    """꽃잎 윗면을 따라 가는 네모 띠 (uv = 가운데 길 (u, v) 점들, 폭 ±half_w, 윗면에서 법선으로 y0 ~ y1)."""
    Q = []; Nn = []
    for (u, v) in uv:
        p, n = pt.top(u, v); Q.append(p); Nn.append(n)
    bm = bmesh.new(); rows = []
    for i in range(len(Q)):
        t = (Q[min(i + 1, len(Q) - 1)] - Q[max(i - 1, 0)]).normalized(); a = Nn[i].cross(t).normalized()
        rows.append([bm.verts.new(tuple(Q[i] + a*sx*half_w + Nn[i]*yy)) for (sx, yy) in ((-1, y0), (1, y0), (1, y1), (-1, y1))])
    for A, Bq in zip(rows, rows[1:]):
        for j in range(4): bm.faces.new((A[j], A[(j + 1) % 4], Bq[(j + 1) % 4], Bq[j]))
    bm.faces.new(list(reversed(rows[0]))); bm.faces.new(rows[-1])
    kit._add(bm, mat, None)

def _sp_path(way, step=0.01):
    """(u, v) 꺾인 길 → 고르게 나눈 점."""
    out = []
    for (a, b) in zip(way, way[1:]):
        L = math.hypot(b[0] - a[0], b[1] - a[1]); n = max(1, int(L/step))
        for i in range(n): out.append((a[0] + (b[0] - a[0])*i/n, a[1] + (b[1] - a[1])*i/n))
    out.append(way[-1]); return out


# ───────── 정원 넷 (넓은 꽃잎 위, 재료 3단계 모듈의 밤 모습) ─────────
def _sp_garden_stellar(kS, kF, fS, fF, pt, rnd, spots):
    """앞: 항성 발전망 → 별꽃 밭 (달맞이 별꽃 넷 줄 · 금빛 꽃술) + 꽃잎 끝 빛 모으는 은빛 접시 꽃 셋 (가운데 프리즘을 봄) + 금빛 꽃가루."""
    for u in (0.3, 0.38, 0.46, 0.54):
        for q in range(7):
            v = (-0.6 + 0.2*q)*(0.92 if u < 0.35 else 1.0) + rnd.uniform(-0.03, 0.03)
            p, n = pt.top(u, v)
            h = 0.085 + rnd.uniform(-0.01, 0.012)
            kF.cyl("NightLeaf", (p.x, p.y - 0.016 + (h + 0.016)/2, p.z), 0.0042, h + 0.016, 'y', 6, 0.0)
            hc = Vector((p.x, p.y + h + 0.002, p.z))
            tilt = (pt.d*0.25 + SP_UP).normalized()
            X = pt.side.copy(); Y = tilt.cross(X).normalized()
            place_basis(kF, "Moonflower", poly_bm(star_pts(0.03, 0.013, 5, 90 + rnd.uniform(0, 72)), -0.004, 0.0005), tuple(hc), tuple(X), tuple(Y), tuple(tilt))
            sr = rnd.uniform(0, 72)                                                                  # 빛나는 별꽃 (그늘진 앞쪽에서도 보이게 — Unity 2026-12-05)
            place_basis(fF, "FX_FluorWhite", poly_bm(star_pts(0.024, 0.0105, 5, 90 + sr), 0.0025, 0.0045), tuple(hc), tuple(X), tuple(Y), tuple(tilt))
            _ai_dots(fF, "FX_FluorGold", [(tuple(hc + tilt*0.0055), 0.0062)])
    target = SP_C + SP_UP*2.75
    for v in (-0.42, 0.0, 0.42):
        p, n = pt.top(0.645, v)
        base = Vector((p.x, p.y - 0.02, p.z)); top_ = base + SP_UP*0.2
        kS.cyl("S4Trim", tuple((base + top_)/2), 0.007, 0.2, 'y', 8, 0.0)
        aim = (target - top_).normalized()
        _sp_lathe(kS, "S4Trim", [(0.0, -0.004), (0.016, -0.004), (0.016, 0.006), (0.0, 0.008)], top_, 12)
        dc = top_ + aim*0.006
        _sp_lathe(kS, "S4Trim", [(0.0, 0.0), (0.03, 0.006), (0.058, 0.02), (0.064, 0.027), (0.058, 0.026), (0.03, 0.013), (0.0, 0.007)], dc, 28, tuple(aim))
        _rmf_sweep(kF, "S4Trim", [tuple(dc + aim*0.005), tuple(dc + aim*0.05)], 0.003, 6)
        _ai_dots(fF, "FX_FluorGold", [(tuple(dc + aim*0.054), 0.009)])
        spots.append((Vector((p.x, p.y, p.z)), 0.07))
    pol = []
    for _ in range(14):
        u = rnd.uniform(0.3, 0.56); v = rnd.uniform(-0.55, 0.55); p, n = pt.top(u, v)
        pol.append((tuple(p + SP_UP*rnd.uniform(0.13, 0.2)), 0.0035))
    _ai_dots(fF, "FX_FluorGold", pol)

def _sp_house(kF, kS, fF, base, face, w, d, h, rnd):
    """궤도 도시 집: 밝은 벽 (밑은 꽃잎 속 4cm) + 남보라 네모뿔 지붕 · 은빛 꼭지 + 앞면 금빛 창 둘 · 어두운 문."""
    f = Vector((face.x, 0.0, face.z)).normalized(); yaw = math.degrees(math.atan2(f.x, f.z))
    y0 = base.y - 0.04; cy = (y0 + base.y + h)/2
    kF.box("S4PetalHi", (base.x, cy, base.z), (w, base.y + h - y0, d), 0.06, 1, (0, yaw, 0))
    top = base.y + h
    _sp_lathe(kF, "S4Wall", [(0.0, -0.004), (math.hypot(w, d)/2*1.12, -0.004), (math.hypot(w, d)/2*1.12, 0.004), (0.0, 0.004 + 0.075 + 0.02*rnd.random())], Vector((base.x, top, base.z)), 4, (0, 1, 0), math.radians(yaw - 45))
    _ai_dots(kS, "S4Trim", [((base.x, top + 0.082 + 0.02, base.z), 0.007)])
    r = Vector((f.z, 0.0, -f.x))
    fc = base + f*(d/2 + 0.0025)
    for sx in (-1, 1):
        c = fc + r*(sx*w*0.26) + SP_UP*(h*0.62)
        place_basis(fF, "FX_FluorGold", poly_bm([(-0.011, -0.014), (0.011, -0.014), (0.011, 0.014), (-0.011, 0.014)], 0.0, 0.0025), tuple(c), tuple(r), (0, 1, 0), tuple(f))
    place_basis(kF, "S4Low", poly_bm(_sp_arch_pts(0.024, 0.05, 6), -0.003, 0.0015), tuple(base + f*(d/2) + SP_UP*0.0), tuple(r), (0, 1, 0), tuple(f))

def _sp_garden_city(kS, kF, fS, fF, pt, rnd, spots):
    """왼쪽: 궤도 도시 → 은하수 물길 (은빛 둑 · 다리 둘) 양옆 밝은 집 열둘 (금빛 창) + 꽃잎 끝 첨탑 (은빛 지붕 · 별)."""
    path = _sp_path([(0.2, 0.0), (0.64, 0.0)], 0.01)
    _sp_band(fF, "FX_GalaxyWater", pt, path, 0.05, -0.006, 0.0045)
    for sx in (-1, 1):
        pts = []
        for (u, v) in path:
            p, n = pt.top(u, v); a = n.cross(pt.d).normalized()
            pts.append(tuple(p + a*sx*0.056 + n*0.004))
        _rmf_sweep(kS, "S4Trim", pts, 0.0085, 6)
    for u in (0.36, 0.5):
        p, n = pt.top(u, 0.0); a = pt.side
        _rmf_sweep(kS, "S4Trim", [tuple(p + a*(0.075*math.cos(math.pi*i/12)) + n*(0.034*math.sin(math.pi*i/12) - 0.006)) for i in range(13)], 0.0065, 6)
    for i, u in enumerate((0.3, 0.41, 0.52)):
        for j, v in enumerate((-0.58, -0.3, 0.3, 0.58)):
            p, n = pt.top(u, v + rnd.uniform(-0.02, 0.02))
            q, _ = pt.top(u, 0.0)
            h = (0.085, 0.12, 0.15)[(i + j) % 3]
            _sp_house(kF, kS, fF, p, q - p, 0.1, 0.09, h, rnd)
            spots.append((p, 0.08))
    p, n = pt.top(0.69, 0.0); b = Vector((p.x, p.y, p.z))
    _sp_lathe(kS, "S4PetalHi", [(0.0, -0.035), (0.058, -0.035), (0.058, 0.05), (0.044, 0.075), (0.036, 0.3), (0.046, 0.31), (0.046, 0.33), (0.0, 0.33)], b, 20)
    _sp_lathe(kS, "S4Trim", [(0.0, 0.326), (0.052, 0.326), (0.0, 0.48)], b, 20)
    for y in (0.12, 0.19, 0.26):
        for q in range(4):
            a = math.pi/2*q + math.pi/4; o = Vector((math.cos(a), 0, math.sin(a)))
            r_ = 0.044 - 0.008*(y - 0.075)/0.225
            place_basis(fF, "FX_FluorGold", poly_bm([(-0.008, -0.016), (0.008, -0.016), (0.008, 0.016), (-0.008, 0.016)], 0.0, 0.002), tuple(b + SP_UP*y + o*(r_ + 0.0025)), tuple(SP_UP.cross(o)), (0, 1, 0), tuple(o))
    _sp_star(fF, "FX_FluorWhite", b + SP_UP*0.5, (1, 0, 0), (0, 1, 0), 0.03, 0.008)
    _sp_star(fF, "FX_FluorWhite", b + SP_UP*0.5, (0, 0, 1), (0, 1, 0), 0.03, 0.0081)
    spots.append((b, 0.1))

def _sp_garden_forest(kS, kF, fS, fF, pt, rnd, spots):
    """뒤: 바이오스피어 → 밤 숲 (청록 잎 · 라일락 꽃나무) + 반딧불 + 꽃잎 끝 구름 · 달무지개."""
    for u in (0.27, 0.36, 0.45, 0.54):
        for v in (-0.62, -0.31, 0.0, 0.31, 0.62):
            if u < 0.4 and abs(v) < 0.35: continue                                                    # 사슴 빈터
            if u > 0.5 and abs(v) < 0.45: continue                                                    # 무지개 발치
            uu = u + rnd.uniform(-0.02, 0.02); vv = v + rnd.uniform(-0.06, 0.06)
            p, n = pt.top(uu, vv); s = rnd.uniform(0.85, 1.2)
            kF.cyl("Trunk", (p.x, p.y + (0.1*s - 0.03)/2, p.z), 0.011*s, 0.1*s + 0.03, 'y', 7, 0.0)
            mat = "Lilac" if rnd.random() < 0.25 else ("NightLeaf" if rnd.random() < 0.55 else "NightLeaf2")
            _blob(kS, mat, (p.x, p.y + 0.1*s + 0.045*s, p.z), (0.062*s, 0.074*s, 0.062*s), None, 2)
            spots.append((p, 0.07*s))
    ff = []
    for _ in range(16):
        u = rnd.uniform(0.26, 0.56); v = rnd.uniform(-0.65, 0.65); p, n = pt.top(u, v)
        ff.append((tuple(p + SP_UP*rnd.uniform(0.05, 0.22)), 0.0038))
    _ai_dots(fF, "FX_FluorGold", ff)
    c, n = pt.top(0.6, 0.0)
    for i in range(7):
        _sp_torus(fF, "FX_Rainbow%d" % i, c, -pt.d, 0.3 - 0.013*i, 0.0062, 40, 6, math.radians(-8), math.radians(188), u_hint=pt.side)
    cc, _ = pt.top(0.66, 0.0)
    for (dx, dy, r) in ((0.0, 0.0, 0.11), (0.1, -0.015, 0.08), (-0.1, -0.01, 0.085), (0.05, 0.04, 0.07)):
        _blob(fS, "FX_Cloud", tuple(cc + pt.side*dx + SP_UP*(0.42 + dy)), (r*1.25, r*0.72, r), None, 2)

def _sp_garden_maze(kS, kF, fS, fF, pt, rnd, spots):
    """오른쪽: AI 중추 → 생울타리 미로 (네 줄 · 틈마다 엇갈림 · 양옆 벽) + 틈을 지나는 보랏빛 신경 길 + 꽃잎 끝 수정 뇌."""
    rows = (0.27, 0.36, 0.45, 0.54); gaps = (-0.3, 0.25, -0.1, 0.35); GH = 0.11
    for u, g in zip(rows, gaps):
        for (v0, v1) in ((-0.74, g - GH), (g + GH, 0.74)):
            _sp_band(kF, "Hedge", pt, _sp_path([(u, v0), (u, v1)], 0.02), 0.024, -0.02, 0.066)
    for sv in (-0.76, 0.76):
        _sp_band(kF, "Hedge", pt, _sp_path([(0.255, sv), (0.555, sv)], 0.01), 0.024, -0.02, 0.066)
    way = [(0.2, 0.0), (0.235, 0.0), (0.235, -0.3), (0.315, -0.3), (0.315, 0.25), (0.405, 0.25), (0.405, -0.1), (0.495, -0.1),
           (0.495, 0.35), (0.585, 0.35), (0.585, 0.0), (0.64, 0.0)]
    _sp_band(fF, "FX_FluorPurple", pt, _sp_path(way, 0.006), 0.0075, 0.0025, 0.0055)
    syn = []
    for u, g in zip(rows, gaps):
        for v in (g - GH - 0.02, g + GH + 0.02):
            p, n = pt.top(u, v); syn.append((tuple(p + n*0.078), 0.0075))
    _ai_dots(fF, "FX_FluorPurple", syn)
    p, n = pt.top(0.665, 0.0); b = Vector((p.x, p.y, p.z))
    _sp_lathe(kS, "S4Trim", [(0.0, -0.03), (0.062, -0.03), (0.062, 0.012), (0.04, 0.03), (0.03, 0.07), (0.05, 0.085), (0.0, 0.09)], b, 24)
    _obip(fF, "FX_Prism", tuple(b + SP_UP*0.15), (0, 1, 0), 0.075, 0.13, 0.07, 6, 0.3)
    _blob(fS, "FX_FluorPurple", tuple(b + SP_UP*0.15), (0.034, 0.038, 0.034), None, 2)
    spots.append((b, 0.1))


# ───────── 본체 ─────────
def build_stellar_prism(location=(0.0, 0.0, 0.0), seed=211):
    key = SP_KEY; col = "EVO_" + key
    SP_SM.clear()
    _s3_clean(key)
    _ty_remove(["SpinOrbit_StellarPrism"])
    pal, k, mats, fx, rnd = _s3_start(key, SP_COLORS, seed, extra={
        "S4Wall": ("EVO_S4Wall", (0.17, 0.14, 0.36), 0.3), "S4Deck": ("EVO_S4Deck", (0.24, 0.2, 0.44), 0.3),
        "S4Low": ("EVO_S4Low", (0.06, 0.05, 0.14), 0.35), "S4Trim": ("EVO_S4Trim", (0.82, 0.86, 0.95), 0.18),
        "Lawn": ("EVO_NightLawn", (0.05, 0.12, 0.2), 0.85), "SilverGrass": ("EVO_SilverGrass", (0.62, 0.72, 0.8), 0.6),
        "Moonflower": ("EVO_Moonflower", (0.88, 0.92, 1.0), 0.5), "Lilac": ("EVO_Lilac", (0.8, 0.73, 0.97), 0.45),
        "MoonRock": ("EVO_MoonRock", (0.42, 0.44, 0.52), 0.85),
        "PetalOut": ("EVO_S4PetalOut", (0.17, 0.14, 0.36), 0.3), "PetalIn": ("EVO_S4PetalIn", (0.3, 0.25, 0.55), 0.3),
        "PetalLawn": ("EVO_PetalLawn", (0.07, 0.17, 0.24), 0.85),
        "S4Petal": ("EVO_S4Petal", (0.44, 0.4, 0.78), 0.35), "S4PetalHi": ("EVO_S4PetalHi", (0.74, 0.72, 0.96), 0.3),
        "NightLeaf": ("EVO_NightLeaf", (0.07, 0.24, 0.27), 0.7), "NightLeaf2": ("EVO_NightLeaf2", (0.13, 0.36, 0.42), 0.7),
        "Hedge": ("EVO_NightHedge", (0.06, 0.21, 0.2), 0.8), "LilyPad": ("EVO_NightLily", (0.09, 0.27, 0.29), 0.6)})
    s4_style("nebula")
    # Unity 조명 보정 (2026-12-05 Unity 렌더): 해가 뒤(+z) 위에서만 비춰 앞면은 갈색 주변광만 받음 → 금속성 0 남보라 꽃잎이 갈색으로 보였음.
    #   통신기지 돔 (S4Wall 금속성 0.3)처럼 우주 하늘빛을 비추게 금속성 0.2 ~ 0.3 + 더 푸른 색. 은빛 테 금속성 0.95는 어두운 우주를 비춰 검은 선 → 0.45 (이 파일만).
    flat_mat("EVO_S4Trim", (0.84, 0.88, 0.98), 0.28, 0.45)
    for nm_, c_, r_, m_ in (("EVO_S4PetalOut", (0.15, 0.14, 0.44), 0.3, 0.3), ("EVO_S4PetalIn", (0.27, 0.25, 0.66), 0.3, 0.28),
                            ("EVO_S4Petal", (0.38, 0.38, 0.9), 0.32, 0.25), ("EVO_S4PetalHi", (0.64, 0.68, 1.0), 0.3, 0.2)):
        flat_mat(nm_, c_, r_, m_)
    glow_mat("FX_SunCore", (1.0, 0.82, 0.5), 4.0)                                               # 작은 해 (Unity M_SunCore = 강한 HDR 발광 · 블룸)
    pal["Lawn"]["palette_all"] = True
    for nm in ("PetalLawn", "PetalOut", "PetalIn", "S4Petal", "S4PetalHi", "EvoTint"):          # 큰 곡면은 통째로 색 칸 (굽기 격자 얼룩이 났음)
        pal[nm]["palette_all"] = True
    fx.mats += ["FX_FluorCyan", "FX_GalaxyWater", "FX_FluorPurple", "FX_SunCore"]
    kS, kF = _SpAcc(k, True), _SpAcc(k, False)
    fS, fF = _SpAcc(fx, True), _SpAcc(fx, False)
    C = SP_C; UP = SP_UP; YT = SP_YT; WT = SP_WT
    def P(r, a, y): return Vector((C.x + r*math.cos(a), y, C.z + r*math.sin(a)))

    # ══ 받침 · 연못 · 둘레 잔디 ══
    PLAN = rrect(2.0, 2.0, 2.42, 2.42, 0.6, 10)
    _s4_base(k, fx, PLAN, YT, SP_BADGES)
    revolve(fx, "FX_GalaxyWater", [(1.0, YT - 0.004), (2.2, YT - 0.004), (2.2, WT), (1.0, WT)], (C.x, 0.0, C.z), (0, 1, 0), 128)
    revolve(k, "S4Trim", [(2.186, YT - 0.005), (2.247, YT - 0.005), (2.247, YT + 0.019), (2.186, YT + 0.019)], (C.x, 0.0, C.z), (0, 1, 0), 128)
    revolve(fx, "FX_FluorCyan", [(2.2495, YT + 0.006), (2.2525, YT + 0.006), (2.2525, YT + 0.011), (2.2495, YT + 0.011)], (C.x, 0.0, C.z), (0, 1, 0), 128)
    spots = []                                                                              # 동물 · 소품 자리 (겹침 피하기)
    AX = [0.0, math.pi/2, math.pi, -math.pi/2]
    def near_axis(a, tol):
        return any(abs(math.atan2(math.sin(a - b), math.cos(a - b))) < tol for b in AX)
    SWANS = ((1.93, -146.0, -60.0), (1.72, -128.0, -40.0))
    pads = [(P(r, math.radians(a), WT), 0.07) for (r, a, _) in SWANS]
    rp = random.Random(seed + 1)
    tries = 0
    while len(pads) < 40 and tries < 6000:
        tries += 1
        a = rp.uniform(-math.pi, math.pi); r = rp.uniform(1.18, 2.08); s = rp.uniform(0.045, 0.085)
        if near_axis(a, 0.36): continue
        c = P(r, a, WT)
        if any((c - q).length < s + qs + 0.02 for (q, qs) in pads): continue
        pads.append((c, s))
    pads = pads[len(SWANS):]
    for (c, s) in pads:
        notch = rp.uniform(0, 2*math.pi); pts = []
        for i in range(22):
            t = notch + 0.32 + (2*math.pi - 0.64)*i/21; pts.append((s*math.cos(t), s*math.sin(t)))
        pts.append((0.0, 0.0))
        place_basis(kF, "LilyPad", poly_bm(pts, -0.003, 0.0045), (c.x, WT, c.z), (1, 0, 0), (0, 0, -1), (0, 1, 0))
        rr_ = rp.random()
        if rr_ < 0.22:                                                                          # 봉오리
            bc = c + Vector((0.0, 0.004 + 0.02, 0.0))
            _obip(kS, "S4PetalHi", tuple(bc), (0, 1, 0), 0.016, 0.03, 0.022, 5, rp.uniform(0, 1))
            _ai_dots(fF, "FX_TwinkleWhite", [(tuple(bc + Vector((0, 0.033, 0))), 0.004)])
        elif rr_ < 0.55:                                                                        # 핀 작은 연꽃 (꽃잎 여섯 · 금빛 꽃술)
            a0 = rp.uniform(0, 1)
            for q in range(6):
                pt = _SpPetal(a0 + math.pi/3*q, 0.004, 0.05, 0.02, 22, 58, 0.004, WT + 0.004, 0.006, c=Vector((c.x, 0.0, c.z)))
                _sp_petal(k, kS, pt, "S4PetalHi", "S4Petal", None, 0.0, 6, 4)
            _ai_dots(fF, "FX_FluorGold", [((c.x, WT + 0.012, c.z), 0.007)])
    tw = []
    while len(tw) < 80:
        a = rp.uniform(-math.pi, math.pi); r = rp.uniform(1.12, 2.15); c = P(r, a, WT + 0.0045)
        if any((c - q).length < qs + 0.01 for (q, qs) in pads): continue
        tw.append((tuple(c), rp.uniform(0.0035, 0.0075)))
    _ai_dots(fF, "FX_TwinkleWhite", tw)

    # 둘레 밤 잔디 (연못 밖 · 받침 모서리): 별 등탑 넷 · 은빛 풀 · 달맞이꽃 · 월석 · 작은 수정
    def in_lawn(x, z, m=0.07):
        dx = abs(x - C.x) - (2.42 - 0.6); dz = abs(z - C.z) - (2.42 - 0.6)
        if dx > 0 and dz > 0 and math.hypot(dx, dz) > 0.6 - m: return False
        if abs(x - C.x) > 2.42 - m or abs(z - C.z) > 2.42 - m: return False
        return math.hypot(x - C.x, z - C.z) > 2.3
    for (sx, sz) in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        b = Vector((C.x + sx*2.02, YT - 0.004, C.z + sz*2.02))
        _sp_lathe(kS, "S4Trim", [(0.0, 0.0), (0.068, 0.0), (0.068, 0.022), (0.04, 0.042), (0.026, 0.05), (0.02, 0.34), (0.033, 0.36), (0.033, 0.38), (0.0, 0.392)], b, 20)
        _sp_lathe(kF, "S4Low", [(0.0, 0.004), (0.074, 0.004), (0.074, 0.012), (0.0, 0.012)], b, 20)
        sc = b + UP*0.404
        dd = Vector((sx, 0, sz)).normalized(); pp = Vector((-dd.z, 0, dd.x))
        _sp_star(fF, "FX_FluorWhite", sc, pp, (0, 1, 0), 0.055, 0.012)
        _sp_star(fF, "FX_FluorWhite", sc, dd, (0, 1, 0), 0.055, 0.0122)
        spots.append((b, 0.09))
    gb = bmesh.new(); fl = {"Moonflower": [], "Lilac": [], "FX_TwinkleWhite": []}
    rg = random.Random(seed + 2); n_tuft = 0; tries = 0
    while n_tuft < 120 and tries < 20000:
        tries += 1
        x = rg.uniform(C.x - 2.4, C.x + 2.4); z = rg.uniform(C.z - 2.4, C.z + 2.4)
        if not in_lawn(x, z): continue
        if any((Vector((x, YT, z)) - q).length < qs + 0.03 for (q, qs) in spots): continue
        n_tuft += 1
        for q in range(5):
            a = rg.uniform(0, 2*math.pi); h = rg.uniform(0.03, 0.06); lean = rg.uniform(0.004, 0.014)
            bx, bz = x + 0.006*math.cos(a), z + 0.006*math.sin(a)
            tip = gb.verts.new((bx + lean*math.cos(a), YT + h, bz + lean*math.sin(a)))
            ring = [gb.verts.new((bx + 0.0028*math.cos(a + w*2.09), YT - 0.004, bz + 0.0028*math.sin(a + w*2.09))) for w in range(3)]
            for w in range(3): gb.faces.new((tip, ring[w], ring[(w + 1) % 3]))
            gb.faces.new(list(reversed(ring)))
        if rg.random() < 0.55:
            fl["Moonflower" if rg.random() < 0.6 else "Lilac"].append(((x + rg.uniform(-0.02, 0.02), YT + 0.007, z + rg.uniform(-0.02, 0.02)), rg.uniform(0.008, 0.011)))
        if rg.random() < 0.25:
            fl["FX_TwinkleWhite"].append(((x, YT + rg.uniform(0.07, 0.12), z), 0.004))
    kF._add(gb, "SilverGrass", None)
    _ai_dots(kF, "Moonflower", fl["Moonflower"]); _ai_dots(kF, "Lilac", fl["Lilac"]); _ai_dots(fF, "FX_TwinkleWhite", fl["FX_TwinkleWhite"])
    for (sx, sz) in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        for (o1, o2, s_) in ((1.62, 2.22, 1.0), (2.22, 1.62, 0.8)):
            x, z = C.x + sx*o1, C.z + sz*o2
            _blob(kS, "MoonRock", (x, YT + 0.008*s_, z), (0.03*s_, 0.02*s_, 0.026*s_), None, 2)
            for q in range(3):
                a = q*2.1 + x; dv = Vector((math.cos(a)*0.5, 1, math.sin(a)*0.5)).normalized()
                _obip(fF, "FX_Prism", (x + 0.012*math.cos(a)*s_, YT + 0.02*s_, z + 0.012*math.sin(a)*s_), tuple(dv), 0.007*s_, 0.03*s_*(1 - 0.2*q), 0.004, 5)

    # ══ 가운데 연꽃 홀: 북 (아치 창 · 물띠) · 덮개 · 씨방 ══
    prism_y(k, "S4Wall", _sp_circ(1.05, 96), YT - 0.012, 0.07)
    revolve(k, "S4Trim", [(0.98, 0.055), (1.072, 0.055), (1.072, 0.1), (0.98, 0.1)], (C.x, 0.0, C.z), (0, 1, 0), 96)
    prism_y(k, "S4Deck", _sp_circ(1.0, 96), 0.04, 0.094)
    revolve(k, "EvoTint", [(1.044, WT - 0.008), (1.058, WT - 0.008), (1.058, WT + 0.022), (1.044, WT + 0.022)], (C.x, 0.0, C.z), (0, 1, 0), 96)
    for q in range(8):
        a = math.radians(22.5 + 45*q); o = Vector((math.cos(a), 0, math.sin(a))); r_ = Vector((o.z, 0, -o.x))
        org = C + o*1.05 + UP*(WT + 0.035)
        place_basis(kF, "S4Low", poly_bm(_sp_arch_pts(0.13, 0.215, 10), -0.006, 0.004), tuple(org), tuple(r_), (0, 1, 0), tuple(o))
        place_basis(fF, "FX_FluorGold", poly_bm(_sp_arch_pts(0.092, 0.18, 10), 0.0055, 0.0085), tuple(org + UP*0.016), tuple(r_), (0, 1, 0), tuple(o))
        _rmf_sweep(kF, "S4Trim", [tuple(org + r_*x_ + UP*y_ + o*0.006) for (x_, y_) in [(-0.065, 0.0)] + [(0.065*math.cos(math.pi*(1 - i/10)), 0.15 + 0.065*math.sin(math.pi*(1 - i/10))) for i in range(11)] + [(0.065, 0.0)]], 0.0045, 5)
    _sp_lathe(kS, "S4Deck", [(0.0, 0.06), (0.47, 0.06), (0.48, 0.2), (0.43, 0.36), (0.34, 0.5), (0.19, 0.6), (0.0, 0.632)], C, 48)
    seeds = []                                                                               # 씨방 = 금빛 씨앗 등불 (위에서 본 꽃 한가운데가 검게 비어 보였음)
    for (n_, r_, y_, s_) in ((7, 0.1, 0.616, 0.02), (13, 0.205, 0.592, 0.022), (19, 0.3, 0.535, 0.02)):
        for q in range(n_):
            a = 2*math.pi*(q + 0.5*(n_ % 2))/n_; seeds.append((tuple(C + Vector((r_*math.cos(a), 0.0, r_*math.sin(a))) + UP*y_), (s_, s_*0.7, s_)))
    _ai_balls(fF, "FX_FluorGold", seeds, 1)
    _sp_torus(fF, "FX_FluorGold", (C.x, 0.455, C.z), (0, 1, 0), 0.372, 0.011, 64, 6)

    # ══ 꽃잎 (바깥 → 안) ══
    BIG = {}
    for name, a in (("right", 0.0), ("back", math.pi/2), ("left", math.pi), ("front", -math.pi/2)):
        pt = _SpPetal(a, 0.55, 1.86, 0.98, 2, 22, 0.1, 0.12, 0.06)
        _sp_petal(k, kS, pt, "PetalLawn", "PetalOut", "S4Trim", 0.014, 26, 16); BIG[name] = pt
    for q in range(4):
        pt = _SpPetal(math.radians(45 + 90*q), 0.6, 2.3, 0.9, 20, 55, 0.22, 0.1, 0.05)
        _sp_petal(k, kS, pt, "PetalIn", "PetalOut", "S4Trim", 0.012, 26, 14)
    for q in range(8):
        pt = _SpPetal(math.radians(22.5 + 45*q), 0.4, 2.05, 0.55, 38, 70, 0.12, 0.1, 0.04)
        _sp_petal(k, kS, pt, "S4PetalHi", "S4Petal", "S4Trim", 0.0095, 24, 12)
    for q in range(6):
        pt = _SpPetal(math.radians(15 + 60*q), 0.22, 1.85, 0.42, 55, 80, 0.07, 0.25, 0.035)
        _sp_petal(k, kS, pt, "S4PetalHi", "S4PetalHi", "S4Trim", 0.008, 22, 10)
    # 안 꽃잎 · 대각 꽃잎 안쪽 별빛 이슬
    dew = []
    for q in range(4):
        pt = _SpPetal(math.radians(45 + 90*q), 0.6, 2.3, 0.9, 20, 55, 0.22, 0.1, 0.05)
        for _ in range(9):
            p, n = pt.top(rnd.uniform(0.35, 0.85), rnd.uniform(-0.7, 0.7), 0.0035); dew.append((tuple(p), rnd.uniform(0.0035, 0.006)))
    _ai_dots(fF, "FX_TwinkleWhite", dew)

    # ══ 정원 넷 ══
    rg2 = random.Random(seed + 3)
    _sp_garden_stellar(kS, kF, fS, fF, BIG["front"], random.Random(seed + 11), spots)
    _sp_garden_city(kS, kF, fS, fF, BIG["left"], random.Random(seed + 12), spots)
    _sp_garden_forest(kS, kF, fS, fF, BIG["back"], random.Random(seed + 13), spots)
    _sp_garden_maze(kS, kF, fS, fF, BIG["right"], random.Random(seed + 14), spots)

    # ══ 프리즘 수정 (씨방에서 솟음) + 3층 십자 수정 팔 ══
    _obip(fF, "FX_Prism", tuple(C + UP*2.6), (0, 1, 0), 0.3, 0.82, 2.15, 6, 0.0)
    _blob(fS, "FX_FluorGold", tuple(C + UP*2.56), (0.075, 0.095, 0.075), None, 2)
    revolve(kS, "S4Trim", [(0.258, 2.582), (0.326, 2.582), (0.326, 2.618), (0.258, 2.618)], (C.x, 0.0, C.z), (0, 1, 0), 48)
    for q in range(4):
        d = Vector((math.cos(math.pi/2*q), 0.0, math.sin(math.pi/2*q))); f = (d*math.cos(math.radians(4)) + UP*math.sin(math.radians(4))).normalized()
        Wc = C + d*0.66 + UP*2.95
        _obip(fF, "FX_Prism", tuple(Wc), tuple(f), 0.14, 0.72, 0.54, 6, 0.0)
        revolve(kS, "S4Trim", [(0.128, -0.022), (0.166, -0.022), (0.166, 0.022), (0.128, 0.022)], tuple(Wc), tuple(f), 36)
        _ai_dots(fF, "FX_TwinkleWhite", [(tuple(Wc + f*0.7), 0.02)])

    # ══ 4 ~ 6층 기둥: 수정 첨탑 · 은빛 실 넷 · 무지개 고리 둘 · 꽃받침 · 해 · 빛살 ══
    _sp_lathe(fF, "FX_Prism", [(0.0, 3.15), (0.1, 3.36), (0.086, 4.6), (0.062, 5.5), (0.0, 5.84)], C, 6, (0, 1, 0), math.pi/6)
    Y0, Y1, Y2, Y3 = 2.6, 3.16, 5.1, 5.5
    def fil_r(y):
        if y < Y1: return 0.292 + 0.02*(y - Y0)/(Y1 - Y0)
        if y < 3.8: t = (y - Y1)/(3.8 - Y1); return 0.312 - 0.112*(t*t*(3 - 2*t))
        if y < Y2: return 0.2
        t = (y - Y2)/(Y3 - Y2); return 0.2 - 0.08*t
    TW = 2*math.pi*0.9
    def fil_a(q, y): return math.pi/4 + math.pi/2*q + (0.0 if y < Y1 else TW*(y - Y1)/(Y3 - Y1))
    for q in range(4):
        pts = []; y = Y0
        while y < Y3 + 1e-6:
            a = fil_a(q, y); r = fil_r(y); pts.append((C.x + r*math.cos(a), y, C.z + r*math.sin(a))); y += 0.025
        _rmf_sweep(kS, "S4Trim", pts, 0.0115, 6)
    for (yr, R) in ((4.25, 0.345), (4.9, 0.339)):
        _sp_torus(kS, "S4Trim", (C.x, yr, C.z), (0, 1, 0), R, 0.0165, 72, 8)
        for i in range(7):
            ro = R - 0.021 - 0.0135*i; yy = yr + 0.0007*(i % 2)
            revolve(fF, "FX_Rainbow%d" % i, [(ro - 0.011, yy - 0.0024), (ro, yy - 0.0024), (ro, yy + 0.0024), (ro - 0.011, yy + 0.0024)], (C.x, 0.0, C.z), (0, 1, 0), 72)
        for q in range(4):
            a = fil_a(q, yr) + math.pi/4; o = Vector((math.cos(a), 0, math.sin(a)))
            _rmf_sweep(kF, "S4Trim", [tuple(C + UP*yr + o*0.07), tuple(C + UP*yr + o*(R + 0.004))], 0.0055, 6)
    _sp_lathe(kS, "S4Trim", [(0.0, 5.4), (0.1, 5.42), (0.152, 5.47), (0.125, 5.525), (0.0, 5.545)], C, 32)
    for q in range(6):                                                                       # 해를 받치는 작은 연꽃 (아래 큰 연꽃의 메아리)
        pt = _SpPetal(math.radians(30 + 60*q), 0.035, 0.36, 0.15, 22, 62, 0.04, 5.46, 0.022)
        _sp_petal(k, kS, pt, "S4PetalHi", "S4Petal", "S4Trim", 0.0045, 16, 8)
    for q in range(6):
        pt = _SpPetal(math.radians(60*q), 0.03, 0.3, 0.1, 40, 75, 0.03, 5.5, 0.018)
        _sp_petal(k, kS, pt, "EvoTint", "EvoTint", None, 0.0, 12, 6)
    _blob(fS, "FX_SunCore", tuple(SP_SUN), (SP_SUN_R, SP_SUN_R, SP_SUN_R), None, 3)

    for acc in (kS, kF, fS, fF): acc.flush()

    # ══ 몸체 · 연출 부품 ══
    body = replace_object("SMN_" + key, col, k, mats, location)
    for (a_, b_) in SP_SM.get(id(k), []):
        for i in range(a_, b_): body.data.polygons[i].use_smooth = True
    orient_parts(body)
    wi = [m_.name for m_ in body.data.materials]
    smc = {i for i, n in enumerate(wi) if n in ("EVO_S4Wall", "EVO_S4Deck", "EVO_S4Trim", "EVO_MoonRock", "EVO_Lilac", "EVO_Tint_" + key,
                                                 "EVO_S4Petal", "EVO_S4PetalHi", "EVO_NightLeaf", "EVO_NightLeaf2")}
    for p in body.data.polygons:
        if p.material_index in smc and abs(p.normal.z) < 0.97: p.use_smooth = True
    body.data.update()
    e = part_object("Emblem_Fx_" + key[4:], col, fx, [bpy.data.materials[n] for n in fx.mats], body, (0, 0, 0))
    for (a_, b_) in SP_SM.get(id(fx), []):
        for i in range(a_, b_): e.data.polygons[i].use_smooth = True
    orient_parts(e)
    twinkle_phase(e, seed + 30)

    # ══ 해를 도는 작은 행성 = 도는 부품 (고리 + 행성 한 덩어리, 원점 = 해 가운데) ══
    ok = Kit(["S4Trim", "S4Petal"])
    nrm = Vector((0.0, math.cos(math.radians(28)), math.sin(math.radians(28))))
    _sp_torus(ok, "S4Trim", (0, 0, 0), tuple(nrm), 0.386, 0.006, 96, 8, u_hint=(1, 0, 0))
    _blob(ok, "S4Petal", (0.386, 0.0, 0.0), (0.026, 0.026, 0.026), None, 2)
    orb = _ty_part("SpinOrbit_StellarPrism", col, ok, pal, {}, body, tuple(SP_SUN), ("EVO_S4Trim", "EVO_S4Petal"))
    for p in orb.data.polygons: p.use_smooth = True

    # ══ 동물: 연못 백조 둘 · 별꽃 밭 토끼 둘 · 숲 빈터 사슴 가족 ══
    critter_mat(); cs = CritterSet(col, pal, body, "Critter_StellarPrism")
    for (r, adeg, fa) in SWANS:
        a = math.radians(adeg); pos = P(r, a, WT - 0.003); fw = math.radians(adeg + fa + 90)
        cs.add("Swan", lambda ck, p0, f_, s_: cr_duck(ck, p0, f_, s_, kind="swan"), pos, 0.06, (math.cos(fw), 0, math.sin(fw)), 1.35)
    for (u, v, ang) in ((0.235, -0.45, 0.6), (0.24, 0.5, 2.4)):
        p, n = BIG["front"].top(u, v)
        cs.add("Bunny", cr_bunny, Vector((p.x, p.y - 0.002, p.z)), 0.035, (math.cos(ang), 0, math.sin(ang)), 1.1)
    for (u, v, ang, s_, kind) in ((0.31, -0.12, 0.4, 1.0, "Deer"), (0.33, 0.12, 2.0, 0.7, "Fawn")):
        p, n = BIG["back"].top(u, v)
        cs.add(kind, cr_deer, Vector((p.x, p.y - 0.003, p.z)), 0.05, (math.cos(ang), 0, math.sin(ang)), s_)
    print("동물 겹침", cs.prefix, cr_check(cs.objs))
    return body


# ───────── 검사 ─────────
def sp_check(body):
    """삼각형 수 · 칸 밖 꼭짓점 · 열린 / 비다양체 가장자리 (몸체 · 부품마다)."""
    from mathutils import Matrix as _M
    objs = [body] + [c for c in body.children_recursive if c.type == 'MESH']
    tris = 0; out = []; bad = []
    inv = body.matrix_world.inverted()
    for o in objs:
        me = o.data; tris += sum(len(p.vertices) - 2 for p in me.polygons)
        M = inv @ o.matrix_world
        worst = 0.0; worst_p = None
        for v in me.vertices:
            b = M @ v.co; u = Vector((-b.x, b.z, -b.y))                                  # Blender → Unity (U2B 거꾸로)
            ci = (round(u.x), round(u.y), round(u.z))
            ex = 0.0
            if ci not in SP_CELLS: ex = 1.0
            else:
                for ax in range(3):
                    off = u[ax] - ci[ax]
                    for sg in (-1, 1):
                        if off*sg > 0.42:
                            nb = list(ci); nb[ax] += sg
                            if tuple(nb) not in SP_CELLS: ex = max(ex, off*sg - 0.42)
            if ex > worst: worst, worst_p = ex, u
        if worst > 1e-4: out.append((o.name, round(worst, 4), tuple(round(x, 3) for x in worst_p)))
        bm = bmesh.new(); bm.from_mesh(me)
        op = sum(1 for e in bm.edges if len(e.link_faces) == 1); nm = sum(1 for e in bm.edges if len(e.link_faces) > 2)
        bm.free()
        if op or nm: bad.append((o.name, op, nm))
    return {"tris": tris, "out_of_cells": out, "open_nonmanifold": bad}
