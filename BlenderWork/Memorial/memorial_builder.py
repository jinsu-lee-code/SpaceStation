# 14-7c 추모관 외형 (서사판, 사용자 결정 2026-11-30 — 시안 C 다듬음 확정): 1칸 기본 모듈.
#   안이 있는 홀 몸체 (따뜻한 세로 창 8 · 처마 아래 연보라 띠 · 사방 해치) + 지붕 광장 (판석 줄눈) 위
#   뒤 반원 이름 벽 (이어진 벽 · 갓돌 · 연보라 이름 판 3줄 · 발치 촛불 9) · 가운데 두 단 받침 위 불 그릇 (꺼지지 않는 불) ·
#   이름 벽 뒤 별 비석 · 앞 등 2 · 꽃 화분 2.
# 기본 모듈 외형 방식 그대로 (docs/modeling/04-exterior.md 7-7): Modules_Work.blend 텍스트 newbasic_builder (tex_builder 키트)로 짓고
#   몸체는 색 굽기 (Textures/Memorial/T_Memorial_*, 슬롯 Tex_Memorial), 빛 부품은 굽지 않는 자식 —
#   창 · 촛불 · 등 = 슬롯 Window (공용 창 빛), 불꽃 = FX_FluorOrange, 별 = FX_FluorPurple.
# 실행 (Modules_Work.blend는 열기만 하고 저장하지 않음 — finalize() 대신 굽기 · 내보내기만 부름):
#   blender -b BlenderWork/Modules_Work.blend --factory-startup -P BlenderWork/Memorial/memorial_builder.py -- [--export] [--preview]
import bpy, bmesh, math, os, sys
from mathutils import Vector

ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
HERE = os.path.dirname(os.path.abspath(__file__))
PREVIEW = os.path.join(HERE, 'preview')

G = {'__name__': 'memorial'}
exec(bpy.data.texts['newbasic_builder'].as_string(), G)
ns = G['ns']
Kit, flat_mat, palette, kit_for, hatch = G['Kit'], G['flat_mat'], G['palette'], G['kit_for'], G['hatch']
replace_object, part_object, orient_parts, window_part = G['replace_object'], G['part_object'], G['orient_parts'], G['window_part']
poly_bm, star_pts, place_basis, revolve, U2B = G['poly_bm'], G['star_pts'], G['place_basis'], G['revolve'], G['U2B']

KEY = 'Memorial'
COL = 'NB_' + KEY
LOC = (38.5, -14, 0)          # 새 기본 모듈 줄 (통신 중계소 35.5 다음)
ACC = (0.5, 0.38, 0.9)        # 연보라 (M_Accent_Memorial 0.62 0.5 0.86 의 선형 근처)
CZ = 0.05                     # 불 자리 (광장 가운데에서 조금 앞)
WINDOWS = []                  # 창 · 촛불 · 등 빛 (center, size) → window_part


def arc_solid(k, mat, cx, cz, r0, r1, y0, y1, th0, th1, n):
    """(cx, cz) 둘레 부채꼴 고리 덩어리 (θ = +z에서 +x 쪽으로 도, θ 180 = −z 뒤). Unity 좌표, 닫힌 덩어리."""
    bm = bmesh.new()
    rings = []
    for i in range(n + 1):
        a = math.radians(th0 + (th1 - th0) * i / n)
        s, c = math.sin(a), math.cos(a)
        rings.append([bm.verts.new((cx + r * s, y, cz + r * c)) for (r, y) in ((r0, y0), (r1, y0), (r1, y1), (r0, y1))])
    for i in range(n):
        for j in range(4):
            jj = (j + 1) % 4
            bm.faces.new((rings[i][j], rings[i][jj], rings[i + 1][jj], rings[i + 1][j]))
    bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
    bm.normal_update()
    k._add(bm, mat, None)


def lathe(k, mat, prof, cx, cy, cz, segs=14):
    """(r, h) 윤곽을 세로축으로 돌린 닫힌 회전체 (양 끝 뚜껑, r > 0)."""
    bm = bmesh.new()
    rings = []
    for (r, h) in prof:
        rings.append([bm.verts.new((cx + r * math.cos(2 * math.pi * i / segs), cy + h, cz + r * math.sin(2 * math.pi * i / segs))) for i in range(segs)])
    for a in range(len(rings) - 1):
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((rings[a][i], rings[a][j], rings[a + 1][j], rings[a + 1][i]))
    bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
    bm.normal_update()
    k._add(bm, mat, None)


