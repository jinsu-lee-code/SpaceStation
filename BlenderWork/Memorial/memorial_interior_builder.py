# 14-7c 추모관 내부 템플릿 (서사판, 사용자 결정 2026-11-30 — 시안 '가 기억의 불 광장'): 1칸, 원점 = 칸 가운데, Unity 좌표.
#   외형 지붕 광장을 그대로 키운 방 — 가운데 두 단 받침 위 불 그릇 (꺼지지 않는 불 = INT_Memorial_Flame 따로) · 둥근 천창 + 둘레 등,
#   (아래 좌표는 +z 쪽에 이름 벽을 두고 적은 뒤 run()이 방 전체를 180° 돌림 — 외형처럼 뒤 = −z, 정문 = +z)
#   뒤 (문 없는 닫힌 면) = 다섯 면 이어진 이름 벽 (판마다 실행 중 6명 = 30명, 발치 촛불 선반 · 꽃다발, 위 머리 판 = 제목 · '그리고 n명 더'),
#   바닥 = 받침 둘레 연보라 고리 + 방사 줄눈 (둘레 바닥은 보통 바닥 — 위아래 장치 자리), 등받이 없는 돌 벤치 2 (불을 봄),
#   오른쪽 앞 구석 = 방명록 받침 + 헌화용 꽃 바구니, 왼쪽 앞 구석 = 위아래 이동 장치 빈 바닥, 옆 벽 등 2.
#   교회 예배당처럼 보이지 않게 (사용자 2026-11-30): 줄지은 의자 · 가운데 통로 깔개 없음 — 서서 둘러보는 추모 공간.
# 기본 방 빌더 그대로 (docs/modeling/05-interior-templates.md 7-8 · 00-checklist): Interior_NewBasic.blend 텍스트 int_common + furn_common로 짓고
#   INT_Memorial_Shell (충돌) · _Soft (작은 소품 · 방석, 충돌 없음) · _Flame (불꽃, 따로) → SM_Interior_Memorial.fbx (nb 내보내기 설정).
# 실행 (Interior_NewBasic.blend는 열기만 — 저장하지 않음):
#   blender -b BlenderWork/Interior_NewBasic.blend --factory-startup -P BlenderWork/Memorial/memorial_interior_builder.py -- [--export] [--preview <폴더>]
import bpy, bmesh, math, os, sys
from mathutils import Vector

ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
FBX = os.path.join(ROOT, 'SpaceStation', 'Assets', '_Project', 'Art', 'Models', 'Interior', 'SM_Interior_Memorial.fbx')


def _show(lc):   # 숨긴 레이어 컬렉션이 있으면 join이 조용히 실패 (7-8)
    lc.exclude = False; lc.hide_viewport = False; lc.collection.hide_viewport = False
    for c_ in lc.children:
        _show(c_)


for c_ in bpy.context.view_layer.layer_collection.children:
    _show(c_)

g = globals()
exec(bpy.data.texts['int_common'].as_string(), g)
g['FURN'] = {'body': 'Hull', 'cushion': 'Paint', 'line': 'Accent', 'dark': 'HullDark', 'metal': 'Metal', 'light': 'Light'}
exec(bpy.data.texts['furn_common'].as_string(), g)
COLL = 'INT_Memorial'
g['COLL'] = COLL

F = -1.3
CEIL = F + 3.6
H = 3.2
SW, JAMB = 1.6, 0.06
CZ = 0.2                     # 받침 · 불 · 천창 가운데 (z)
AZ, AR = 0.25, 2.85          # 이름 벽 호 가운데 · 반지름
THETAS = (-48.0, -24.0, 0.0, 24.0, 48.0)
ANCHORS = {}


def flame_lathe(name, prof, cx, cy, cz, m, segs=16):
    bm = bmesh.new()
    rings = []
    for (r, h) in prof:
        rings.append([bm.verts.new((cx + r * math.cos(2 * math.pi * i / segs), cy + h, cz + r * math.sin(2 * math.pi * i / segs))) for i in range(segs)])
    for a in range(len(rings) - 1):
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((rings[a][i], rings[a][j], rings[a + 1][j], rings[a + 1][i]))
    bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
    to_blender(bm)
    o = new_obj(name, bm, m)
    for p in o.data.polygons:
        p.use_smooth = True
    return o


