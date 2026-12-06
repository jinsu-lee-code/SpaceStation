# 항성 프리즘 내부 시안 1 (2026-12-05) — 외형 × 8 (1칸 = 8 m), 배치 = 사용자 확인 평면도 · 단면도.
# Blender 좌표 (x = Unity x, y = Unity z, z = 위). 원점 = 칸 (0,0,0) 가운데, 모듈 가운데 = (16, 16). 높이 = 외형 y × 8 + 0.78 (F = −1.3, 통신기지처럼 언덕 전체를 올림).
# blender -b --factory-startup -P sp4_concept.py -- <출력 폴더>
import bpy, bmesh, math, random, sys
from mathutils import Vector, Matrix

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "C:/tmp"
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
S = 8.0; LIFT = 0.78; F = -1.3; CX, CY = 16.0, 16.0
def H(ey): return ey * S + LIFT                       # 외형 높이 → 내부 높이
rnd = random.Random(7)

MATS = {}
def mat(name, col, rough=0.45, metal=0.0, emit=None, es=0.0, alpha=1.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    bs = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    bs.inputs['Base Color'].default_value = (*col, 1); bs.inputs['Roughness'].default_value = rough; bs.inputs['Metallic'].default_value = metal
    if emit: bs.inputs['Emission Color'].default_value = (*emit, 1); bs.inputs['Emission Strength'].default_value = es
    if alpha < 1:
        bs.inputs['Alpha'].default_value = alpha
        try: m.surface_render_method = 'BLENDED'
        except Exception: pass
    MATS[name] = m; return m
mat("Wall", (0.15, 0.14, 0.44), 0.3, 0.3); mat("PetalIn", (0.27, 0.25, 0.66), 0.3, 0.25); mat("Petal", (0.38, 0.38, 0.9), 0.32, 0.25)
mat("PetalHi", (0.64, 0.68, 1.0), 0.3, 0.2); mat("Deck", (0.24, 0.2, 0.44), 0.3, 0.25); mat("Low", (0.06, 0.05, 0.14), 0.35, 0.3)
mat("Trim", (0.84, 0.88, 0.98), 0.28, 0.45); mat("Lawn", (0.05, 0.13, 0.2), 0.85); mat("PetalLawn", (0.07, 0.17, 0.24), 0.85)
mat("Water", (0.02, 0.03, 0.1), 0.35, 0.0, (0.12, 0.1, 0.4), 0.5); mat("Glow", (1, 0.85, 0.55), 0.3, 0.0, (1.0, 0.78, 0.4), 6.0)
mat("GlowW", (1, 1, 1), 0.3, 0.0, (0.85, 0.92, 1.0), 6.0); mat("GlowP", (0.8, 0.5, 1.0), 0.3, 0.0, (0.7, 0.45, 1.0), 5.0)
mat("Prism", (0.86, 0.96, 1.0), 0.02, 0.0, (0.75, 0.9, 1.0), 0.5, 0.3); mat("Sun", (1, 0.85, 0.5), 0.3, 0.0, (1.0, 0.78, 0.4), 30.0)
mat("Leaf", (0.07, 0.24, 0.27), 0.7); mat("Leaf2", (0.13, 0.36, 0.42), 0.7); mat("Lilac", (0.8, 0.73, 0.97), 0.45); mat("Trunk", (0.25, 0.16, 0.09), 0.7)
mat("Hedge", (0.06, 0.21, 0.2), 0.8); mat("House", (0.74, 0.72, 0.96), 0.4); mat("Moon", (0.88, 0.92, 1.0), 0.5); mat("Lily", (0.09, 0.27, 0.29), 0.6)
mat("Person", (0.95, 0.4, 0.55), 0.5); mat("Membrane", (0.55, 0.5, 1.0), 0.2, 0.0, (0.42, 0.32, 0.95), 1.1, 0.2); mat("MembraneHi", (0.8, 0.82, 1.0), 0.2, 0.0, (0.6, 0.58, 1.0), 0.9, 0.15); mat("Cloud", (0.75, 0.78, 0.95), 0.9, 0.0, (0.4, 0.45, 0.8), 0.3)
for i, c in enumerate([(1, 0.22, 0.22), (1, 0.58, 0.12), (1, 0.94, 0.22), (0.3, 1, 0.38), (0.25, 0.62, 1), (0.42, 0.32, 1), (0.82, 0.38, 1)]): mat("Rb%d" % i, c, 0.3, 0.0, c, 2.4)
COL = bpy.data.collections.new("SP4"); bpy.context.scene.collection.children.link(COL)

def add(bm, m, name="p", smooth=True):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); COL.objects.link(o); me.materials.append(MATS[m])
    if smooth:
        for p in me.polygons: p.use_smooth = True
    return o
