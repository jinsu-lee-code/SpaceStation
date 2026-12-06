# -*- coding: utf-8 -*-
# 외부 위협 X1d 포수석 (사용자 결정 2026-11-24 · 11-28: 포탑 계통 모두 — 방어 포탑 · 방어 포대 · 요새 포대 포수석, 습격 때 앉아 함대를 직접 쏨)
#   알아보는 단서 (실물 2 ~ 4): 둥근 받침 + 도는 고리 · 머리 받침 달린 바가지 의자 (쿠션) · 양손 조종간 (주황 방아쇠) · 잠망경 조준기 (고무 눈받이 · 렌즈) + 작은 표적 화면
#   좌표: 미터. 바닥 = z 0, 앞 = Blender −y (Unity +z, 조준기 · 바깥 쪽). 원점 = 받침 바닥 가운데. 재질 이름 = Unity M_Interior{이름}
#   모델링 규칙: docs/modeling/00-checklist.md (덩어리마다 부호 있는 부피로 바깥 · 붙는 부품은 몸 속에 1 ~ 2cm 묻음 · 같은 평면 겹침 없음 · 곡면만 부드러운 음영 · 삼각형화)
# 사용: blender -b --factory-startup -P BlenderWork/InteriorProps/gunner_builder.py -- <fbx 출력 폴더> [--preview]
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
OUT = argv[0] if argv and not argv[0].startswith('--') else None

COLORS = {   # 미리보기 색 (Unity에서는 M_Interior{이름}으로 바뀜)
    'Metal': ((0.55, 0.58, 0.62), 0.5), 'HullDark': ((0.16, 0.17, 0.2), 0.4), 'Device': ((0.3, 0.33, 0.38), 0.5),
    'Sofa': ((0.2, 0.26, 0.34), 0.2), 'PropOrange': ((0.95, 0.45, 0.12), 0.4), 'Screen': ((0.1, 0.5, 0.7), 0.6), 'Glass': ((0.4, 0.6, 0.7), 0.9),
}
bpy.ops.wm.read_factory_settings(use_empty=True)
MATS = {}
for n, (c, smooth) in COLORS.items():
    m = bpy.data.materials.new(n); m.use_nodes = True
    b = next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = c + (1,); b.inputs['Roughness'].default_value = 1 - smooth
    m.diffuse_color = c + (1,)
    MATS[n] = m
NAMES = list(COLORS)
PARTS = []   # (bmesh, smooth)


def orient(bm):
    vol = 0.0
    for f in bm.faces:
        vs = [v.co for v in f.verts]
        for i in range(1, len(vs) - 1):
            vol += vs[0].dot(vs[i].cross(vs[i + 1])) / 6
    if vol < 0:
        for f in bm.faces:
            f.normal_flip()


def add(bm, mat, smooth=False):
    for f in bm.faces:
        if f.material_index == 0:
            f.material_index = NAMES.index(mat)
    orient(bm)
    PARTS.append((bm, smooth))
    return bm


def box(c, s, mat, rot=None):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2]))
        if rot is not None:
            v.co = rot @ v.co
        v.co += Vector(c)
    for f in bm.faces:
        f.material_index = NAMES.index(mat)
    return add(bm, mat)


def cyl(c, r, h, mat, axis=(0, 0, 1), seg=20, r2=None, smooth=True, cap_mats=None):
    """원기둥 · 원뿔대: c = 아래 가운데, axis 방향으로 h."""
    bm = bmesh.new()
    a = Vector(axis).normalized()
    t = a.orthogonal().normalized(); b2 = a.cross(t)
    r2 = r if r2 is None else r2
    lo = [bm.verts.new(Vector(c) + (t * math.cos(2 * math.pi * i / seg) + b2 * math.sin(2 * math.pi * i / seg)) * r) for i in range(seg)]
    hi = [bm.verts.new(Vector(c) + a * h + (t * math.cos(2 * math.pi * i / seg) + b2 * math.sin(2 * math.pi * i / seg)) * r2) for i in range(seg)]
    mi = NAMES.index(mat)
    for i in range(seg):
        j = (i + 1) % seg
        f = bm.faces.new((lo[i], lo[j], hi[j], hi[i])); f.material_index = mi; f.smooth = smooth
    f0 = bm.faces.new(list(reversed(lo))); f1 = bm.faces.new(hi)
    f0.material_index = NAMES.index(cap_mats[0]) if cap_mats else mi
    f1.material_index = NAMES.index(cap_mats[1]) if cap_mats else mi
    orient(bm)
    PARTS.append((bm, smooth))
    return bm