def votive(soft, x, z, y, n=3, spread=0.12, seed=0):
    for k in range(n):
        cx = x + (k - (n - 1) / 2) * spread
        h = 0.06 + 0.03 * ((k + seed) % 2)
        soft.append(cyl('MM_Candle', cx, z, 0.024, y - 0.005, y + h, 'Paper', segs=10))
        soft.append(blob('MM_CandleFlame', cx, y + h + 0.024, z, 0.012, 0.022, 0.012, 'Molten', seed=k, subdiv=2, jitter=0.0))


def bouquet(soft, x, y, z, yaw, seed=0):
    # 내려놓은 꽃다발 (소품 — 화분 식물이 아니라 PlantSpot 아님): 줄기 묶음 · 싼 종이 · 꽃 다섯
    d = Vector((math.sin(math.radians(yaw)), 0, math.cos(math.radians(yaw))))
    a = Vector((x, y + 0.028, z)) - d * 0.13
    b = Vector((x, y + 0.028, z)) + d * 0.08
    soft.append(pipe('MM_Stems', tuple(a), tuple(b), 0.022, 'Plant', segs=8))
    soft.append(obox('MM_Wrap', x, y + 0.036, z, 0.11, 0.05, 0.15, 'Paper', ry=yaw))
    side = Vector((d.z, 0, -d.x))
    for k in range(5):
        p = b + side * ((k - 2) * 0.034) + d * (0.04 + 0.015 * (k % 2)) + Vector((0, 0.022 * (k % 2), 0))
        soft.append(blob('MM_Bloom', p.x, p.y + 0.02, p.z, 0.038, 0.032, 0.038, ('PropYellow', 'Paint', 'Paper')[(k + seed) % 3], seed=k + seed, subdiv=2))


def name_wall(parts, soft):
    for i, th in enumerate(THETAS):
        a = math.radians(th)
        c = Vector((AR * math.sin(a), 0, AZ + AR * math.cos(a)))
        n = Vector((-math.sin(a), 0, -math.cos(a)))     # 방 쪽
        lift = 0.004 * (i % 2)                          # 이웃 판과 윗면 · 갓돌 높이 엇갈림 (같은 평면 피함)

        def at(off_n, y, size, m, name, lst=parts):
            q = c + n * off_n
            lst.append(obox(name, q.x, y, q.z, size[0], size[1], size[2], m, ry=th))
        at(-0.07, F + 1.42 + lift / 2, (1.16, 2.86 + lift, 0.16), 'HullDark', 'MM_Stele')              # 판 몸 (F − 0.01 ~ F + 2.85, 앞면 = c + n 0.01)
        at(0.012, F + 1.72, (0.98, 1.36, 0.01), 'ScreenDark', 'MM_NamePanel')                         # 이름 판 (실행 중 6명)
        at(-0.07, F + 2.89 + lift, (1.2, 0.08, 0.22), 'Hull', 'MM_SteleCap')                          # 갓돌
        at(0.012, F + 2.5, (0.98, 0.035, 0.012), 'Accent', 'MM_SteleLine')                            # 연보라 줄
        at(0.155, F + 0.82 + lift, (1.0, 0.05, 0.3), 'Hull', 'MM_Ledge')                              # 촛불 선반
        at(0.055, F + 0.4 + lift / 2, (0.96, 0.82 + lift, 0.1), 'HullDark', 'MM_LedgeBody')
        q = c + n * 0.2
        top = F + 0.845 + lift
        votive(soft, q.x, q.z, top, n=2 + (i % 2), seed=i)
        if i in (0, 2, 4):
            side = Vector((math.cos(a), 0, -math.sin(a)))
            p = q + side * (0.3 if i != 2 else -0.3)
            bouquet(soft, p.x, top, p.z, th + 90, seed=i)
        ANCHORS.setdefault('panels', []).append((tuple(round(v, 4) for v in (c + n * 0.0185 + Vector((0, F + 1.72, 0)))), tuple(round(v, 4) for v in n)))
    # 가운데 판 위 머리 판 (제목 · 총 수 — 실행 중 글자)
    parts.append(box('MM_TitleBack', -1.3, 1.3, F + 2.965, F + 3.34, 2.98, H + 0.01, 'HullDark'))
    parts.append(box('MM_TitlePanel', -1.2, 1.2, F + 3.0, F + 3.3, 2.968, 2.985, 'ScreenDark'))
    parts.append(box('MM_TitleLine', -1.31, 1.31, F + 2.94, F + 2.975, 2.965, H + 0.005, 'Accent'))   # 가운데 갓돌 윗면 (F + 2.93)과 1 cm 띄움
    ANCHORS['title'] = (0.0, round(F + 3.2, 4), 2.9655)
    ANCHORS['foot'] = (0.0, round(F + 3.065, 4), 2.9655)


