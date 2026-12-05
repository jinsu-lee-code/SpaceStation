# blender -b BlenderWork/Modules_Work.blend -P BlenderWork/Symbol/run_prism.py -- <preview|final> <렌더 출력 폴더>
# preview = 빌드 + 검사 + 렌더 (저장 안 함), final = Symbol_StellarPrism.blend로 따로 저장 → 빌드 → 확정 (굽기 · FBX · 저장) → 렌더.
# Modules_Work.blend (main · tycoon 공용)는 건드리지 않음 — 항성 프리즘은 타이쿤 전용 상징 모듈.
import bpy, sys, os, math, json, time
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
MODE, OUT = argv[0], argv[1]
SRC = os.path.join(os.path.dirname(os.path.abspath(__file__)), "prism_builder.py")   # 같은 폴더의 빌더 (BlenderWork/Symbol)
WORK_DIR = os.path.dirname(bpy.data.filepath)
t0 = time.time()

if MODE == "final":
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK_DIR, "Symbol_StellarPrism.blend"))
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)
for c in list(bpy.data.collections):
    bpy.data.collections.remove(c)

code = open(SRC, encoding="utf-8").read()
t = bpy.data.texts.get("prism_builder") or bpy.data.texts.new("prism_builder")
t.clear(); t.write(code)
EV = {}
exec(bpy.data.texts["evo_builder"].as_string(), EV)
exec(code, EV)
body = EV["build_stellar_prism"]()
chk = EV["sp_check"](body)
print("CHECK", json.dumps(chk, ensure_ascii=False))
print("BUILD_SEC", round(time.time() - t0, 1))

if MODE == "final":
    for tx in bpy.data.texts: tx.use_fake_user = True
    bpy.data.orphans_purge(do_local_ids=True, do_linked_ids=True, do_recursive=True)
    EV["NB"]["finalize"](EV["SP_KEY"], parts={"SpinOrbit_StellarPrism": "Orbit"})
    print("FINAL_SEC", round(time.time() - t0, 1))

# ── 미리보기 렌더 (Unity 방향으로 카메라를 정함: dir = Unity 좌표 카메라 쪽 방향) ──
sc = bpy.context.scene
for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
    try: sc.render.engine = eng; break
    except Exception: pass
sc.render.resolution_x, sc.render.resolution_y = 1000, 1150
try: sc.eevee.taa_render_samples = 48
except Exception: pass
w = bpy.data.worlds.new("PrevSpace"); sc.world = w; w.use_nodes = True
bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND"); bg.inputs[0].default_value = (0.006, 0.008, 0.022, 1); bg.inputs[1].default_value = 1.0
def light(name, e, col):
    l = bpy.data.lights.new(name, "SUN"); l.energy = e; l.color = col; o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); return o
so = light("PrevSun", 3.4, (1.0, 0.9, 0.78)); fo = light("PrevFill", 0.9, (0.6, 0.7, 1.0))
cam = bpy.data.cameras.new("PrevCam"); cam.lens = 50; co = bpy.data.objects.new("PrevCam", cam); sc.collection.objects.link(co); sc.camera = co
def U2B(v): return Vector((-v[0], -v[2], v[1]))
def shoot(name, target_u, dir_u, dist, lens=50):
    cam.lens = lens
    tg = U2B(target_u); d = U2B(Vector(dir_u).normalized())
    co.location = tg + d*dist
    co.rotation_euler = (tg - co.location).to_track_quat("-Z", "Y").to_euler()
    so.rotation_euler = (tg - (tg + d*10 + Vector((0, 0, 8)))).to_track_quat("-Z", "Y").to_euler()
    fo.rotation_euler = (tg - (tg - d*10 + Vector((0, 0, 6)))).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name); bpy.ops.render.render(write_still=True)
tag = "f" if MODE == "final" else "p"
shoot(f"{tag}_1_front_left.png", (2, 2.7, 2), (-1, 0.62, -1), 15.5)
shoot(f"{tag}_2_back_right.png", (2, 2.6, 2), (1, 0.4, 0.9), 15.0)
shoot(f"{tag}_3_top.png", (2, 0.6, 2), (-0.25, 1.6, -0.55), 11.0)
shoot(f"{tag}_4_gardens_front.png", (2, 0.4, 0.9), (-0.55, 0.75, -1), 5.0)
shoot(f"{tag}_5_gardens_left.png", (0.9, 0.4, 2), (-1, 0.8, 0.45), 5.0)
shoot(f"{tag}_6_crown.png", (2, 4.4, 2), (-1, 0.25, -0.8), 6.0)
print("RENDER_SEC", round(time.time() - t0, 1))
print("DONE")
