# BlenderWork/Tools/window_add.py — 기본 방 바깥 창 늘리기 (2026-12-06, 사용자 "8곳 + 학교 · 행정 관제소" · "기능이 보이는 창")
# 빌더마다 WIN_WALLS · WIN_CEIL 줄과 창 넣는 몇 줄 (표시 "WIN1206")을 넣어 다시 짓고 → 비다양체 · 같은 평면 검사 (옛 FBX와 견줌)
# → FBX 내보내기 (transit_clear · nb_run과 같은 설정) → .blend 저장. 창은 int_common wall_window · ceiling_window (벽 · 천장 앞에 붙이는 틀 + Window 유리).
#   blender -b BlenderWork/Interior_NewBasic.blend --factory-startup -P BlenderWork/Tools/window_add.py -- <spec.json> <fbx 폴더> [--dry] [--only 방,방]
#   spec = [{"room": "CommRelay", "key": "comm_builder", "anchor": "<이 줄 바로 앞에 넣음>", "walls": [[cx, cz, 안쪽 각, F+y0, F+y1, 폭, 창살, 창턱, 깊이, 틀]],
#            "ceil": [[cx, cz, 폭 x, 폭 z (, 틀 깊이, 틀 굵기)]], "what": "설명", ("atrium": true — 상업 구역 아트리움 유리를 Window로), ("glass_out": "<유리 목록이 없는 빌더의 out 끝>")}]
#   예전 기본 방 (Interior_Kit.blend, 2026-12-06 사용자 "기존 기본 모듈 창 늘리기"): "obj" = 조각 이름 (INT_Armor_ — FBX 이름과 다를 때),
#     "glass_mode": "object" (유리 조각이 없던 빌더 — 넣은 자리에서 INT_X_Glass를 만들고 정리) | "habitat" (거주: _common 함수 + run()에서 창 유리에 합침, "post_anchor"),
#     "ns" (int_common을 넣은 딕셔너리 이름), "exec_line" (int_common 줄이 다를 때)
import bpy, sys, io, contextlib, json, os, shutil, tempfile, traceback
args = sys.argv[sys.argv.index("--") + 1:]
SPEC = json.load(open(args[0], encoding="utf-8"))
FBX_DIR = args[1]
DRY = "--dry" in args
ONLY = set(args[args.index("--only") + 1].split(",")) if "--only" in args else None
TAG = "WIN1206"


def _show(lc):
    lc.exclude = False; lc.hide_viewport = False; lc.collection.hide_viewport = False
    for c_ in lc.children:
        _show(c_)


for c_ in bpy.context.view_layer.layer_collection.children:
    _show(c_)

OV = {}
exec(bpy.data.texts["overlap_check"].as_string(), OV)
EXEC = 'exec(bpy.data.texts["int_common"].as_string(), g)\n'
ATRIUM = [('CEIL + 0.84, s, AZ + 0.03, AZ + 0.045, "Glass"))', 'CEIL + 0.84, s, AZ + 0.03, AZ + 0.045, "Window"))'),
          ('CEIL + 0.84, -AZ, AZ, "Glass"))', 'CEIL + 0.84, -AZ, AZ, "Window"))'),
          ('0.02, "Glass", inward))', '0.02, "Window", inward))')]


def fmt(v):
    return repr(v) if isinstance(v, bool) else ("%.3f" % v if isinstance(v, float) else str(v))


