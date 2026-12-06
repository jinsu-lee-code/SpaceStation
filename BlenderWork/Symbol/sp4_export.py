import bpy, bmesh, io, contextlib, traceback, sys, math, os
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from collections import Counter
# 항성 프리즘 내부 검사 · 내보내기 (2026-12-05, 심우주 통신기지 dsu/ds_export.py 틀):
#   blender -b BlenderWork/Interior_Evo2.blend -P BlenderWork/Symbol/sp4_export.py [-- --export]
#   sp4_builder.py를 텍스트 블록으로 넣고 빌드 → 열린 · 비다양체 · 떠 있는 조각 · 잎 박힘 · 겹침 · 덮개 받침 · 나무 · 칸 밖 · 하늘 밖 · 승강기 통로 · 삼각형 예산
#   → ALLOK면 SM_Interior_EvoStellarPrism.fbx 내보내기 + 다른 방을 지운 사본 BlenderWork/Interior_StellarPrism.blend 저장 (tycoon 전용 — Interior_Evo2.blend는 저장하지 않음)
#   그 뒤: blender -b BlenderWork/Interior_StellarPrism.blend -P BlenderWork/Tools/trim_uv_export.py -- EvoStellarPrism --write
REPO = os.path.abspath(os.path.join(os.path.dirname(bpy.data.filepath), ".."))
OUT = os.path.join(REPO, "SpaceStation", "Assets", "_Project", "Art", "Models", "Interior", "SM_Interior_EvoStellarPrism.fbx").replace("\\", "/")
SAVE = os.path.join(REPO, "BlenderWork", "Interior_StellarPrism.blend")
AIU = os.path.join(REPO, "BlenderWork", "Symbol")
NAME = "INT_EvoStellarPrism_"
src = open(os.path.join(AIU, "sp4_builder.py"), encoding="utf-8").read()
t_ = bpy.data.texts.get("sp4_builder") or bpy.data.texts.new("sp4_builder")
t_.from_string(src); t_.use_fake_user = True
g = {"__name__": "sp4_builder"}
buf = io.StringIO()
ok = True
try:
    with contextlib.redirect_stdout(buf):
        exec(compile(src, "sp4_builder", "exec"), g)
except Exception:
    print(buf.getvalue()[-2000:])
    print(traceback.format_exc()[-3000:])
    ok = False
    raise SystemExit(1)
print("\n".join(l_ for l_ in buf.getvalue().splitlines() if l_.startswith(("SPOT", "EXP", "PLANTS", "CRITTERS", "TRANSIT", "FRONT", "LAWN"))))
objs = sorted((o for o in bpy.data.objects if o.name.startswith(NAME)), key=lambda o: o.name)
for o in objs:
    if not o.name.endswith(("_Shell", "_Sky")):
        g["clean"](o)
tri = {o.name[len(NAME):]: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs}
print("TRIS", sum(tri.values()), tri)
bad = []
for o in objs:
    if o.name.endswith(("_Sky", "_Leaves", "_Fx", "_Water", "_Canal", "_Petals")):   # 잎 · 빛 · 은하수 물 · 빛 꽃잎 막 = 한 장 판 · 겹친 덩어리 (충돌 없음)
        continue
    r = g["check"](o.name)
    if r[1] or r[2] or r[3]:
        bad.append((o.name[len(NAME):], r))