def lathe(prof, m, c, n=48, smooth=True):
    bm = bmesh.new(); rows = []
    for (r, z) in prof:
        rows.append([bm.verts.new((c[0], c[1], c[2] + z))] if r <= 1e-6 else [bm.verts.new((c[0] + r*math.cos(2*math.pi*i/n), c[1] + r*math.sin(2*math.pi*i/n), c[2] + z)) for i in range(n)])
    for A, B in zip(rows, rows[1:]):
        for i in range(n):
            j = (i + 1) % n
            if len(A) == 1 and len(B) > 1: bm.faces.new((A[0], B[j], B[i]))
            elif len(B) == 1 and len(A) > 1: bm.faces.new((A[i], A[j], B[0]))
            elif len(A) > 1: bm.faces.new((A[i], A[j], B[j], B[i]))
    if len(rows[0]) > 1: bm.faces.new(list(reversed(rows[0])))
    if len(rows[-1]) > 1: bm.faces.new(rows[-1])
    return add(bm, m, "lathe", smooth)
def cyl(c, r, z0, z1, m, n=24): return lathe([(0, z0), (r, z0), (r, z1), (0, z1)], m, (c[0], c[1], 0), n, False)
def box(c, s, m, rz=0.0):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0); bmesh.ops.scale(bm, vec=Vector(s), verts=bm.verts)
    bmesh.ops.rotate(bm, verts=bm.verts, matrix=Matrix.Rotation(rz, 3, 'Z')); bmesh.ops.translate(bm, vec=Vector(c), verts=bm.verts); return add(bm, m, "box", False)
def sphere(c, r, m, sc=(1, 1, 1), seg=24):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=seg//2, radius=r)
    for v in bm.verts: v.co = Vector((v.co.x*sc[0] + c[0], v.co.y*sc[1] + c[1], v.co.z*sc[2] + c[2]))
    return add(bm, m, "sph")
def tube(pts, r, m, segs=8):
    bm = bmesh.new(); P = [Vector(p) for p in pts]; rings = []
    for i, p in enumerate(P):
        t = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized(); a = t.cross(Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))).normalized(); b = t.cross(a)
        rings.append([bm.verts.new(p + (a*math.cos(2*math.pi*j/segs) + b*math.sin(2*math.pi*j/segs))*r) for j in range(segs)])
    for A, B in zip(rings, rings[1:]):
        for j in range(segs): bm.faces.new((A[j], A[(j + 1) % segs], B[(j + 1) % segs], B[j]))
    bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1]); return add(bm, m, "tube")
def bipyr(c, d, r, up, down, m, sides=6):
    d = Vector(d).normalized(); a = d.cross(Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))).normalized(); b = d.cross(a)
    bm = bmesh.new(); top = bm.verts.new(Vector(c) + d*up); bot = bm.verts.new(Vector(c) - d*down)
    rg = [bm.verts.new(Vector(c) + (a*math.cos(2*math.pi*j/sides) + b*math.sin(2*math.pi*j/sides))*r) for j in range(sides)]
    for j in range(sides):
        jj = (j + 1) % sides; bm.faces.new((top, rg[j], rg[jj])); bm.faces.new((bot, rg[jj], rg[j]))
    return add(bm, m, "crystal", False)
def person(x, y, z, yaw=0.0):
    cyl((x, y), 0.25, z, z + 1.35, "Person", 12); sphere((x, y, z + 1.55), 0.2, "Person")

