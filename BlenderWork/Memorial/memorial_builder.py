# 14-7c 추모관 외형 (서사판, 사용자 결정 2026-11-30): 1칸 기본 모듈 — 받침 · 팔각 홀 (따뜻한 빛 창 8) · 강조 띠 · 낮은 돔 · 꼭대기 꺼지지 않는 등.
# 실행: blender -b --factory-startup -P memorial_builder.py -- [--export] [--preview]
# 단위 = 칸 1 (원점 = 칸 가운데, Blender z 위). 재질 슬롯 = Unity 공용 (Hull · HullDark · Window · Accent) — 굽지 않음.
# 체크리스트 (docs/modeling/00-checklist.md): 조각마다 닫힌 덩어리 · 부호 있는 부피로 바깥 (1) · 같은 평면 겹침 없음 (3 — 이음은 1cm / 2mm 묻음) ·
# 맞닿는 꼭짓점 없음 (4) · n각형 삼각형화 전 normal_update (9) · 곡면만 부드러운 음영 (13) · FBX 고정값 (55) · 칸 안 (위 0.47).
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
FBX = os.path.join(ROOT, 'SpaceStation', 'Assets', '_Project', 'Art', 'Models', 'Modules', 'SM_Memorial.fbx')
PREVIEW = os.path.join(HERE, 'preview')
ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []

SLOTS = ['Hull', 'HullDark', 'Window', 'Accent']
SI = {n: i for i, n in enumerate(SLOTS)}
# 미리보기 색 (Unity에선 공용 재질로 바뀜 — 이름만 중요)
PREV = {'Hull': ((0.72, 0.72, 0.75), 0.55, 0.6, 0), 'HullDark': ((0.22, 0.23, 0.26), 0.45, 0.7, 0),
        'Window': ((0.08, 0.07, 0.06), 0.1, 0.1, 2.2), 'Accent': ((0.78, 0.62, 0.95), 0.4, 0.3, 0)}

for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)