def floor_plaza(parts):
    # 받침 둘레 연보라 고리 + 바깥 짙은 고리 줄눈 + 방사 줄눈 8 (r 1.3 ~ 2.15). 그 밖 바닥은 보통 바닥 (위아래 장치 · 벽 소품 자리)
    parts.append(ring('MM_FloorRing', 0.0, CZ, 1.12, 1.2, F - 0.002, F + 0.006, 'Accent', segs=64))
    parts.append(ring('MM_FloorGroove', 0.0, CZ, 2.15, 2.19, F - 0.002, F + 0.0042, 'HullDark', segs=64))
    for k in range(8):
        a = math.radians(22.5 + 45 * k)
        r0, r1 = 1.3, 2.13
        cx, cz = (r0 + r1) / 2 * math.sin(a), CZ + (r0 + r1) / 2 * math.cos(a)
        parts.append(obox('MM_FloorRay', cx, F + 0.0011, cz, 0.02, 0.0062, r1 - r0, 'HullDark', ry=math.degrees(a)))


def dais(parts, flame):
    parts.append(cyl('MM_Dais1', 0.0, CZ, 1.0, F - 0.01, F + 0.13, 'Hull', segs=64))
    parts.append(ring('MM_DaisLine', 0.0, CZ, 0.99, 1.012, F + 0.06, F + 0.09, 'Accent', segs=64))
    parts.append(cyl('MM_Dais2', 0.0, CZ, 0.72, F + 0.12, F + 0.26, 'HullDark', segs=64))
    b = F + 0.26
    parts.append(cyl('MM_BowlFoot', 0.0, CZ, 0.3, b - 0.01, b + 0.08, 'HullDark', segs=32, r_top=0.24))
    parts.append(cyl('MM_BowlStem', 0.0, CZ, 0.1, b + 0.07, b + 0.62, 'Hull', segs=24))
    parts.append(cyl('MM_Bowl', 0.0, CZ, 0.16, b + 0.6, b + 0.82, 'Hull', segs=48, r_top=0.46))
    parts.append(ring('MM_BowlRim', 0.0, CZ, 0.42, 0.48, b + 0.8, b + 0.86, 'Accent', segs=48))
    parts.append(cyl('MM_Coal', 0.0, CZ, 0.425, b + 0.8, b + 0.83, 'HullDark', segs=48))
    # 꺼지지 않는 불 = 갈래 넷 (가운데 큰 물방울 + 둘레 작은 셋, 높이 · 굵기 엇갈림) — 한 덩어리 큰 원뿔은 게임에서 주황 고깔처럼 보였음 (플레이 확인 2026-11-30).
    #   실행 중 MemorialRoom이 밑동을 축으로 살랑이게 함
    tongue = [(0.03, 0.0), (0.075, 0.035), (0.092, 0.08), (0.088, 0.13), (0.07, 0.185), (0.043, 0.24), (0.018, 0.29), (0.004, 0.32)]
    flame.append(flame_lathe('MM_Flame', tongue, 0.0, b + 0.82, CZ, 'Molten', segs=18))
    for k, (ang, s) in enumerate(((30.0, 0.62), (150.0, 0.52), (270.0, 0.57))):
        a = math.radians(ang)
        flame.append(flame_lathe('MM_FlameSide', [(r * s, h * s) for (r, h) in tongue], 0.065 * math.cos(a), b + 0.825 + 0.003 * k, CZ + 0.065 * math.sin(a), 'Molten', segs=14))
    ANCHORS['flame'] = (0.0, round(b + 1.05, 4), CZ)


def skylight(parts, glass):
    r = 1.3
    glass.append(cyl('MM_SkyGlass', 0.0, CZ, r, CEIL - 0.016, CEIL - 0.008, 'Window', segs=48))
    parts.append(frustum_ring('MM_SkyFrame', 0.0, CZ, r + 0.12, r + 0.18, r, r - 0.04, CEIL - 0.1, CEIL + 0.02, 'HullDark'))
    parts.append(frustum_ring('MM_LampHouse', 0.0, CZ, 1.74, 1.8, 1.55, 1.5, CEIL - 0.07, CEIL + 0.02, 'HullDark'))
    parts.append(ring('MM_Lamp', 0.0, CZ, 1.58, 1.71, CEIL - 0.08, CEIL - 0.07, 'Light', segs=64))