# ── 외형 꽃잎 식 그대로 (외형 좌표 → 내부) ──
def petal_fn(a, r0, L, W, t0, t1, curl, y0):
    d = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-math.sin(a), math.cos(a), 0)); t0 = math.radians(t0); t1 = math.radians(t1)
    def width(u): return max(0.003, W*(max(0.0, math.sin(math.pi*min(u*1.05, 1.0)))**0.75)*(1 - 0.15*u))
    def P(u, v):
        w = width(u); t = t0 + (t1 - t0)*u; Lu = L*u
        e = d*(r0 + Lu*math.cos(t)) + side*(v*w) - d*(curl*0.6*v*v); ey = y0 + Lu*math.sin(t) + curl*v*v
        return Vector((CX + e.x*S, CY + e.y*S, H(ey)))
    return P
def petal_solid(P, top, bot, thick, NU=26, NV=14):
    bm = bmesh.new(); T, B = {}, {}
    def N(u, v):
        e = 1e-3; du = P(min(u + e, 1), v) - P(max(u - e, 0), v); dv = P(u, min(v + e, 1)) - P(u, max(v - e, -1)); n = dv.cross(du)
        return n.normalized() if n.length > 1e-9 else Vector((0, 0, 1))
    for i in range(NU + 1):
        for j in range(NV + 1):
            u, v = i/NU, -1 + 2*j/NV; p = P(u, v)
            if j in (0, NV): T[i, j] = B[i, j] = bm.verts.new(p)
            else:
                h = thick*math.sqrt(1 - v*v)*(1 - 0.5*u)/2 + 0.01; n = N(u, v); T[i, j] = bm.verts.new(p + n*h); B[i, j] = bm.verts.new(p - n*h)
    tf = []
    for i in range(NU):
        for j in range(NV):
            tf.append(bm.faces.new((T[i, j], T[i + 1, j], T[i + 1, j + 1], T[i, j + 1]))); bm.faces.new((B[i, j + 1], B[i + 1, j + 1], B[i + 1, j], B[i, j]))
    for i in (0, NU):
        loop = [T[i, j] for j in range(NV + 1)] + [B[i, j] for j in range(NV - 1, 0, -1)]; bm.faces.new(loop if i == NU else list(reversed(loop)))
    for f in bm.faces: f.material_index = 1
    for f in tf: f.material_index = 0
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("petal"); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new("petal", me); COL.objects.link(o)
    me.materials.append(MATS[top]); me.materials.append(MATS[bot])
    for p in me.polygons: p.use_smooth = True
    tube([P(i/NU, -1.0) for i in range(NU + 1)], 0.09, "Trim"); tube([P(i/NU, 1.0) for i in range(NU + 1)], 0.09, "Trim")
    return P
def light_petal(P, m, rib_r=0.07, NU=26, NV=12):
    """빛 꽃잎 (사용자 2026-12-05): 은빛 테 + 갈비살 (가운데 · 양쪽 둘) + 옅은 성운빛 막 (양면 한 장)."""
    bm = bmesh.new(); rows = [[bm.verts.new(P(i/NU, -1 + 2*j/NV)) for j in range(NV + 1)] for i in range(NU + 1)]
    for A, B in zip(rows, rows[1:]):
        for j in range(NV): bm.faces.new((A[j], A[j + 1], B[j + 1], B[j]))
    me = bpy.data.meshes.new("membrane"); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new("membrane", me); COL.objects.link(o); me.materials.append(MATS[m])
    for p in me.polygons: p.use_smooth = True
    for v in (-1.0, 1.0): tube([P(i/NU, v) for i in range(NU + 1)], 0.08, "Trim")
    tube([P(i/NU, 0.0) for i in range(int(NU*0.96) + 1)], rib_r, "Trim")                     # 가운데 잎맥 하나 (새장처럼 보이지 않게)
def on_top(P, u, v, thick):
    p = P(u, v); e = 1e-3; du = P(min(u + e, 1), v) - P(max(u - e, 0), v); dv = P(u, min(v + e, 1)) - P(u, max(v - e, -1)); n = dv.cross(du).normalized()
    return p + n*(thick*math.sqrt(max(0, 1 - v*v))*(1 - 0.5*u)/2 + 0.01)