print("CHECKBAD", bad)
for (nm_b, r_b) in bad:
    o_b = bpy.data.objects[NAME + nm_b]
    bm_b = bmesh.new(); bm_b.from_mesh(o_b.data)
    for e_b in bm_b.edges:
        if not e_b.is_manifold and not e_b.is_boundary:
            c_b = (e_b.verts[0].co + e_b.verts[1].co) / 2
            print("NONMAN", nm_b, (round(-c_b.x, 3), round(c_b.z, 3), round(-c_b.y, 3)), len(e_b.link_faces), [o_b.data.materials[f_b.material_index].name for f_b in e_b.link_faces], round(e_b.calc_length(), 4))
            for f_b in e_b.link_faces:
                seen_b, st_b = {f_b.index}, [f_b]
                while st_b and len(seen_b) < 5000:
                    ff_ = st_b.pop()
                    for ed_ in ff_.edges:
                        for f2_ in ed_.link_faces:
                            if f2_.index not in seen_b:
                                seen_b.add(f2_.index); st_b.append(f2_)
                vv_ = [v_.co for i_ in seen_b for v_ in bm_b.faces[i_].verts] if False else None
                bm_b.faces.ensure_lookup_table()
                cs_ = [bm_b.faces[i_].calc_center_median() for i_ in seen_b]
                mn_ = Vector((min(c.x for c in cs_), min(c.y for c in cs_), min(c.z for c in cs_))); mx_ = Vector((max(c.x for c in cs_), max(c.y for c in cs_), max(c.z for c in cs_)))
                print("  ISL", len(seen_b), "min", (round(-mx_.x, 2), round(mn_.z, 2), round(-mx_.y, 2)), "max", (round(-mn_.x, 2), round(mx_.z, 2), round(-mn_.y, 2)), "n", tuple(round(c, 2) for c in f_b.normal))
    bm_b.free()
F_ = g["F"]
U = g["U"]
def in_sky(ux, uy, uz, m=0.0):
    # 하늘 면 안인지 (계단꼴 — 바닥 5 × 5 19.95 · 4층 십자 27.95 · 기둥 51.95)
    if ux < g["EX0"] - m or ux > g["EX1"] + m or uz < g["EZ0"] - m or uz > g["EZ1"] + m:
        return False
    return uy <= max(g["top_at"](ux + dx, uz + dz) for dx in (-m, 0, m) for dz in (-m, 0, m)) + m

# 떠 있는 조각
ISL = []
bpy.context.view_layer.update()
MOVER_NAMES = [nm_ for (_o, nm_, _p) in g["MOVERS"]]
OUT_NAMES = [o.name[len(NAME):] for o in objs if any(k in o.name for k in ("Lift", "Puzzle", "_Arm"))]
for nm in ["Shell", "Low", "Fx", "Soft", "Glass", "Crystal", "Sun"] + MOVER_NAMES + OUT_NAMES:   # 움직이는 조각 (접시 · 손바퀴 · 천체 모형 · 강 위 별)도 몸체에 닿는지 (원점이 옮겨져 있어 월드 좌표로)
    o = bpy.data.objects.get(NAME + nm)
    if o is None:
        continue
    bm = bmesh.new(); bm.from_mesh(o.data); bm.transform(o.matrix_world); bm.verts.ensure_lookup_table()
    seen = set()
    for v in bm.verts:
        if v.index in seen:
            continue
        st = [v]; seen.add(v.index); vs = []
        while st:
            a = st.pop(); vs.append(a)
            for e in a.link_edges:
                b = e.other_vert(a)
                if b.index not in seen:
                    seen.add(b.index); st.append(b)
        xs = [p.co.x for p in vs]; ys = [p.co.y for p in vs]; zs = [p.co.z for p in vs]
        ISL.append([min(xs), max(xs), min(ys), max(ys), min(zs), max(zs), len(vs), nm])
    bm.free()
G = [b[4] <= F_ + 0.03 for b in ISL]
eps = 0.006
changed = True
while changed:
    changed = False
    for i, b in enumerate(ISL):
        if G[i]:
            continue
        for j, c in enumerate(ISL):
            if G[j] and b[0] <= c[1] + eps and c[0] <= b[1] + eps and b[2] <= c[3] + eps and c[2] <= b[3] + eps and b[4] <= c[5] + eps and c[4] <= b[5] + eps:
                G[i] = True; changed = True
                break
fl = [b for i, b in enumerate(ISL) if not G[i]]
print("FLOAT islands", len(ISL), "floating", len(fl))
# 떠 있음 (실제 표면 거리) — 위의 검사는 상자 범위만 겹쳐도 붙었다고 봐서 받침 없는 등받이 · 덧창이 통과했음 (2026-11-12 사용자 지적)
from mathutils.bvhtree import BVHTree as _BVH
def _isles(o):
    bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
    seen = set(); out = []
    for f in bm.faces:
        if f.index in seen:
            continue
        st = [f]; seen.add(f.index); fs = []
        while st:
            a = st.pop(); fs.append(a)
            for e in a.edges:
                for h in e.link_faces:
                    if h.index not in seen:
                        seen.add(h.index); st.append(h)
        vi = sorted({v.index for f_ in fs for v in f_.verts}); m_ = {v: k for k, v in enumerate(vi)}
        vs = [bm.verts[v].co.copy() for v in vi]
        out.append((vs, [[m_[v.index] for v in f_.verts] for f_ in fs]))
    bm.free()
    return out