def guestbook(parts, soft):
    # 방명록 받침 (오른쪽 앞 구석, 방 가운데를 봄) + 헌화용 꽃 바구니
    x, z = 2.7, -2.25
    yaw = math.degrees(math.atan2(0.0 - x, CZ - z))
    parts.append(cyl('MM_BookFoot', x, z, 0.22, F - 0.01, F + 0.04, 'HullDark', segs=20))
    parts.append(cyl('MM_BookPost', x, z, 0.045, F + 0.03, F + 0.97, 'HullDark', segs=12))
    parts.append(obox('MM_BookDesk', x, F + 1.0, z, 0.55, 0.05, 0.4, 'Hull', rx=18, ry=yaw))
    lx, lz = x + math.sin(math.radians(yaw)) * 0.0, z
    soft.append(obox('MM_Book', lx, F + 1.037, lz, 0.42, 0.02, 0.3, 'Paper', rx=18, ry=yaw))
    soft.append(obox('MM_BookSpine', lx, F + 1.045, lz, 0.012, 0.012, 0.3, 'Paint', rx=18, ry=yaw))
    bx, bz = 2.25, -2.75
    parts.append(cyl('MM_Basket', bx, bz, 0.24, F - 0.01, F + 0.34, 'Crate', segs=20, r_top=0.29))
    parts.append(ring('MM_BasketRim', bx, bz, 0.27, 0.3, F + 0.32, F + 0.37, 'Paint', segs=20))
    for k in range(7):
        a = math.radians(51.4 * k + 10)
        bouquet(soft, bx + 0.11 * math.cos(a), F + 0.33, bz + 0.11 * math.sin(a), 51.4 * k + 100, seed=k)


def wall_lantern(parts, sx, z):
    # 옆 벽 등 (벽 받침 · 팔 · 빛 상자 · 갓)
    x = sx * H
    y = F + 2.1
    parts.append(box('MM_LanternBack', min(x + sx * 0.01, x - sx * 0.05), max(x + sx * 0.01, x - sx * 0.05), y - 0.25, y + 0.25, z - 0.1, z + 0.1, 'HullDark'))
    cx = x - sx * 0.2
    parts.append(box('MM_LanternArm', min(x - sx * 0.04, cx), max(x - sx * 0.04, cx), y + 0.13, y + 0.15, z - 0.015, z + 0.015, 'HullDark'))
    parts.append(box('MM_LanternGlass', cx - 0.075, cx + 0.075, y - 0.11, y + 0.11, z - 0.075, z + 0.075, 'Light'))
    parts.append(box('MM_LanternCap', cx - 0.1, cx + 0.1, y + 0.105, y + 0.155, z - 0.1, z + 0.1, 'HullDark'))
    parts.append(box('MM_LanternFoot', cx - 0.09, cx + 0.09, y - 0.135, y - 0.105, z - 0.09, z + 0.09, 'HullDark'))


def build():
    shell = box('MM_Out', -H - 0.2, H + 0.2, F - 0.3, CEIL + 0.3, -H - 0.2, H + 0.2, 'Hull')
    cut(shell, box('MM_Cav', -H, H, F, CEIL, -H, H, 'Hull'))
    for s_ in (-1, 1):                                  # 문 자리 3 (+x · −x · −z), +z = 이름 벽 (닫힌 면)
        x0, x1 = sorted((s_ * (H - 0.1), s_ * (H + 0.6)))
        cut(shell, box('MM_HoleX', x0, x1, F - 0.25, CEIL + 0.25, -SW + JAMB, SW - JAMB, 'Hull'))
    cut(shell, box('MM_HoleZ', -SW + JAMB, SW - JAMB, F - 0.25, CEIL + 0.25, -H - 0.6, -H + 0.1, 'Hull'))
    if g.get('PREVIEW_OPEN'):
        cut(shell, box('MM_PvTop', -H - 1, H + 1, CEIL - 0.01, CEIL + 1, -H - 1, H + 1, 'Hull'))
    parts, soft, glass, flame = [shell], [], [], []
    name_wall(parts, soft)
    floor_plaza(parts)
    dais(parts, flame)
    if not g.get('PREVIEW_OPEN'):
        skylight(parts, glass)
    # 불 둘레 휜 돌 벤치 2 (앞 대각선, 등받이 없음, 불을 보고 앉음) — 문 앞 길 (문 가운데 ±0.8 · 안 1.8 m) · 왼쪽 앞 구석 (위아래 장치 2.04 m 네모) 밖
    for k, (d0, d1) in enumerate(((205.0, 245.0), (295.0, 335.0))):
        e1_arc_bench(parts, soft, 'MB%d_' % k, 0.0, CZ, 1.42, d0, d1, F, depth=0.44, back=False, face_in=True)
    for sx in (-1, 1):
        wall_lantern(parts, sx, 2.6)
    guestbook(parts, soft)
    out = [join(parts, 'INT_Memorial_Shell'), join(soft, 'INT_Memorial_Soft'), join(flame, 'INT_Memorial_Flame')]
    if glass:
        out.append(join(glass, 'INT_Memorial_Glass'))
    return out