# ══ 바닥층: 받침 잔디 · 은하수 연못 · 등탑 ══
def rrect(h, r, n=10):
    pts = []
    for (sx, sy, a0) in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        for i in range(n + 1):
            t = math.radians(a0 + 90*i/n); pts.append((CX + sx*(h - r) + r*math.cos(t), CY + sy*(h - r) + r*math.sin(t)))
    return pts
def slab(pts, z0, z1, m):
    bm = bmesh.new(); a = [bm.verts.new((x, y, z0)) for x, y in pts]; b = [bm.verts.new((x, y, z1)) for x, y in pts]
    bm.faces.new(list(reversed(a))); bm.faces.new(b)
    for i in range(len(pts)): j = (i + 1) % len(pts); bm.faces.new((a[i], a[j], b[j], b[i]))
    return add(bm, m, "slab", False)
WATER = F - 0.25
lawn_out = rrect(19.36, 4.8)
# 잔디 = 받침 윤곽 − 연못 구멍 (고리판)
def ring_slab(outer, r_in, z0, z1, m, n=128):
    bm = bmesh.new(); inner = [(CX + r_in*math.cos(2*math.pi*i/n), CY + r_in*math.sin(2*math.pi*i/n)) for i in range(n)]
    # 바깥 윤곽을 같은 수의 각으로 다시 뽑음
    def outer_at(a):
        best = None
        for k in range(len(outer)):
            x, y = outer[k]
            ang = math.atan2(y - CY, x - CX)
            dd = abs(math.atan2(math.sin(ang - a), math.cos(ang - a)))
            if best is None or dd < best[0]: best = (dd, (x, y))
        return best[1]
    out = [outer_at(2*math.pi*i/n) for i in range(n)]
    ob = [bm.verts.new((x, y, z0)) for x, y in out]; ot = [bm.verts.new((x, y, z1)) for x, y in out]
    ib = [bm.verts.new((x, y, z0)) for x, y in inner]; it = [bm.verts.new((x, y, z1)) for x, y in inner]
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((ot[i], ot[j], it[j], it[i])); bm.faces.new((ob[j], ob[i], ib[i], ib[j])); bm.faces.new((ob[i], ob[j], ot[j], ot[i])); bm.faces.new((it[i], it[j], ib[j], ib[i]))
    return add(bm, m, "ring", False)
ring_slab(lawn_out, 17.9, F - 0.6, F, "Lawn")
lathe([(0, WATER - 0.6), (17.95, WATER - 0.6), (17.95, WATER), (0, WATER)], "Water", (CX, CY, 0), 128, False)
lathe([(17.85, F - 0.6), (18.2, F - 0.6), (18.2, F + 0.18), (17.85, F + 0.18)], "Trim", (CX, CY, 0), 128, False)    # 물가 테 (낮은 턱)
for _ in range(60):                                                                                                   # 연잎 · 핀 연꽃
    a = rnd.uniform(0, 2*math.pi); r = rnd.uniform(9.2, 17.0)
    if any(abs(math.atan2(math.sin(a - b), math.cos(a - b))) < 0.2 for b in (math.pi/4, 3*math.pi/4, -math.pi/4, -3*math.pi/4)): continue
    if 12.8 < r < 15.2: continue                                                                                     # 배 길 비움
    x, y = CX + r*math.cos(a), CY + r*math.sin(a); s = rnd.uniform(0.45, 0.9)
    cyl((x, y), s, WATER - 0.02, WATER + 0.03, "Lily", 20)
    if rnd.random() < 0.35:
        for q in range(6):
            aa = q*math.pi/3; bipyr((x + 0.12*math.cos(aa), y + 0.12*math.sin(aa), WATER + 0.25), (0.6*math.cos(aa), 0.6*math.sin(aa), 0.8), 0.1, 0.35, 0.05, "PetalHi", 4)
        sphere((x, y, WATER + 0.12), 0.1, "Glow")
for (sx, sy) in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
    bx, by = CX + sx*16.2, CY + sy*16.2
    lathe([(0, 0), (0.5, 0), (0.5, 0.18), (0.25, 0.35), (0.16, 3.1), (0.26, 3.25), (0, 3.35)], "Trim", (bx, by, F), 20)
    bipyr((bx, by, F + 3.7), (0, 0, 1), 0.28, 0.45, 0.45, "GlowW", 5)