def bucket(c, w, d, h, t, mat):
    """ㄴ자 바가지 의자 몸 (옆 날개가 앞으로 살짝): 바닥 판 + 등판 (뒤로 10° 기움)."""
    # 앉는 판
    box((c[0], c[1], c[2] + t / 2), (w, d, t), mat)
    # 등판 (뒤 끝에서 위로, 10° 뒤로)
    R = Matrix.Rotation(math.radians(-10), 3, 'X')
    box((c[0], c[1] + d / 2 - t / 2 + 0.03, c[2] + h / 2 + t * 0.6), (w, t, h), mat, R)


# ---------------- 받침 · 도는 고리 ----------------
cyl((0, 0, 0.003), 0.36, 0.05, 'HullDark', seg=28, smooth=False)                 # 바닥 판 (바닥에서 3mm 띄움)
cyl((0, 0, 0.04), 0.3, 0.03, 'Metal', seg=28, smooth=True)                      # 도는 고리 (판 위 1cm 묻힘)
cyl((0, 0, 0.06), 0.085, 0.36, 'Metal', seg=16)                                 # 기둥
cyl((0, 0, 0.38), 0.16, 0.05, 'Device', seg=20, r2=0.13)                        # 의자 받침 머리

# ---------------- 바가지 의자 + 쿠션 + 머리 받침 ----------------
bucket((0, 0.02, 0.42), 0.5, 0.46, 0.56, 0.05, 'Device')
box((0, -0.01, 0.485), (0.42, 0.38, 0.05), 'Sofa')                              # 앉는 쿠션 (판 위 1cm 묻힘)
R = Matrix.Rotation(math.radians(-10), 3, 'X')
box((0, 0.2, 0.75), (0.4, 0.05, 0.42), 'Sofa', R)                                # 등 쿠션 (등판 앞)
box((0, 0.28, 1.08), (0.26, 0.07, 0.16), 'Sofa', R)                              # 머리 받침
for sx in (-1, 1):
    box((sx * 0.27, 0.06, 0.58), (0.05, 0.36, 0.2), 'Device')                    # 옆 날개 (팔걸이 밑)

# ---------------- 양손 조종간 (팔걸이 끝 · 주황 방아쇠) ----------------
for sx in (-1, 1):
    box((sx * 0.3, -0.06, 0.69), (0.08, 0.34, 0.04), 'Metal')                    # 팔걸이 판 (옆 날개 위 1cm 묻힘)
    cyl((sx * 0.3, -0.18, 0.705), 0.032, 0.14, 'HullDark', seg=12)               # 손잡이 (판 속에서 위로)
    cyl((sx * 0.3, -0.18, 0.84), 0.038, 0.03, 'Device', seg=12, smooth=False)    # 손잡이 머리
    box((sx * 0.3, -0.215, 0.79), (0.018, 0.03, 0.035), 'PropOrange')           # 방아쇠 (손잡이 앞에 묻힘)