def material(name):
    rgb, rough, metal, emit = PREV[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = rgb + (1,)
    b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    if emit:
        b.inputs['Emission Color'].default_value = (1.0, 0.82, 0.55, 1)
        b.inputs['Emission Strength'].default_value = emit
    return m


MATS = [material(n) for n in SLOTS]
PARTS = []  # (이름, bmesh)


def signed_volume(bm):
    vol = 0.0
    for f in bm.faces:
        vs = [v.co for v in f.verts]
        for i in range(1, len(vs) - 1):
            vol += vs[0].dot(vs[i].cross(vs[i + 1])) / 6
    return vol


def add(name, bm, mat, smooth=False):
    for f in bm.faces:
        f.material_index = SI[mat]
        f.smooth = smooth
    if signed_volume(bm) < 0:  # 덩어리마다 바깥 (recalc를 믿지 않음)
        for f in bm.faces:
            f.normal_flip()
    PARTS.append((name, bm))
    return bm


def box(name, mn, mx, mat):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    c = [(a + b) / 2 for a, b in zip(mn, mx)]
    s = [b - a for a, b in zip(mn, mx)]
    bmesh.ops.transform(bm, matrix=Matrix.Translation(c) @ Matrix.Diagonal((s[0], s[1], s[2], 1)), verts=bm.verts)
    return add(name, bm, mat)


def prism(name, sides, radius, z0, z1, mat, rot=0.0, center=(0, 0)):
    """원기둥꼴 (꼭짓점 = 반지름 radius, rot = 첫 꼭짓점 각)."""
    bm = bmesh.new()
    lo, hi = [], []
    for k in range(sides):
        a = rot + 2 * math.pi * k / sides
        x, y = center[0] + radius * math.cos(a), center[1] + radius * math.sin(a)
        lo.append(bm.verts.new((x, y, z0)))
        hi.append(bm.verts.new((x, y, z1)))
    for k in range(sides):
        k2 = (k + 1) % sides
        bm.faces.new((lo[k], lo[k2], hi[k2], hi[k]))
    bm.faces.new(list(reversed(lo)))
    bm.faces.new(hi)
    return add(name, bm, mat)


def dome(name, radius, z0, mat, segs=24, rings=12):
    """반구 (밑면 막음, 꼭대기 = 극점)."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=radius)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, 0), plane_no=(0, 0, 1), clear_inner=True)
    edges = [e for e in bm.edges if e.is_boundary]
    bmesh.ops.holes_fill(bm, edges=edges, sides=0)
    bmesh.ops.translate(bm, vec=(0, 0, z0), verts=bm.verts)
    add(name, bm, mat, smooth=True)
    for f in bm.faces:  # 밑면 뚜껑은 평면 음영
        if f.normal.z < -0.99:
            f.smooth = False
    return bm


def sphere(name, radius, center, mat):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=radius)
    bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    return add(name, bm, mat, smooth=True)


# ---------------- 모양 ----------------
OCT = math.radians(22.5)  # 팔각의 평평한 면이 칸 면 (±x · ±y)을 봄
R_HALL = 0.40
APOTHEM = R_HALL * math.cos(OCT)

box('Plinth', (-0.45, -0.45, -0.5), (0.45, 0.45, -0.32), 'HullDark')            # 받침 (칸 면에서 0.05 안)
box('PlinthStep', (-0.43, -0.43, -0.325), (0.43, 0.43, -0.30), 'Hull')            # 받침 위 턱 (받침 속 5mm)
prism('Hall', 8, R_HALL, -0.31, 0.0, 'Hull', rot=OCT)                             # 홀 (턱 속 1cm)
for k in range(8):                                                                 # 따뜻한 빛 창 (면마다 하나, 1cm 묻고 4mm 나옴)
    a = 2 * math.pi * k / 8
    n = Vector((math.cos(a), math.sin(a), 0))
    t = Vector((-math.sin(a), math.cos(a), 0))
    c = n * (APOTHEM - 0.003)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    m = Matrix.Translation((c.x, c.y, -0.15)) @ Matrix((
        (n.x * 0.014, t.x * 0.065, 0, 0), (n.y * 0.014, t.y * 0.065, 0, 0), (0, 0, 0.17, 0), (0, 0, 0, 1)))
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
    add('Window%d' % k, bm, 'Window')
prism('Band', 8, 0.418, -0.008, 0.032, 'Accent', rot=OCT)                          # 강조 띠 (홀 위를 1cm 감쌈)
dome('Dome', 0.30, 0.03, 'Hull')                                                   # 낮은 돔 (띠 속 2mm)
prism('LampBase', 12, 0.068, 0.315, 0.36, 'HullDark')                              # 등 받침 (돔 속 1.5cm)
sphere('Flame', 0.042, (0, 0, 0.40), 'Window')                                     # 꺼지지 않는 등 (받침 속 2mm)
for k in range(3):                                                                 # 등 기둥 셋 (받침 · 갓 속)
    a = 2 * math.pi * k / 3 + 0.3
    prism('Post%d' % k, 6, 0.007, 0.35, 0.462, 'HullDark', center=(0.056 * math.cos(a), 0.056 * math.sin(a)))
prism('LampCap', 12, 0.072, 0.455, 0.47, 'HullDark')                               # 갓


# ---------------- 합치기 · 검사 ----------------
def build_object():
    mesh = bpy.data.meshes.new('SM_Memorial')
    bm_all = bmesh.new()
    for name, bm in PARTS:
        bm.normal_update()
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])  # n각형 (돔 밑 · 팔각 뚜껑)
        tmp = bpy.data.meshes.new('tmp')
        bm.to_mesh(tmp)
        bm_all.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
    bm_all.to_mesh(mesh)
    bm_all.free()
    obj = bpy.data.objects.new('SM_Memorial', mesh)
    bpy.context.scene.collection.objects.link(obj)
    for m in MATS:
        mesh.materials.append(m)
    return obj


def check(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    open_edges = sum(1 for e in bm.edges if e.is_boundary)
    nonmanifold = sum(1 for e in bm.edges if len(e.link_faces) > 2)
    bm.free()
    flipped = sum(1 for name, b in PARTS if signed_volume(b) < 0)
    xs = [v.co for v in obj.data.vertices]
    lo = Vector((min(v.x for v in xs), min(v.y for v in xs), min(v.z for v in xs)))
    hi = Vector((max(v.x for v in xs), max(v.y for v in xs), max(v.z for v in xs)))
    print('CHECK open=%d nonmanifold=%d flipped=%d parts=%d tris=%d bounds=%s..%s' % (
        open_edges, nonmanifold, flipped, len(PARTS), sum(len(p.vertices) - 2 for p in obj.data.polygons), tuple(round(c, 3) for c in lo), tuple(round(c, 3) for c in hi)))
    return open_edges == 0 and nonmanifold == 0 and flipped == 0 and max(abs(lo.x), abs(hi.x), abs(lo.y), abs(hi.y)) <= 0.5 and hi.z <= 0.5 and lo.z >= -0.5


def export(obj):
    os.makedirs(os.path.dirname(FBX), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, object_types={'MESH'},
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL',
                             mesh_smooth_type='FACE', add_leaf_bones=False)
    print('EXPORT', FBX)


def preview(obj):
    os.makedirs(PREVIEW, exist_ok=True)
    scene = bpy.context.scene
    try:
        scene.render.engine = 'BLENDER_EEVEE_NEXT'
    except TypeError:
        scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x, scene.render.resolution_y = 900, 900
    world = bpy.data.worlds.new('W')
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs['Color'].default_value = (0.03, 0.035, 0.05, 1)
    bg.inputs['Strength'].default_value = 0.6
    scene.world = world
    sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN'))
    sun.data.energy = 3.0
    sun.data.color = (1, 0.86, 0.66)  # 게임 해 (따뜻함, 앞 위)
    sun.rotation_euler = (math.radians(58), 0, math.radians(15))
    scene.collection.objects.link(sun)
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam'))
    scene.collection.objects.link(cam)
    scene.camera = cam
    for label, yaw, pitch in (('front', 0, 18), ('turn90', 90, 18), ('top', 30, 60)):
        d = 2.2
        y, p = math.radians(yaw), math.radians(pitch)
        cam.location = (d * math.sin(y) * math.cos(p), -d * math.cos(y) * math.cos(p), d * math.sin(p) - 0.05)
        cam.rotation_euler = (math.radians(90) - p, 0, y)
        scene.render.filepath = os.path.join(PREVIEW, 'memorial_%s.png' % label)
        bpy.ops.render.render(write_still=True)
    print('PREVIEW', PREVIEW)


obj = build_object()
ok = check(obj)
if '--export' in ARGS:
    if ok:
        export(obj)
    else:
        print('EXPORT SKIPPED (check failed)')
if '--preview' in ARGS:
    preview(obj)