for _ in range(220):                                                                                                  # 은빛 풀 · 달맞이꽃
    x, y = rnd.uniform(CX - 19, CX + 19), rnd.uniform(CY - 19, CY + 19)
    if math.hypot(x - CX, y - CY) < 18.5: continue
    bipyr((x, y, F + 0.2), (rnd.uniform(-0.2, 0.2), rnd.uniform(-0.2, 0.2), 1), 0.05, 0.35, 0.2, "Moon" if rnd.random() < 0.5 else "Leaf2", 3)

# ══ 연꽃 홀: 북 · 바닥 · 다리 넷 (물가 → 홀, 완만한 아치) · 선착장 ══
HALL = H(0.1)
lathe([(0, F - 0.6), (8.4, F - 0.6), (8.4, HALL - 0.05), (8.6, HALL - 0.05), (8.6, HALL + 0.15), (0, HALL + 0.15)], "Wall", (CX, CY, 0), 96, False)
lathe([(8.55, HALL + 0.1), (8.75, HALL + 0.1), (8.75, HALL + 0.25), (8.55, HALL + 0.25)], "Trim", (CX, CY, 0), 96, False)
for q in range(8):                                                                                                    # 북 아치 창 (연못 쪽)
    a = math.radians(22.5 + 45*q); c = Vector((CX + 8.43*math.cos(a), CY + 8.43*math.sin(a)))
    box((c.x, c.y, (WATER + HALL)/2 + 0.2), (0.12, 1.0, 1.3), "Glow", a)
for q in range(4):
    a = math.radians(45 + 90*q); d = Vector((math.cos(a), math.sin(a), 0)); sd = Vector((-d.y, d.x, 0))
    pts = []
    for i in range(25):
        t = i/24; r = 8.4 + (18.3 - 8.4)*t; z = HALL + (F - HALL)*t*t*0.0 + (F - HALL)*t + 0.3*math.sin(math.pi*t)
        pts.append(Vector((CX, CY, 0)) + d*r + Vector((0, 0, z)))
    bm = bmesh.new(); rows = []
    for p in pts: rows.append([bm.verts.new(p + sd*s*1.4 + Vector((0, 0, h))) for (s, h) in ((-1, -0.25), (1, -0.25), (1, 0.0), (-1, 0.0))])
    for A, B in zip(rows, rows[1:]):
        for j in range(4): bm.faces.new((A[j], A[(j + 1) % 4], B[(j + 1) % 4], B[j]))
    bm.faces.new(list(reversed(rows[0]))); bm.faces.new(rows[-1]); add(bm, "Deck", "bridge", False)
    for s in (-1, 1): tube([p + sd*s*1.35 + Vector((0, 0, 1.05)) for p in pts], 0.05, "Trim")
dock = Vector((CX + 16.6*math.cos(math.radians(-135)), CY + 16.6*math.sin(math.radians(-135)), WATER + 0.25))
box(tuple(dock), (3.0, 1.6, 0.2), "Deck", math.radians(-135 + 90))
for q in range(2):                                                                                                    # 연꽃잎 배 둘
    a = math.radians(-128 - 9*q); c = Vector((CX + 14*math.cos(a), CY + 14*math.sin(a), WATER))
    lathe([(0, 0.05), (0.9, 0.1), (1.25, 0.45), (1.15, 0.5), (0.85, 0.2), (0, 0.18)], "Lily", tuple(c), 24)
    for k in range(8):
        aa = k*math.pi/4; bipyr((c.x + 0.95*math.cos(aa), c.y + 0.95*math.sin(aa), c.z + 0.6), (0.6*math.cos(aa), 0.6*math.sin(aa), 0.7), 0.18, 0.5, 0.15, "PetalHi", 4)

# ══ 꽃잎 (외형 식 × 8): 바깥 넓은 넷 = 정원 · 대각 넷 · 가운데 여덟 · 안 여섯 ══
BIG = {}
for name, a in (("right", 0.0), ("back", math.pi/2), ("left", math.pi), ("front", -math.pi/2)):
    BIG[name] = petal_solid(petal_fn(a, 0.55, 1.86, 0.98, 2, 20, 0.1, 0.11), "PetalLawn", "Wall", 0.06*S)