def build():
    pal = palette(KEY, ACC)
    pal['White'] = flat_mat('NB_MemStone', (0.66, 0.68, 0.74), 0.6, 0.05)     # 광장 돌 (게임 조명에서 회백 — 조명 반대 색 섞음)
    pal['Leaf'] = flat_mat('NB_MemLeaf', (0.2, 0.42, 0.14), 0.6, 0.0)
    pal['Petal'] = flat_mat('NB_MemPetal', (0.95, 0.85, 0.35), 0.5, 0.0)
    pal['Lilac'] = flat_mat('NB_MemLilac', (0.78, 0.6, 1.0), 0.5, 0.0)
    k, mats = kit_for(pal)
    fk = Kit(['FX_FluorOrange'])      # 꺼지지 않는 불
    sk = Kit(['FX_FluorPurple'])      # 비석 별

    # ---- 받침 · 홀 (y −0.37 ~ −0.1, 안에 방이 있는 몸체) ----
    k.box('HullDark', (0, -0.4, 0), (0.86, 0.06, 0.86), 0.15)                 # 받침 (윗면 −0.37)
    k.box('Hull', (0, -0.235, 0), (0.78, 0.27, 0.78), 0.1)                    # 홀
    k.box('HullDark', (0, -0.355, 0), (0.8, 0.03, 0.8), 0.2)                  # 아래 띠
    k.box('HullDark', (0, -0.088, 0), (0.83, 0.028, 0.83), 0.2)               # 처마 (윗면 −0.074)
    for ax in ('x', 'z'):
        for sg in (-1, 1):
            for lat in (-0.22, 0.22):                                          # 세로 창 2 (해치 양옆): 어두운 틀 + 빛 (Window 부품)
                if ax == 'x':
                    k.box('HullDark', (sg * 0.392, -0.23, lat), (0.02, 0.17, 0.075), 0.1)
                    WINDOWS.append(((sg * 0.4015, -0.23, lat), (0.006, 0.14, 0.045)))
                else:
                    k.box('HullDark', (lat, -0.23, sg * 0.392), (0.075, 0.17, 0.02), 0.1)
                    WINDOWS.append(((lat, -0.23, sg * 0.4015), (0.045, 0.14, 0.006)))
            if ax == 'x':                                                      # 처마 아래 연보라 띠 (창 사이)
                k.box('Accent', (sg * 0.392, -0.12, 0), (0.012, 0.02, 0.66), 0.1)
            else:
                k.box('Accent', (0, -0.12, sg * 0.392), (0.66, 0.02, 0.012), 0.1)
            hatch(k, (sg * 0.39, -0.275, 0) if ax == 'x' else (0, -0.275, sg * 0.39), ax, sg, w=0.18, h=0.15)

    # ---- 지붕 광장 (윗면 −0.056) ----
    k.box('White', (0, -0.066, 0), (0.74, 0.02, 0.74), 0.15)
    for i in (-1, 0, 1):                                                       # 판석 줄눈 (돌 판 윗면에 1 mm 묻힌 얕은 줄, 엇갈린 높이)
        k.box('HullDark', (i * 0.185, -0.0555, 0.0), (0.006, 0.0022, 0.7), 0.0)
        k.box('HullDark', (0.0, -0.0552, i * 0.185), (0.7, 0.0024, 0.006), 0.0)
    k.tube('Hull', (0, -0.045, CZ), 0.15, 0.15, 0.024, axis='y', verts=32)     # 단 1 (돌 판 속 1 mm)
    revolve(k, 'Accent', [(0.149, -0.007), (0.158, -0.007), (0.158, 0.003), (0.149, 0.003)], (0, -0.045, CZ), (0, 1, 0), 32)   # 단 둘레 연보라 띠
    k.tube('HullDark', (0, -0.026, CZ), 0.11, 0.11, 0.02, axis='y', verts=32)  # 단 2
    # 불 그릇: 받침 · 대 · 그릇 · 연보라 테 · 숯 · 불꽃 (FX)
    k.tube('HullDark', (0, -0.005, CZ), 0.045, 0.035, 0.03, axis='y', verts=16)
    k.tube('Hull', (0, 0.035, CZ), 0.022, 0.022, 0.062, axis='y', verts=12)
    k.tube('Hull', (0, 0.075, CZ), 0.03, 0.085, 0.035, axis='y', verts=24)    # 그릇 (y 0.0575 ~ 0.0925)
    revolve(k, 'Accent', [(0.076, 0.0), (0.091, 0.0), (0.091, 0.009), (0.076, 0.009)], (0, 0.087, CZ), (0, 1, 0), 24)
    k.tube('HullDark', (0, 0.0925, CZ), 0.074, 0.074, 0.006, axis='y', verts=24)
    lathe(fk, 'FX_FluorOrange', [(0.012, 0.0), (0.032, 0.018), (0.033, 0.036), (0.022, 0.06), (0.009, 0.085), (0.003, 0.095)], 0, 0.093, CZ)

    # ---- 뒤 반원 이름 벽 ----
    R0, R1 = 0.255, 0.3
    TH0, TH1 = 108.0, 252.0
    arc_solid(k, 'HullDark', 0, CZ, R0, R1, -0.058, 0.13, TH0, TH1, 18)
    arc_solid(k, 'Hull', 0, CZ, R0 - 0.012, R1 + 0.012, 0.128, 0.145, TH0 - 2, TH1 + 2, 18)      # 갓돌 (벽 속 2 mm)
    for row, yy in enumerate((0.095, 0.06, 0.025)):                            # 이름 판 3줄 (윗줄 가운데 둘은 비움 — 비석 자리)
        for i in range(8):
            if row == 0 and i in (3, 4):
                continue
            a = TH0 + (TH1 - TH0) * (i + 0.5) / 8
            ar = math.radians(a)
            p = Vector((R0 * math.sin(ar), yy, CZ + R0 * math.cos(ar))) + Vector((-math.sin(ar), 0, -math.cos(ar))) * 0.002
            k.box('Lilac', tuple(p), (0.05, 0.012, 0.006), 0.0, rot=(0, a, 0))
    for i in range(9):                                                         # 발치 촛불 9 (초 = 몸체, 불 = Window 부품)
        a = math.radians(TH0 + (TH1 - TH0) * (i + 0.5) / 9)
        x, z = 0.232 * math.sin(a), CZ + 0.232 * math.cos(a)
        k.cyl('White', (x, -0.046, z), 0.008, 0.022, axis='y', verts=8, bevel=0.0)
        WINDOWS.append(((x, -0.031, z), (0.009, 0.012, 0.009)))
    # 별 비석 (이름 벽 가운데 뒤)
    OZ = CZ - 0.33
    k.tube('HullDark', (0, -0.045, OZ), 0.07, 0.07, 0.025, axis='y', verts=4, spin=45)
    k.tube('Hull', (0, 0.11, OZ), 0.055, 0.038, 0.34, axis='y', verts=4, spin=45)
    k.tube('HullDark', (0, 0.305, OZ), 0.04, 0.003, 0.05, axis='y', verts=4, spin=45)
    sb = poly_bm(star_pts(0, 0, 0.026, 0.011, 5), 0.0, 0.004)
    # 비석 앞면 (y 0.21): 반지름 0.055 → 0.038 (길이 0.34) → 앞면 거리 = r × cos 45
    r_at = 0.055 - (0.055 - 0.038) * ((0.21 - (0.11 - 0.17)) / 0.34)
    place_basis(sk, 'FX_FluorPurple', sb, (0, 0.21, OZ + r_at * math.cos(math.radians(45)) - 0.0012), (1, 0, 0), (0, 1, 0), (0, 0, 1))

    # ---- 앞 등 2 · 꽃 화분 2 ----
    for sx in (-1, 1):
        k.box('HullDark', (sx * 0.29, -0.05, 0.29), (0.03, 0.012, 0.03), 0.2)
        k.cyl('HullDark', (sx * 0.29, 0.0, 0.29), 0.007, 0.1, axis='y', verts=6, bevel=0.0)
        k.box('HullDark', (sx * 0.29, 0.054, 0.29), (0.036, 0.01, 0.036), 0.2)
        for cx_, cz_ in ((-1, -1), (-1, 1), (1, -1), (1, 1)):                   # 등 기둥 4 (빛 상자 모서리)
            k.box('HullDark', (sx * 0.29 + cx_ * 0.0145, 0.075, 0.29 + cz_ * 0.0145), (0.005, 0.036, 0.005), 0.0)
        WINDOWS.append(((sx * 0.29, 0.075, 0.29), (0.024, 0.03, 0.024)))
        k.box('HullDark', (sx * 0.29, 0.094, 0.29), (0.042, 0.008, 0.042), 0.2)
        k.box('Accent', (sx * 0.14, -0.035, 0.3), (0.13, 0.04, 0.05), 0.2)     # 꽃 화분 (연보라)
        for j in range(5):
            x = sx * 0.14 + (j - 2) * 0.024
            k.cyl('Leaf', (x, -0.009, 0.3), 0.013, 0.02, axis='y', verts=6, bevel=0.4)
            k.cyl('Petal' if j % 2 else 'Lilac', (x, 0.005, 0.3 + 0.008 * (j % 2)), 0.009, 0.01, axis='y', verts=6, bevel=0.4)

    body = replace_object('SMN_' + KEY, COL, k, mats, LOC)
    orient_parts(body)
    w = window_part('Glow_MemorialWindows', COL, body, WINDOWS)
    orient_parts(w)
    f = part_object('Glow_MemorialFlame', COL, fk, [flat_mat('FX_FluorOrange', (1.0, 0.55, 0.12), 0.3, 0.0)], body, (0, 0, 0))
    orient_parts(f)
    for p in f.data.polygons:
        p.use_smooth = True
    s = part_object('Glow_MemorialStar', COL, sk, [flat_mat('FX_FluorPurple', (0.78, 0.45, 1.0), 0.3, 0.0)], body, (0, 0, 0))
    orient_parts(s)
    return body