_I = []
for nm_ in ("Shell", "Low", "Crystal", "Glass", "Soft", "Sun", "Arm0", "Arm1", "Arm2", "Arm3"):
    if (NAME + nm_) not in bpy.data.objects:
        continue
    for vs, fs in _isles(bpy.data.objects[NAME + nm_]):
        lo_ = [min(p[i] for p in vs) for i in range(3)]; hi_ = [max(p[i] for p in vs) for i in range(3)]
        _I.append((vs, fs, lo_, hi_))
_T = {}
def _tree(i):
    if i not in _T:
        _T[i] = _BVH.FromPolygons(_I[i][0], _I[i][1])
    return _T[i]
_G = [d[2][2] <= F_ + 0.03 for d in _I]
_adj = [[] for _ in _I]
_order = sorted(range(len(_I)), key=lambda i: _I[i][2][0])
for ii, i in enumerate(_order):
    a = _I[i]
    for j in _order[ii + 1:]:
        b = _I[j]
        if b[2][0] > a[3][0] + 0.02:
            break
        if not all(a[2][q] <= b[3][q] + 0.02 and b[2][q] <= a[3][q] + 0.02 for q in range(3)):
            continue
        ta_, tb_ = _tree(i), _tree(j)
        if ta_.overlap(tb_) or any((tb_.find_nearest(p, 0.015)[0] is not None) for p in a[0][::max(1, len(a[0]) // 300)]) \
                or any((ta_.find_nearest(p, 0.015)[0] is not None) for p in b[0][::max(1, len(b[0]) // 300)]):   # 삼각형이 맞물리거나 어느 쪽 꼭짓점이든 1.5 cm 안
            _adj[i].append(j); _adj[j].append(i)
_st = [i for i in range(len(_I)) if _G[i]]
while _st:
    i = _st.pop()
    for j in _adj[i]:
        if not _G[j]:
            _G[j] = True; _st.append(j)
fl2 = [(round(-(d[2][0] + d[3][0]) / 2, 2), round((d[2][2] + d[3][2]) / 2, 2), round(-(d[2][1] + d[3][1]) / 2, 2), len(d[0])) for i, d in enumerate(_I) if not _G[i]]
print("FLOAT2 islands (1.5 cm)", len(_I), "floating", len(fl2), fl2[:16])
for b in fl[:20]:
    print("FLOAT", b[7], (round(-(b[0] + b[1]) / 2, 2), round((b[4] + b[5]) / 2, 2), round(-(b[2] + b[3]) / 2, 2)), b[6])

# 잎 · 꽃이 몸체 속
sh = bpy.data.objects[NAME + "Shell"]
bm_s = bmesh.new(); bm_s.from_mesh(sh.data)
tree_s = BVHTree.FromBMesh(bm_s)
def inside(co):
    loc, nrm, idx, dist = tree_s.find_nearest(Vector(co), 1.0)
    if not (loc is not None and dist > 0.004 and (Vector(co) - loc).dot(nrm) < 0.0 and nrm.z < 0.6):
        return False
    h = tree_s.ray_cast(Vector(co) + Vector((0, 0, 0.001)), Vector((0, 0, 1)), 50.0)
    return h[0] is not None and h[1].z > 0.0
def islands_of(o):
    bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table()
    seen = set(); out = []
    for v in bm.verts:
        if v.index in seen:
            continue
        st = [v]; seen.add(v.index); vs = []
        while st:
            a = st.pop(); vs.append(a.co.copy())
            for e in a.link_edges:
                b = e.other_vert(a)
                if b.index not in seen:
                    seen.add(b.index); st.append(b)
        out.append(vs)
    bm.free()
    return out
_LF = _isles(bpy.data.objects[NAME + "Leaves"])          # 면으로 이은 덩어리 (큰 덩어리 = 잎 구름 속 덩어리는 가지 관과 삼각형 교차로 붙음을 봄)
LEAF_ISL = [v_ for v_, f_ in _LF]
clash = []
for vs in LEAF_ISL:
    zmin = min(p.z for p in vs)
    cand = sorted(vs, key=lambda p: -p.z)[:2] + [vs[len(vs) // 2]]
    for p in cand:
        if p.z > zmin + 0.05 and inside(p):
            _n = tree_s.find_nearest(p, 1.0); _mi = sh.data.polygons[_n[2]].material_index if _n[2] is not None else -1
            clash.append((round(-p.x, 2), round(p.z, 2), round(-p.y, 2), len(vs), sh.data.materials[_mi].name if _mi >= 0 else "-"))
            break
print("CLASH leaves-in-solid", len(clash), clash[:40])

# 위를 보는 면 겹침 (0.1 m 격자, 위에서 처음 맞는 위 면 아래 8 mm 안에 나란한 위 면)
bm_z = bmesh.new()
_zo = [bpy.data.objects[NAME + nm_] for nm_ in ["Shell", "Low"] + MOVER_NAMES if (NAME + nm_) in bpy.data.objects]   # 움직이는 조각 (배 앉음판 띠 깜박임을 못 잡았음, 2026-11-16)
for o_z in _zo:
    me_z = o_z.data.copy(); me_z.transform(o_z.matrix_world)
    bm_z.from_mesh(me_z); bpy.data.meshes.remove(me_z)
tree_z = BVHTree.FromBMesh(bm_z)
zf = []
ZFD = []
def _zmat(fi):
    for o_z in _zo:
        n_ = len(o_z.data.polygons)
        if fi < n_:
            pz = o_z.data.polygons[fi]
            return o_z.name[len(NAME):] + ":" + (o_z.data.materials[pz.material_index].name if o_z.data.materials else "-")
        fi -= n_
    return "?"
for i in range(199):                                    # x · z −3.9 ~ 35.7 (5 × 5칸, 0.2 m)
    for k in range(199):
        x, z = -3.9 + 0.2 * i, -3.9 + 0.2 * k
        o_ = Vector(U(x, 55.0, z)); first = None
        for _ in range(40):
            h = tree_z.ray_cast(o_, Vector((0, 0, -1)), 70.0)
            if h[0] is None:
                break
            if h[1].z > 0.7:
                if first is None:
                    first = h[0].z; fn = h[1].copy(); fi_ = h[2]; fnz_ = round(fn.z, 4)
                elif first - h[0].z < 0.008 and fn.dot(h[1]) > 0.996:
                    zf.append((round(x, 1), round(h[0].z, 3), round(z, 1))); ZFD.append((round(x, 2), round(z, 2), round(first, 3), round(h[0].z, 3), _zmat(fi_), _zmat(h[2]), fnz_, round(h[1].z, 4))); break
                else:
                    break
            o_ = h[0] - Vector((0, 0, 1e-4))
print("ZFD", ZFD)
print("ZFIGHT up-faces within 8mm", len(zf), Counter((round(a, 0), round(b, 1), round(c, 0)) for a, b, c in zf).most_common(12))

# 떠 있는 잎 · 꽃 (잎 조각끼리 맞닿으면 한 덩어리 — 덩어리 중 하나라도 몸체 · 덮개 · 물에서 15 cm 안이면 붙음)
bm_a = bmesh.new()
for nm_ in ("Shell", "Low", "Water"):                    # 연잎 = 물 판에 닿음
    bm_a.from_mesh(bpy.data.objects[NAME + nm_].data)
tree_a = BVHTree.FromBMesh(bm_a)
isl = []
for vs in LEAF_ISL:
    lo_ = [min(p_[i] for p_ in vs) - 0.02 for i in range(3)]; hi_ = [max(p_[i] for p_ in vs) + 0.02 for i in range(3)]
    gr = any(tree_a.find_nearest(p_, 0.15)[0] is not None for p_ in vs[::max(1, len(vs) // 30)] + [min(vs, key=lambda q: q.z)])
    isl.append((lo_, hi_, gr, vs[0], len(vs)))
par = list(range(len(isl)))
def find(i):
    while par[i] != i:
        par[i] = par[par[i]]; i = par[i]
    return i
cells = {}
for idx, (lo_, hi_, gr, c0, n0) in enumerate(isl):
    for cx in range(int(lo_[0] // 0.3), int(hi_[0] // 0.3) + 1):
        for cy in range(int(lo_[1] // 0.3), int(hi_[1] // 0.3) + 1):
            for cz in range(int(lo_[2] // 0.3), int(hi_[2] // 0.3) + 1):
                for j in cells.setdefault((cx, cy, cz), []):
                    lj, hj = isl[j][0], isl[j][1]
                    if all(lo_[q] <= hj[q] and lj[q] <= hi_[q] for q in range(3)):
                        a_, b_ = find(idx), find(j)
                        if a_ != b_:
                            par[a_] = b_
                cells[(cx, cy, cz)].append(idx)
grounded = set(find(i) for i, d in enumerate(isl) if d[2])
floating_leaves = [(round(-d[3].x, 2), round(d[3].z, 2), round(-d[3].y, 2), d[4]) for i, d in enumerate(isl) if find(i) not in grounded]
print("FLOAT leaves", len(floating_leaves), floating_leaves[:12])
# 잎 · 꽃 떠 있음 (3 cm) — 15 cm 기준은 바위에서 12 cm 뜬 덩굴이 통과했음 (2026-11-12 사용자 지적)
def _inside_par(p_):
    o_ = Vector(p_); n_ = 0
    for _ in range(30):
        h = tree_a.ray_cast(o_, Vector((0, 0, 1)), 100.0)
        if h[0] is None:
            break
        n_ += 1; o_ = h[0] + Vector((0, 0, 1e-4))
    return n_ % 2 == 1
isl3 = []
for k_, vs in enumerate(LEAF_ISL):
    smp = vs[::max(1, len(vs) // 40)] + [min(vs, key=lambda q: q.z)]
    gr = any(tree_a.find_nearest(p_, 0.03)[0] is not None for p_ in smp) or any(_inside_par(p_) for p_ in smp[:6])   # 3 cm 안이거나 박혀 있음
    if not gr and len(vs) > 60:                                  # 잎 구름 속 덩어리: 꼭짓점 간격 (0.5 m)이 커서 가지 관과 3 cm 안 꼭짓점이 없을 수 있음 → 삼각형 교차
        gr = bool(BVHTree.FromPolygons(vs, _LF[k_][1]).overlap(tree_a))
    isl3.append(gr)
grounded3 = set(find(i) for i, g_ in enumerate(isl3) if g_)
fl3 = [(round(-d[3].x, 2), round(d[3].z, 2), round(-d[3].y, 2), d[4]) for i, d in enumerate(isl) if find(i) not in grounded3]
print("FLOAT3 leaves (3 cm)", len(fl3), fl3[:16])

# 같은 높이 겹침 (몸체 · 덮개를 한 메시로 합쳐 overlap_check.overlaps — 보이는 것 · 다른 재질만)
bm_low = bmesh.new(); bm_low.from_mesh(bpy.data.objects[NAME + "Low"].data)
tree_low = BVHTree.FromBMesh(bm_low)
_tmp_me = bpy.data.meshes.new("SG_CoplanarTmp")
_bmc = bmesh.new()
mats_all = []
for nm_ in ["Shell", "Low"] + MOVER_NAMES:                                   # 움직이는 조각도 (월드 좌표로)
    o_ = bpy.data.objects.get(NAME + nm_)
    if o_ is None:
        continue
    me2 = o_.data.copy(); me2.transform(o_.matrix_world)
    for p_ in me2.polygons:
        p_.material_index += len(mats_all)
    mats_all += [m.name if m else "-" for m in o_.data.materials]
    _bmc.from_mesh(me2)
    bpy.data.meshes.remove(me2)
_bmc.to_mesh(_tmp_me); _bmc.free()
_tmp = bpy.data.objects.new("SG_CoplanarTmp", _tmp_me)
bpy.context.scene.collection.objects.link(_tmp)
_ov = {}
_ocs = bpy.data.texts["overlap_check"].as_string().replace("        return intersect_point_tri_2d(Vector((p[ax[0]], p[ax[1]])), *T)",
    "        q = Vector((p[ax[0]], p[ax[1]]))\n        return any(intersect_point_tri_2d(q, T[0], T[i], T[i + 1]) for i in range(1, len(T) - 1))")   # 네모 · n각형 면도 (부채꼴)
exec(_ocs, _ov)
_hits = _ov["overlaps"]("SG_CoplanarTmp")
def mname(i):
    return mats_all[i] if 0 <= i < len(mats_all) else str(i)
coplanar = []
for (key, a, b, c) in _hits:
    nz = key[2]
    if nz < -0.3:
        continue
    cc = Vector(c)
    if nz > 0.7:
        h = tree_s.ray_cast(cc + Vector((0, 0, 3.0)), Vector((0, 0, -1)), 3.0005)
        hl = tree_low.ray_cast(cc + Vector((0, 0, 3.0)), Vector((0, 0, -1)), 3.0005)
        top = max([x[0].z for x in (h, hl) if x[0] is not None] or [-99])
        if top > cc.z + 0.002:
            continue
    else:
        _q = cc + Vector((key[0], key[1], key[2])) * 0.01
        if inside(_q) or _inside_par(_q):          # 가장 가까운 면이 겹친 면 자신이면 inside가 못 잡음 → 위로 쏜 광선 짝수 판정도 (벽 속에 숨은 창 뒷면 · 문짝 옆면)
            continue
    if mname(a) == mname(b):
        continue
    if nz <= 0.7 and c[2] < F_ - 0.2:
        continue
    coplanar.append((mname(a), mname(b), (round(-c[0], 2), round(c[2], 3), round(-c[1], 2)), "위" if nz > 0.7 else "옆"))
bpy.data.objects.remove(_tmp, do_unlink=True)
print("COPLANAR groups", Counter((h[0], h[1], h[3], round(h[2][1], 1)) for h in coplanar).most_common(14))
print("COPLANAR (다른 재질)", len(coplanar), coplanar[:60])

# 덮개 판이 받침 없이 뜸
unsupported = []
for i in range(199):
    for k in range(199):
        x, z = -3.9 + 0.2 * i, -3.9 + 0.2 * k
        h = tree_low.ray_cast(Vector(U(x, 55.0, z)), Vector((0, 0, -1)), 70.0)
        if h[0] is None or h[1].z < 0.7:
            continue
        hb = tree_low.ray_cast(h[0] + Vector((0, 0, -0.0005)), Vector((0, 0, -1)), 0.5)       # 덮개 조각 두께 (강가 둑 판석 = 밑을 땅까지 내림) + 3 cm 안에 몸체
        th_ = (h[0].z - hb[0].z) if hb[0] is not None else 0.0
        hs = tree_s.ray_cast(h[0] + Vector((0, 0, -0.0005)), Vector((0, 0, -1)), 0.03 + th_)
        if hs[0] is None:
            hs2 = tree_s.ray_cast(h[0] + Vector((0, 0, -0.0005)), Vector((0, 0, -1)), 2.0)
            _mi = bpy.data.objects[NAME + "Low"].data.polygons[h[2]].material_index if h[2] is not None else -1
            unsupported.append((round(x, 1), round(h[0].z, 3), round(z, 1), round(th_, 3), round(h[0].z - hs2[0].z, 3) if hs2[0] is not None else None,
                                bpy.data.objects[NAME + "Low"].data.materials[_mi].name if _mi >= 0 else "-"))
print("LOW unsupported", len(unsupported), unsupported[:12])

# 나무 = 실제 식물 모델 높이별 퍼짐 × 크기
with bpy.data.libraries.load("C:/Users/mbc/Desktop/Unity/SpaceStation/BlenderWork/InteriorProps/plants.blend", link=False) as (_s, _d):
    _d.objects = [n for n in _s.objects if n in ("PlantTree", "PlantPine", "PlantBlossom")]
ENV = {}
for o_ in _d.objects:
    if o_ is None:
        continue
    vs = [o_.matrix_world @ v.co for v in o_.data.vertices]
    top = max(v.z for v in vs)
    bands = [0.0] * 12
    for v in vs:
        b = min(11, max(0, int(v.z / top * 12)))
        bands[b] = max(bands[b], (v.x * v.x + v.y * v.y) ** 0.5)
    ENV[o_.name.replace("Plant", "")] = (top, bands)
PL = g.get("PLANTS_OUT", [])
tree_hits, tree_out, tree_ground, tree_float = [], [], [], []
for (kind, x, y, z, s_) in PL:
    top, bands = ENV[kind]
    for b in range(12):
        hh = (b + 0.5) / 12 * top * s_
        if hh < 0.25:
            continue
        loc = tree_s.find_nearest(Vector(U(x, y + hh, z)), bands[b] * s_ + 0.03)
        if loc[0] is not None and loc[0].z > y + 0.2 and loc[1].z < 0.6:
            tree_hits.append((kind, round(x, 2), round(z, 2), round(hh, 2))); break
    R = max(bands) * s_
    for a in range(16):
        for fr in (0.5, 1.0):
            px, pz = x + R * fr * math.cos(a * math.pi / 8), z + R * fr * math.sin(a * math.pi / 8)
            if not in_sky(px, y + top * s_, pz):
                tree_out.append((kind, round(x, 2), round(z, 2))); break
        else:
            continue
        break
    hit = None
    for b in range(12):
        if bands[b] < 0.2:
            continue
        hh = (b + 0.5) / 12 * top * s_; Rb = bands[b] * s_
        for fr in (0.35, 0.7, 1.0):
            for k in range(16):
                a = k * math.pi / 8
                q = Vector(U(x + Rb * fr * math.cos(a), y + hh, z + Rb * fr * math.sin(a)))
                loc, nrm, idx, dist = tree_s.find_nearest(q, 1.0)
                if loc is not None and dist > 0.06 and (q - loc).dot(nrm) < 0.0:
                    hit = (kind, round(x, 2), round(z, 2), round(hh, 2)); break
            if hit: break
        if hit: break
    if hit:
        tree_ground.append(hit)
    Rt = max(bands[1:4]) * s_ + 0.03
    for k in range(16):
        a = k * math.pi / 8
        h = tree_s.ray_cast(Vector(U(x + Rt * math.cos(a), y + 1.5, z + Rt * math.sin(a))), Vector((0, 0, -1)), 4.0)
        if h[0] is None or y < h[0].z - 0.5 or h[0].z < y - 0.02:
            tree_float.append((kind, round(x, 2), round(z, 2))); break
print("CLASH tree-model-in-props", len(tree_hits), tree_hits)
print("TREE outside room", len(tree_out), tree_out)
print("TREE in solid/ground", len(tree_ground), tree_ground)
print("TREE trunk floating", len(tree_float), tree_float)

# 하늘 면 밖 (계단꼴 — 바닥 칸 위 3.95 · 정자 · 꿀 언덕 칸 위 11.95) · 칸 밖 (Unity InteriorTemplateBoundsTests와 같은 규칙: 칸 상자 옆 0.06 · 위 2 m)
CELLS = sorted(g["CELLS3"])                     # 83칸
def cell_out_d(ux, uy, uz):
    best = 9e9
    for (cx, cy, cz) in CELLS:
        dx = max(0.0, abs(ux - cx * 8) - 4.06); dz = max(0.0, abs(uz - cz * 8) - 4.06)
        up = uy - cy * 8 - 4.0; down = cy * 8 - 4.0 - uy
        dy = max(0.0, max(up - 2.0, down - 0.06))
        best = min(best, (dx * dx + dy * dy + dz * dz) ** 0.5)
        if best <= 0:
            return 0.0
    return best
cell_out, sky_out = {}, {}
for o_ in objs:
    for v in o_.data.vertices:                      # 하늘 껍질 · 보이지 않는 벽도 칸 안 (Unity InteriorTemplateBoundsTests는 모든 조각을 봄 — 하늘 밑면이 칸 밖 0.52 m였음)
        w = o_.matrix_world @ v.co
        ux, uy, uz = -w.x, w.z, -w.y
        d_ = cell_out_d(ux, uy, uz)
        if d_ > cell_out.get(o_.name, (0.0,))[0]:
            cell_out[o_.name] = (round(d_, 3), (round(ux, 2), round(uy, 2), round(uz, 2)))
        if o_.name.endswith(("_Sky", "_LakeHit")):
            continue
        if not in_sky(ux, uy, uz, 0.01):
            sky_out.setdefault(o_.name[len(NAME):], (round(ux, 2), round(uy, 2), round(uz, 2)))
print("CELL OUT", len(cell_out), sorted(cell_out.items(), key=lambda kv: -kv[1][0])[:10])
print("SKY OUT", len(sky_out), sky_out)

# 승강기 통로 (InteriorLiftShaftTests 틀: 관 가운데 반지름 0.53 기둥, 아래 정류장 + 0.05 ~ 위 정류장 + 칸 높이 2.5를 가로지르는 면 없음 — 승강기 조각 빼고)
LIFT_BAD = []
bm = bmesh.new()
for o_ in objs:
    if any(k in o_.name for k in ("Lift", "_Sky", "_LakeHit")):
        continue
    me_ = o_.data.copy(); me_.transform(o_.matrix_world); bm.from_mesh(me_); bpy.data.meshes.remove(me_)
tree = BVHTree.FromBMesh(bm)
S0, S1 = g["STOPS"][0] + 0.05, g["STOPS"][-1] + 2.5
for k in range(16):
    a = 2 * math.pi * k / 16
    for rr_ in (0.0, 0.3, 0.53):
        x, z = 16 + rr_ * math.cos(a), 16 + rr_ * math.sin(a)
        h = tree.ray_cast(Vector(U(x, S0, z)), Vector((0, 0, 1)), S1 - S0)
        if h[0] is not None:
            LIFT_BAD.append((round(x, 2), round(h[0].z, 2), round(z, 2)))
            break
print("LIFT SHAFT bad", len(LIFT_BAD), LIFT_BAD[:8])
bm.free(); bm_s.free(); bm_low.free(); bm_z.free(); bm_a.free()
print("PLANTS", PL)
print("KEY EXP", g.get("EXP_OUT"))
print("KEY MOVERS", [(nm_, tuple(round(v, 3) for v in p_) if p_ else None) for (_o, nm_, p_) in g["MOVERS"]])
print("KEY CRITTERS", g.get("CRITTERS_OUT"))
print("KEY SPOTS", g.get("SPOTS_OUT"))
print("KEY CONST", "HALL_Y", g["HALL_Y"], "DECK_Y", g["DECK_Y"], "WATER", round(g["WATER"], 3), "LANE", g["LANE_R"], g["LANE_HW"], "DOCK_A", g["DOCK_A"], "TERR", g["TERR"], "SUN", tuple(g["SUN_C"]), g["SUN_R"], "TRANSIT", g["TRANSIT"])
print("KEY MAZE", g.get("MAZE_ROUTE"))
print("MATS", sorted({m.name for o in objs for m in o.data.materials if m}))
allok = ok and not bad and not fl and not clash and not zf and not floating_leaves and not coplanar and not unsupported and not tree_hits and not tree_out \
    and not tree_ground and not tree_float and not cell_out and not sky_out and not LIFT_BAD and not fl2 and not fl3
_dt = 0
print("BUDGET model", sum(tri.values()), "plants", _dt, "total", sum(tri.values()) + _dt)
if sum(tri.values()) + _dt > 150000:
    allok = False
print("ALLOK", allok)
if allok and "--export" in sys.argv:
    for o in bpy.context.view_layer.objects:
        o.select_set(o in objs)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', colors_type='LINEAR')
    print("EXPORTED", OUT)
    keep = set(objs)
    for o in list(bpy.data.objects):                     # 다른 방 · 시안 조각을 지운 사본 (tycoon 전용 작업 파일)
        if o not in keep:
            bpy.data.objects.remove(o, do_unlink=True)
    for c_ in list(bpy.data.collections):
        if c_.name != "INT_EvoStellarPrism" and not c_.objects and not c_.children:
            bpy.data.collections.remove(c_)
    for _ in range(4):
        bpy.data.orphans_purge(do_local_ids=True, do_linked_ids=True, do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=SAVE, compress=True)
    print("SAVED", SAVE)