for q in range(4): light_petal(petal_fn(math.radians(45 + 90*q), 0.6, 2.3, 0.9, 20, 55, 0.22, 0.1), "Membrane")
for q in range(8): light_petal(petal_fn(math.radians(22.5 + 45*q), 0.4, 2.05, 0.55, 38, 70, 0.12, 0.1), "MembraneHi", 0.045)
for q in range(6): light_petal(petal_fn(math.radians(15 + 60*q), 0.22, 1.85, 0.42, 55, 80, 0.07, 0.25), "MembraneHi", 0.04)
# 씨방 (가운데) + 금빛 씨앗 등 + 퍼즐 대
lathe([(0, HALL), (3.75, HALL), (3.8, HALL + 1.1), (3.4, HALL + 2.3), (2.7, HALL + 3.4), (1.5, HALL + 4.1), (0, H(0.632))], "Deck", (CX, CY, 0), 64)
for (n, r) in ((7, 0.8), (13, 1.64), (19, 2.4)):
    for q in range(n):
        a = 2*math.pi*q/n; rr = r; zz = HALL + 4.1 - (rr/3.8)*2.0 + 0.1
        sphere((CX + rr*math.cos(a), CY + rr*math.sin(a), zz + 0.15), 0.16, "Glow", (1, 1, 0.7), 12)
box((CX - 4.6, CY - 4.6, HALL + 0.55), (1.6, 1.0, 1.1), "Trim", math.radians(45))                                  # 프리즘 빛길 퍼즐 대
box((CX - 4.6, CY - 4.6, HALL + 1.15), (1.4, 0.8, 0.08), "GlowP", math.radians(45))
person(CX - 5.6, CY - 5.0, HALL + 0.15); person(CX + 6.0, CY - 2.0, HALL + 0.15)

# ══ 정원 넷 (내부 크기) ══
def garden_items():
    P = BIG["front"]                                                                                                  # 별꽃 밭 + 빛 모으는 접시 꽃
    for u in (0.32, 0.38, 0.44, 0.5, 0.56):
        for k in range(9):
            v = -0.62 + 0.155*k; p = on_top(P, u, v, 0.06*S)
            cyl((p.x, p.y), 0.04, p.z - 0.1, p.z + 0.7, "Leaf", 6); bipyr((p.x, p.y, p.z + 0.78), (0, 0, 1), 0.22, 0.05, 0.05, "GlowW", 5)
    P = BIG["left"]                                                                                                   # 궤도 도시: 물길 · 집
    pts = [on_top(P, 0.2 + 0.45*i/20, 0.0, 0.06*S) + Vector((0, 0, 0.05)) for i in range(21)]
    tube(pts, 0.5, "Water", 10)
    for u in (0.3, 0.42, 0.54):
        for v in (-0.55, -0.3, 0.3, 0.55):
            p = on_top(P, u, v, 0.06*S); h = 3.0 + 1.2*((int(u*10) + int(v*10)) % 3)
            box((p.x, p.y, p.z + h/2 - 0.3), (2.6, 2.4, h), "House"); lathe([(0, 0), (2.2, 0), (0, 1.8)], "Wall", (p.x, p.y, p.z + h - 0.3), 4)
            box((p.x + 1.32, p.y, p.z + h*0.6), (0.05, 0.5, 0.7), "Glow")
    P = BIG["back"]                                                                                                   # 밤 숲 · 구름 · 달무지개
    for u in (0.3, 0.38, 0.46, 0.54):
        for v in (-0.6, -0.3, 0.0, 0.3, 0.6):
            if u > 0.5 and abs(v) < 0.4: continue
            p = on_top(P, u, v + rnd.uniform(-0.05, 0.05), 0.06*S); s = rnd.uniform(0.9, 1.25)
            cyl((p.x, p.y), 0.22*s, p.z - 0.3, p.z + 2.0*s, "Trunk", 8); sphere((p.x, p.y, p.z + 3.0*s), 1.5*s, rnd.choice(["Leaf", "Leaf2", "Lilac"]), (1, 1, 1.2), 16)
    c = on_top(P, 0.62, 0.0, 0.06*S)
    for i in range(7):
        R = 3.6 - 0.16*i; pts = [c + Vector((R*math.cos(math.pi*k/24), 0, R*math.sin(math.pi*k/24))) for k in range(25)]
        tube(pts, 0.07, "Rb%d" % i, 6)
    for (dx, dz, r) in ((0, 0, 1.4), (1.3, -0.2, 1.0), (-1.3, -0.1, 1.05)): sphere((c.x + dx, c.y, c.z + 5.2 + dz), r, "Cloud", (1.2, 1, 0.6))
    P = BIG["right"]                                                                                                  # 생울타리 미로 · 보랏빛 길 · 수정 뇌
    for u, g in zip((0.28, 0.36, 0.44, 0.52), (-0.3, 0.25, -0.1, 0.35)):
        for (v0, v1) in ((-0.72, g - 0.11), (g + 0.11, 0.72)):
            pts = [on_top(P, u, v0 + (v1 - v0)*k/10, 0.06*S) + Vector((0, 0, 1.0)) for k in range(11)]
            tube(pts, 0.7, "Hedge", 6)
    p = on_top(P, 0.64, 0.0, 0.06*S); cyl((p.x, p.y), 0.6, p.z - 0.2, p.z + 1.0, "Trim"); bipyr((p.x, p.y, p.z + 2.3), (0, 0, 1), 0.7, 1.3, 1.0, "Prism", 6); sphere((p.x, p.y, p.z + 2.3), 0.35, "GlowP")