# ---------------- 잠망경 조준기 (앞 기둥 · 몸통 · 고무 눈받이 · 렌즈) + 표적 화면 ----------------
box((0, -0.42, 0.023), (0.14, 0.14, 0.04), 'HullDark')                           # 앞 기둥 발 (바닥에서 3mm)
cyl((0, -0.42, 0.06), 0.045, 0.9, 'Metal', seg=14)                              # 앞 기둥
box((0, -0.38, 1.06), (0.2, 0.3, 0.22), 'Device')                                # 조준기 몸통 (기둥 머리에 묻힘)
cyl((0, -0.235, 1.1), 0.05, 0.08, 'HullDark', axis=(0, 1, 0), seg=16)            # 눈받이 (몸통 뒷면에서 의자 쪽으로)
cyl((0, -0.535, 1.06), 0.06, 0.05, 'Metal', axis=(0, -1, 0), seg=16, cap_mats=('Metal', 'Glass'))   # 앞 렌즈 테 + 유리
box((0, -0.27, 0.94), (0.24, 0.02, 0.13), 'Screen', Matrix.Rotation(math.radians(20), 3, 'X'))       # 표적 화면 (눈받이 아래, 의자 쪽으로 기움)
box((0, -0.285, 0.94), (0.28, 0.012, 0.165), 'HullDark', Matrix.Rotation(math.radians(20), 3, 'X'))  # 화면 테 (화면 뒤 = 조준기 쪽)

# ---------------- 합치기 · 검사 · 내보내기 ----------------
me = bpy.data.meshes.new('GunnerSeat'); ob = bpy.data.objects.new('GunnerSeat', me)
bpy.context.scene.collection.objects.link(ob)
for n in NAMES:
    me.materials.append(MATS[n])
big = bmesh.new()
for bm, smooth in PARTS:
    vm = {v: big.verts.new(v.co) for v in bm.verts}
    for f in bm.faces:
        nf = big.faces.new([vm[v] for v in f.verts]); nf.material_index = f.material_index; nf.smooth = f.smooth or smooth
    bm.free()
bmesh.ops.triangulate(big, faces=big.faces[:], quad_method='BEAUTY', ngon_method='BEAUTY')
big.normal_update()
open_ = sum(1 for e in big.edges if len(e.link_faces) == 1)
nonman = sum(1 for e in big.edges if len(e.link_faces) > 2)
lo = Vector([min(v.co[i] for v in big.verts) for i in range(3)]); hi = Vector([max(v.co[i] for v in big.verts) for i in range(3)])
big.to_mesh(me); big.free()
print('GUNNER parts %d tris %d open %d nonmanifold %d size %.2f x %.2f x %.2f' % (len(PARTS), len(me.polygons), open_, nonman, *(hi - lo)))

if OUT:
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'SM_Prop_GunnerSeat.fbx'), use_selection=True, object_types={'MESH'},
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE')
    print('GUNNERFBX', os.path.join(OUT, 'SM_Prop_GunnerSeat.fbx'))

if '--preview' in argv:
    sc = bpy.context.scene
    for eng in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try:
            sc.render.engine = eng; break
        except TypeError:
            pass
    wd = bpy.data.worlds.new('W'); wd.use_nodes = True
    bg = next(n for n in wd.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs['Color'].default_value = (0.05, 0.055, 0.07, 1); bg.inputs['Strength'].default_value = 1.0
    sc.world = wd
    for nm, d, e in (('Key', (1.0, 1.0, -1.2), 3.5), ('Fill', (-1.0, -0.6, -0.4), 1.2)):
        ld = bpy.data.lights.new(nm, 'SUN'); ld.energy = e
        lo_ = bpy.data.objects.new(nm, ld); sc.collection.objects.link(lo_)
        lo_.rotation_euler = Vector(d).normalized().to_track_quat('-Z', 'Y').to_euler()
    cd = bpy.data.cameras.new('Cam'); cam = bpy.data.objects.new('Cam', cd); sc.collection.objects.link(cam); sc.camera = cam
    cd.lens = 45
    shots = []
    pdir = os.path.join(HERE, 'preview'); os.makedirs(pdir, exist_ok=True)
    for i, d in enumerate([(1.1, -1.6, 1.0), (-1.3, 1.2, 1.1)]):
        target = Vector((0, -0.1, 0.65))
        cam.location = target + Vector(d).normalized() * 2.6
        cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.resolution_x, sc.render.resolution_y = 800, 800
        sc.render.filepath = os.path.join(pdir, 'gunner_%d.png' % i)
        bpy.ops.render.render(write_still=True)
    print('GUNNERPREVIEW', pdir)