def check(o):
    bm = bmesh.new(); bm.from_mesh(o.data)
    open_e = sum(1 for e in bm.edges if e.is_boundary)
    nonman = sum(1 for e in bm.edges if len(e.link_faces) > 2)
    zero = sum(1 for f in bm.faces if f.calc_area() < 1e-10)
    bm.free()
    vs = [v.co for v in o.data.vertices]
    lo = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
    hi = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    inside = max(abs(lo.x), abs(hi.x), abs(lo.y), abs(hi.y)) <= 0.5 and lo.z >= -0.5 and hi.z <= 0.5
    print('CHECK %s open=%d nonmanifold=%d zeroarea=%d tris=%d inside=%s bounds=%s..%s' % (
        o.name, open_e, nonman, zero, sum(len(p.vertices) - 2 for p in o.data.polygons), inside,
        tuple(round(c, 3) for c in lo), tuple(round(c, 3) for c in hi)))
    return open_e == 0 and nonman == 0 and zero == 0 and inside


def triangulate(o):
    bm = bmesh.new(); bm.from_mesh(o.data)
    bm.normal_update()
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.to_mesh(o.data); bm.free()


body = build()
objs = [body] + [c for c in body.children if c.type == 'MESH']
ok = all([check(o) for o in objs])     # 몸체는 원점 0 기준으로 다시 잼 (location은 오브젝트 변환이라 정점엔 없음)
print('ALLOK' if ok else 'CHECK FAILED')
if '--export' in ARGS:
    if not ok:
        print('EXPORT SKIPPED')
    else:
        for o in objs:
            triangulate(o)
        ns['finish'](body, KEY, KEY)          # 색 굽기 → Textures/Memorial/T_Memorial_BaseColor · ORM, 슬롯 Tex_Memorial
        ns['export'](body, KEY)               # SM_Memorial.fbx (몸체 + 빛 부품 자식)
        print('EXPORTED', os.path.join(ns['UNITY_MODELS'], 'SM_%s.fbx' % KEY))