garden_items()
# 정원 끝 빛 장치 (체험 ① — 수정 렌즈 받침)
for name, P in BIG.items():
    p = on_top(P, 0.86, 0.0, 0.06*S)
    lathe([(0, 0), (0.9, 0), (0.9, 0.3), (0.45, 0.5), (0.35, 2.0), (0.7, 2.3), (0, 2.35)], "Trim", (p.x, p.y, p.z - 0.15), 24)
    bipyr((p.x, p.y, p.z + 3.0), (0, 0, 1), 0.45, 0.9, 0.6, "Glow", 6)
person(*(on_top(BIG["front"], 0.4, -0.2, 0.06*S)), 0); person(*(on_top(BIG["left"], 0.36, 0.0, 0.06*S) + Vector((0, 1.2, 0))), 0)

# ══ 프리즘 수정 · 십자 팔 · 첨탑 (승강기 유리관) · 꽃받침 전망대 · 해 ══
bipyr((CX, CY, H(2.6)), (0, 0, 1), 0.3*S, 0.82*S, 2.15*S, "Prism", 6)
sphere((CX, CY, H(2.56)), 0.6, "Glow")
for q in range(4):
    a = math.pi/2*q; d = Vector((math.cos(a), math.sin(a), math.tan(math.radians(4)))).normalized()
    bipyr((CX + math.cos(a)*0.66*S, CY + math.sin(a)*0.66*S, H(2.95)), d, 0.14*S, 0.72*S, 0.54*S, "Prism", 6)
lathe([(1.15, H(3.1)), (1.2, H(3.1)), (1.2, H(5.27)), (1.15, H(5.27))], "Prism", (CX, CY, 0), 32, False)          # 승강기 유리관 (외형 첨탑 0.1 → 1.2 m)
cyl((CX, CY), 0.9, H(5.0), H(5.0) + 2.4, "Trim", 20)                                                                  # 승강기 칸 (꼭대기에 선 모습)
for q in range(4):
    a = math.pi/4 + math.pi/2*q; pts = []
    for k in range(60):
        t = k/59; zz = H(2.6) + (H(5.25) - H(2.6))*t; r = (0.3 - 0.1*t)*S; aa = a + 2*math.pi*0.9*t; pts.append((CX + r*math.cos(aa), CY + r*math.sin(aa), zz))
    tube(pts, 0.1, "Trim")
for zr in (H(4.25), H(4.9)):
    lathe([(2.62, zr - 0.15), (2.82, zr - 0.15), (2.82, zr + 0.15), (2.62, zr + 0.15)], "Trim", (CX, CY, 0), 64, False)
    for i in range(7): lathe([(2.48 - 0.11*i, zr - 0.02), (2.56 - 0.11*i, zr - 0.02), (2.56 - 0.11*i, zr + 0.02), (2.48 - 0.11*i, zr + 0.02)], "Rb%d" % i, (CX, CY, 0), 64, False)