def run():
    for o in list(bpy.data.objects):
        if o.name.startswith(('MM_', 'MB', 'INT_Memorial')):
            bpy.data.objects.remove(o, do_unlink=True)
    for m in ('Hull', 'HullDark', 'Accent', 'Paint', 'Light', 'Molten', 'ScreenDark', 'Window', 'Paper', 'Plant', 'PropYellow', 'Crate', 'Metal'):
        mat(m)
    ANCHORS.clear()
    objs = build()
    # 외형과 같은 방향: 외형은 이름 벽 · 비석이 뒤 (−z), 정문 = 앞 (+z) → 위에서 +z 쪽에 지은 방을 세로축으로 180° 돌림
    #   (Unity (x, z) → (−x, −z) = Blender z축 180°). 문 자리 = ±x · +z, 닫힌 면 = −z, 들어오는 자리 = 앞 (+z)에서 −z를 봄.
    from mathutils import Matrix
    for o in objs:
        o.data.transform(Matrix.Rotation(math.pi, 4, 'Z'))
        o.data.update()
    for key in ('title', 'foot', 'flame'):
        x, y, z = ANCHORS[key]
        ANCHORS[key] = (round(-x, 4) + 0.0, y, round(-z, 4) + 0.0)
    ANCHORS['panels'] = [((round(-c[0], 4) + 0.0, c[1], round(-c[2], 4) + 0.0), (round(-n[0], 4) + 0.0, n[1], round(-n[2], 4) + 0.0)) for (c, n) in ANCHORS['panels']]
    for o in objs:
        if o.name in ('INT_Memorial_Shell', 'INT_Memorial_Glass'):
            clean(o)
            for p in o.data.polygons:
                p.use_smooth = False
        else:
            bm = bmesh.new(); bm.from_mesh(o.data)
            bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
            bm.to_mesh(o.data); bm.free()
    return objs


objs = run()
ok = True
for o in objs:
    r = check(o.name)
    vs = [o.matrix_world @ v.co for v in o.data.vertices]
    xs = [-v.x for v in vs]; ys = [v.z for v in vs]; zs = [-v.y for v in vs]
    inside = min(xs) >= -H - 0.21 and max(xs) <= H + 0.21 and min(zs) >= -H - 0.21 and max(zs) <= H + 0.21 and min(ys) >= F - 0.31 and max(ys) <= CEIL + 0.31
    print('CHECK %s faces=%d open=%d nonmanifold=%d inverted=%d inside=%s' % (o.name, r[0], r[1], r[2], r[3], inside))
    if o.name == 'INT_Memorial_Shell' or o.name == 'INT_Memorial_Glass':
        ok = ok and r[1] == 0 and r[2] == 0 and r[3] == 0 and inside
    else:
        ok = ok and r[3] == 0 and inside
print('TRIS', sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons))
print('ANCHORS', ANCHORS)
print('ALLOK' if ok else 'CHECK FAILED')

if '--export' in ARGS:
    if not ok:
        print('EXPORT SKIPPED')
    else:
        for o in bpy.context.view_layer.objects:
            o.select_set(o in objs)
        bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                                 bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE')
        print('EXPORTED', FBX)