if '--preview' in ARGS:
    os.makedirs(PREVIEW, exist_ok=True)
    scene = bpy.context.scene
    for o in bpy.context.view_layer.objects:
        o.hide_render = o not in objs
    for eng in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try:
            scene.render.engine = eng
            break
        except TypeError:
            pass
    scene.render.resolution_x, scene.render.resolution_y = 900, 760
    scene.view_settings.view_transform = 'Standard'
    for m, c, e in (('FX_FluorOrange', (1.0, 0.45, 0.1), 2.0), ('FX_FluorPurple', (0.78, 0.45, 1.0), 2.5), ('Window', (1.0, 0.82, 0.55), 2.0)):
        mm = bpy.data.materials.get(m)
        if mm and mm.node_tree:
            b = next(n for n in mm.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
            b.inputs['Emission Color'].default_value = (*c, 1); b.inputs['Emission Strength'].default_value = e
    world = bpy.data.worlds.new('MemW'); world.use_nodes = True
    bgn = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND')
    bgn.inputs['Color'].default_value = (0.035, 0.03, 0.028, 1)
    scene.world = world
    sun = bpy.data.objects.new('MemSun', bpy.data.lights.new('MemSun', 'SUN'))
    sun.data.energy = 3.2; sun.data.color = (1, 0.86, 0.66)
    sun.rotation_euler = U2B((0, -0.53, -0.85)).to_track_quat('-Z', 'Y').to_euler()
    scene.collection.objects.link(sun)
    cam = bpy.data.objects.new('MemCam', bpy.data.cameras.new('MemCam')); cam.data.lens = 50
    scene.collection.objects.link(cam); scene.camera = cam
    for label, yaw, pitch, dist in (('front', 25, 28, 2.5), ('turn90', 110, 22, 2.5), ('close', 10, 38, 1.25)):
        c = Vector(body.location) + U2B((0, -0.02, 0))
        y, p = math.radians(yaw), math.radians(pitch)
        cam.location = c + U2B((dist * math.sin(y) * math.cos(p), dist * math.sin(p), dist * math.cos(y) * math.cos(p)))
        cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = os.path.join(PREVIEW, 'memorial_%s.png' % label)
        bpy.ops.render.render(write_still=True)
    print('PREVIEW', PREVIEW)