DECK = H(5.25) + 0.3
lathe([(0, DECK - 0.4), (2.9, DECK - 0.4), (3.0, DECK), (0, DECK)], "Deck", (CX, CY, 0), 48, False)                   # 전망대 바닥 (꽃받침)
for q in range(6):
    a = math.radians(30 + 60*q); P = petal_fn(a, 0.04, 0.36, 0.17, 4, 20, 0.02, 5.25)        # 내부 꽃받침 = 낮게 펼친 난간 높이 (외형 18 → 50°는 전망대를 2.2 m 벽으로 막았음)
    petal_solid(P, "PetalHi", "Petal", 0.024*S, 14, 8)
lathe([(3.0, DECK + 1.05), (3.08, DECK + 1.05), (3.08, DECK + 1.12), (3.0, DECK + 1.12)], "Trim", (CX, CY, 0), 48, False)   # 난간
person(CX + 1.8, CY - 1.0, DECK)
sphere((CX, CY, H(6.0)), 0.4*S, "Sun", (1, 1, 1), 48)

# ══ 렌더 ══
sc = bpy.context.scene
for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
    try: sc.render.engine = eng; break
    except Exception: pass
sc.render.resolution_x, sc.render.resolution_y = 1280, 800
try: sc.eevee.taa_render_samples = 48
except Exception: pass
w = bpy.data.worlds.new("Space"); sc.world = w; w.use_nodes = True
bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND"); bg.inputs[0].default_value = (0.03, 0.035, 0.08, 1); bg.inputs[1].default_value = 1.6
def light(n, e, col, rot):
    l = bpy.data.lights.new(n, "SUN"); l.energy = e; l.color = col; o = bpy.data.objects.new(n, l); sc.collection.objects.link(o); o.rotation_euler = rot
light("Key", 2.6, (1.0, 0.9, 0.78), (math.radians(40), 0, math.radians(200))); light("Fill", 0.9, (0.6, 0.7, 1.0), (math.radians(60), 0, math.radians(20)))
pl = bpy.data.lights.new("SunLight", "POINT"); pl.energy = 250000; pl.color = (1.0, 0.82, 0.55); po = bpy.data.objects.new("SunLight", pl); sc.collection.objects.link(po); po.location = (CX, CY, H(6.0))
cam = bpy.data.cameras.new("Cam"); co = bpy.data.objects.new("Cam", cam); sc.collection.objects.link(co); sc.camera = co
def shoot(name, eye, target, lens=24):
    cam.lens = lens; co.location = Vector(eye); co.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = OUT + "/" + name; bpy.ops.render.render(write_still=True)
E = 1.6
shoot("c1_shore.png", (CX - 13, CY - 16.5, F + E), (CX, CY, H(1.2)), 20)                                             # 앞 왼쪽 물가에서 연꽃 · 다리
shoot("c2_bridge.png", (CX - 9.5, CY - 9.5, HALL - 0.6 + E), (CX, CY, H(2.2)), 18)                                   # 다리 끝에서 홀 · 수정
shoot("c3_hall_up.png", (CX - 5.2, CY - 5.2, HALL + 0.15 + E), (CX - 1.0, CY - 1.0, H(4.2)), 14)                     # 홀에서 올려다봄
shoot("c4_front_garden.png", tuple(on_top(BIG["front"], 0.3, 0.25, 0.06*S) + Vector((0, 0, E))), (CX, CY, H(2.0)), 20)   # 별꽃 밭에서 수정 쪽
shoot("c5_deck.png", (CX - 1.6, CY - 1.9, DECK + E), (CX - 22, CY - 30, F), 22)                                  # 전망대에서 내려다봄
shoot("c6_boat.png", tuple(dock + Vector((0.6, 0.6, 1.6))), (CX + 14*math.cos(math.radians(-95)), CY + 14*math.sin(math.radians(-95)), WATER + 2.5), 18)
shoot("c0_overview.png", (CX - 46, CY - 52, 38), (CX, CY, H(1.8)), 32)
print("CONCEPT_DONE")