if '--preview' in ARGS:
    # 미리보기 (재질 색 = nb_preview 표 + 추모관 연보라, EEVEE): 눈높이 · 앞 구석 · 천장 걷은 위
    out_dir = ARGS[ARGS.index('--preview') + 1]
    os.makedirs(out_dir, exist_ok=True)
    COLORS = {'Hull': (0.62, 0.64, 0.68), 'HullDark': (0.16, 0.17, 0.19), 'Metal': (0.45, 0.47, 0.5), 'Crate': (0.42, 0.26, 0.12),
              'Plant': (0.1, 0.36, 0.08), 'ScreenDark': (0.006, 0.008, 0.014), 'Molten': (1.0, 0.42, 0.06), 'Light': (1.0, 0.85, 0.6),
              'Window': (0.01, 0.015, 0.04), 'Accent': (0.62, 0.5, 0.86), 'Paint': (0.42, 0.33, 0.62), 'Paper': (0.86, 0.82, 0.72),
              'PropYellow': (0.89, 0.6, 0.03)}
    EMIT = {'Light': 3.0, 'Molten': 5.0, 'Accent': 0.6}
    scene = bpy.context.scene
    for eng in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try:
            scene.render.engine = eng
            break
        except TypeError:
            pass
    scene.render.resolution_x, scene.render.resolution_y = 1200, 800
    scene.view_settings.view_transform = 'Standard'
    world = bpy.data.worlds.new('MemW'); world.use_nodes = True
    next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND').inputs['Color'].default_value = (0.02, 0.02, 0.025, 1)
    scene.world = world
    cam = bpy.data.objects.new('MemCam', bpy.data.cameras.new('MemCam')); cam.data.clip_start = 0.02
    scene.collection.objects.link(cam); scene.camera = cam

    def colorize():
        for m in bpy.data.materials:
            c = COLORS.get(m.name)
            if not c:
                continue
            m.use_nodes = True
            b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
            b.inputs['Base Color'].default_value = (*c, 1)
            b.inputs['Roughness'].default_value = 0.6
            b.inputs['Metallic'].default_value = 0.3 if m.name in ('Hull', 'HullDark', 'Metal') else 0.0
            e = EMIT.get(m.name, 0.0)
            b.inputs['Emission Color'].default_value = (*c, 1)
            b.inputs['Emission Strength'].default_value = e

    lights = []

    def R(p):   # 아래 자리는 돌리기 전 (+z 이름 벽) 기준으로 적음 → 돌린 방에 맞춤
        return (-p[0], p[1], -p[2])

    def add_light(pos, energy, color, radius=0.1):
        L = bpy.data.objects.new('MemPL', bpy.data.lights.new('MemPL', 'POINT'))
        L.data.energy = energy; L.data.color = color; L.data.shadow_soft_size = radius
        L.location = U(*R(pos))
        scene.collection.objects.link(L)
        lights.append(L)

    def shoot(name, cam_u, tgt_u, lens):
        cam.data.lens = lens
        c, t = U(*R(cam_u)), U(*R(tgt_u))
        cam.location = c
        cam.rotation_euler = (t - c).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = os.path.join(out_dir, name + '.png')
        bpy.ops.render.render(write_still=True)

    def only(objs_):
        for o in bpy.context.view_layer.objects:
            o.hide_render = o.type == 'MESH' and o not in objs_

    colorize()
    only(objs)
    add_light((0, F + 3.2, CZ), 220, (1.0, 0.9, 0.78), 1.0)
    add_light(R(ANCHORS['flame']), 60, (1.0, 0.55, 0.2), 0.1)
    add_light((0, F + 2.6, 2.2), 70, (1.0, 0.85, 0.65), 0.6)
    add_light((2.2, F + 2.7, -2.2), 50, (0.9, 0.92, 1.0), 0.5)
    add_light((-2.2, F + 2.7, -2.2), 50, (0.9, 0.92, 1.0), 0.5)
    shoot('int_eye', (-0.3, F + 1.65, -2.6), (0.0, F + 1.4, 3.2), 16)
    shoot('int_wall', (0.9, F + 1.65, 0.9), (-0.3, F + 1.7, 3.1), 20)
    shoot('int_corner', (-0.9, F + 1.65, 1.3), (2.5, F + 0.8, -2.5), 20)
    g['PREVIEW_OPEN'] = True
    objs2 = run()
    colorize()
    only(objs2)
    add_light((0, F + 6.0, 0), 800, (1.0, 0.95, 0.9), 2.0)
    shoot('int_top', (0.0, F + 10.5, -6.0), (0.0, F, 0.4), 24)
    print('PREVIEW', out_dir)