for item in SPEC:
    room, key = item["room"], item["key"]
    if ONLY and room not in ONLY:
        continue
    t = bpy.data.texts[key]
    s = "\n".join(l for l in t.as_string().split("\n") if TAG not in l)
    exec_line = item.get("exec_line", EXEC)
    assert s.count(exec_line) == 1, key + ": int_common 줄을 못 찾음"
    walls = "[" + ", ".join("(" + ", ".join(fmt(v) for v in w) + ")" for w in item["walls"]) + "]"
    ceil = "[" + ", ".join("(" + ", ".join(fmt(v) for v in c) + ")" for c in item["ceil"]) + "]"
    head = ("WIN_WALLS = %s   # %s 바깥 창 (2026-12-06, 사용자 \"8곳 + 학교 · 행정 관제소\" · \"기능이 보이는 창\" · \"기존 기본 모듈 창 늘리기\"): (cx, cz, 방 안쪽 각, F+y0, F+y1, 유리 폭, 창살, 창턱, 틀 깊이, 틀 굵기) — %s\n"
            "WIN_CEIL = %s   # %s 천창 (cx, cz, 폭 x, 폭 z [, 틀 깊이, 틀 굵기]) — 천장 아랫면에 붙임\n") % (walls, TAG, item["what"], ceil, TAG)
    mode = item.get("glass_mode", "new_list" if "glass_out" in item else "list")
    if mode == "habitat":
        head += "WIN_GLASS = []   # %s 천창 유리 — run()에서 INT_Habitat_Glass에 합침\n" % TAG
    s = s.replace(exec_line, exec_line + head, 1)
    anchor = item["anchor"]
    assert s.count(anchor) == 1, key + ": 넣을 자리 줄이 하나가 아님 %d" % s.count(anchor)
    ns = item.get("ns")   # 빌더가 int_common을 다른 딕셔너리에 넣은 경우 (거주 = _common)
    ww = ns + '["wall_window"]' if ns else "wall_window"
    cw = ns + '["ceiling_window"]' if ns else "ceiling_window"
    gl = "WIN_GLASS" if mode == "habitat" else "glass"   # 거주는 모듈 목록 (함수 안 += 는 지역 변수가 되므로 아래에서 extend)
    block = ["    glass = []   # " + TAG] if mode in ("new_list", "object") else []
    block += ["    # 바깥 창 (2026-12-06): 벽 · 천장 앞에 붙이는 틀 + Window 유리 — 빈 벽 · 천장을 Unity에서 광선으로 재서 고름   # " + TAG,
              "    for _w in WIN_WALLS:   # " + TAG,
              "        _fr, _gl = %s(_w[0], _w[1], _w[2], F + _w[3], F + _w[4], _w[5], depth=_w[8], bar=_w[9], mullions=_w[6], sill=_w[7])   # %s" % (ww, TAG),
              "        parts += _fr   # " + TAG,
              ("        WIN_GLASS.extend(_gl)   # %s" % TAG if mode == "habitat" else "        glass += _gl   # %s" % TAG),
              "    for _c in WIN_CEIL:   # " + TAG,
              "        _fr, _gl = %s(_c[0], _c[1], _c[2], _c[3], CEIL, *_c[4:])   # %s" % (cw, TAG),
              "        parts += _fr   # " + TAG,
              ("        WIN_GLASS.extend(_gl)   # %s" % TAG if mode == "habitat" else "        glass += _gl   # %s" % TAG)]
    if mode == "object":   # 유리 조각이 없던 빌더: 여기서 바로 합치고 정리 (run()은 셸만 정리)
        block += ["    if glass:   # " + TAG,
                  "        clean(join(glass, \"INT_%s_Glass\"))   # %s" % (item.get("obj", room), TAG)]
    s = s.replace(anchor, "\n".join(block) + "\n" + anchor, 1)
    if mode == "habitat":
        post = item["post_anchor"]
        assert s.count(post) == 1, key + ": post 자리"
        pblock = ["    if WIN_GLASS:   # %s 천창 유리를 창 유리 조각에 합침" % TAG,
                  "        bpy.ops.object.select_all(action='DESELECT')   # " + TAG,
                  "        for _o in WIN_GLASS + [glass]:   # " + TAG,
                  "            _o.select_set(True)   # " + TAG,
                  "        bpy.context.view_layer.objects.active = glass   # " + TAG,
                  "        bpy.ops.object.join()   # " + TAG,
                  "        WIN_GLASS.clear()   # " + TAG]
        s = s.replace(post, post + "\n" + "\n".join(pblock), 1)
    if "glass_out" in item:
        go = item["glass_out"]
        new = go[:-1] + ", join(glass, \"INT_%s_Glass\")]" % room
        if new not in s:
            assert s.count(go) == 1, key + ": glass_out 자리"
            s = s.replace(go, new, 1)
    if item.get("atrium"):
        for a, b in ATRIUM:
            if a in s:
                assert s.count(a) == 1, key + ": 아트리움 " + a
                s = s.replace(a, b, 1)
    t.from_string(s)
    t.use_fake_user = True

    NAME = "INT_%s_" % item.get("obj", room)
    g = {"__name__": key}
    buf = io.StringIO()
    try:
        with contextlib.redirect_stdout(buf):
            exec(compile(s, key, "exec"), g)
    except Exception:
        print("BUILD FAIL", key, buf.getvalue()[-800:], traceback.format_exc()[-1500:])
        continue
    objs = sorted((o for o in bpy.data.objects if o.name.startswith(NAME)), key=lambda o: o.name)
    newp = {o.name: len(o.data.polygons) for o in objs}
    bad = []
    newov = {}
    for o in objs:
        if o.name.endswith(("_Sky", "_Curtain", "_Water", "_DialFace")) or "Bolt" in o.name:
            continue
        chk = g.get("check") or (g.get("_common") or {}).get("check")   # 거주 빌더는 int_common을 _common에 넣음
        r = chk(o.name) if chk else (0, 0, 0, 0)
        if r[1] or r[2] or r[3]:
            bad.append((o.name[len(NAME):], r))
        if o.name.endswith(("_Shell", "_Glass")):
            newov[o.name] = len(OV["overlaps"](o.name))
    print("CHECKBAD", room, bad)
    fbx = os.path.join(FBX_DIR, "SM_Interior_%s.fbx" % room)
    tmp = os.path.join(tempfile.gettempdir(), "win_old_%s.fbx" % room)
    shutil.copyfile(fbx, tmp)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=tmp)
    oldp, oldov = {}, {}
    for o in set(bpy.data.objects) - before:
        if o.type == 'MESH':
            base = o.name.split(".")[0]
            oldp[base] = len(o.data.polygons)
            if base.endswith(("_Shell", "_Glass")):
                oldov[base] = len(OV["overlaps"](o.name))
    for o in set(bpy.data.objects) - before:
        bpy.data.objects.remove(o, do_unlink=True)
    print("POLYS", room, {k[len(NAME):]: (oldp.get(k), v) for k, v in newp.items()}, "gone:", [k for k in oldp if k not in newp])
    print("OVERLAPS", room, {k[len(NAME):]: (oldov.get(k), v) for k, v in newov.items()})
    changed_other = [k for k, v in newp.items() if not k.endswith(("_Shell", "_Glass")) and oldp.get(k) != v]
    if changed_other:
        print("OTHER CHANGED", room, changed_other)
    if bad or DRY:
        print("NOT EXPORTED", room, "dry" if DRY else bad)
        continue
    for o in bpy.context.view_layer.objects:
        o.select_set(o in objs)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE')
    print("EXPORTED", room, fbx)
if not DRY:
    bpy.ops.wm.save_mainfile()
    print("SAVED", bpy.data.filepath)
