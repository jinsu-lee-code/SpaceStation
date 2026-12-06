# 항성 프리즘 내부 빌드 · 미리보기 (2026-12-05):
#   blender -b BlenderWork/Interior_Evo2.blend -P BlenderWork/Symbol/run_sp4.py -- <렌더 폴더> [샷 이름 …]
#   sp4_builder.py를 텍스트 블록 sp4_builder로 넣고 짓기 → 미리보기 렌더 (하늘 껍질 끔). 공용 텍스트 (int_common · evo_kit · evo2_kit · …)는 .blend 것 그대로 (체크리스트 237).
import bpy, sys, math, io, contextlib, traceback, time
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = args[0] if args else "C:/tmp/sp4"
SHOTS = args[1:]
SRC = bpy.path.abspath("//Symbol/sp4_builder.py")
src = open(SRC, encoding="utf-8").read()
t_ = bpy.data.texts.get("sp4_builder") or bpy.data.texts.new("sp4_builder")
t_.from_string(src); t_.use_fake_user = True
g = {"__name__": "sp4_builder"}
t0 = time.time()
buf = io.StringIO()
try:
    with contextlib.redirect_stdout(buf):
        exec(compile(src, "sp4_builder", "exec"), g)
except Exception:
    print(buf.getvalue()[-3000:])
    print(traceback.format_exc()[-4000:])
    raise SystemExit(1)
print("\n".join(l for l in buf.getvalue().splitlines() if l[:1].isupper())[-4000:])
print("BUILD s", round(time.time() - t0, 1))
NAME = "INT_EvoStellarPrism_"
objs = sorted((o for o in bpy.data.objects if o.name.startswith(NAME)), key=lambda o: o.name)
tri = {o.name[len(NAME):]: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs}
print("TRIS", sum(tri.values()), tri)

# ── 미리보기 재질 (새 재질 · 빛) ──
def emit(name, col, strength, alpha=1.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bs = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bs is None:
        for n in list(nt.nodes): nt.nodes.remove(n)
        bs = nt.nodes.new("ShaderNodeBsdfPrincipled"); out = nt.nodes.new("ShaderNodeOutputMaterial")
        nt.links.new(bs.outputs[0], out.inputs[0])
    bs.inputs["Base Color"].default_value = (*col, 1)
    bs.inputs["Emission Color"].default_value = (*col, 1)
    bs.inputs["Emission Strength"].default_value = strength
    if alpha < 1:
        bs.inputs["Alpha"].default_value = alpha
        try: m.surface_render_method = "BLENDED"
        except Exception: pass
    try: m.use_backface_culling = False
    except Exception: pass
def base(name, col, rough=0.5, metal=0.0):
    m = bpy.data.materials.get(name)
    if m is None or not m.use_nodes:
        return
    bs = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bs is None:
        return
    for l in list(bs.inputs["Base Color"].links):
        m.node_tree.links.remove(l)
    bs.inputs["Base Color"].default_value = (*col, 1); bs.inputs["Roughness"].default_value = rough; bs.inputs["Metallic"].default_value = metal
for nm_, c_, r_, mt_ in (("Evo4Lawn", (0.05, 0.13, 0.2), 0.85, 0.0), ("Evo4Wall", (0.15, 0.14, 0.44), 0.3, 0.3), ("Evo4Deck", (0.24, 0.2, 0.44), 0.3, 0.25),
                         ("Evo4Low", (0.06, 0.05, 0.14), 0.35, 0.3), ("Evo4Trim", (0.84, 0.88, 0.98), 0.28, 0.45), ("Evo4Stone", (0.62, 0.65, 0.78), 0.6, 0.0),
                         ("Evo4Cyan", (0.45, 0.9, 1.0), 0.3, 0.0)):
    base(nm_, c_, r_, mt_)
emit("Evo4Petal", (0.55, 0.48, 1.0), 1.0, 0.22)
emit("Evo4Sun", (1.0, 0.8, 0.45), 25.0)
emit("Light", (1.0, 0.8, 0.45), 6.0)
emit("Evo3Prism", (0.82, 0.93, 1.0), 0.6, 0.35)
emit("Evo2ClearGlass", (0.85, 0.92, 1.0), 0.0, 0.15)
emit("Evo4Galaxy", (0.08, 0.1, 0.35), 0.6)
for i, c in enumerate([(1, 0.22, 0.22), (1, 0.58, 0.12), (1, 0.94, 0.22), (0.3, 1, 0.38), (0.25, 0.62, 1), (0.42, 0.32, 1), (0.82, 0.38, 1)]):
    emit("Evo3Rainbow%d" % i, c, 3.0)

for o in bpy.data.objects:
    if o.type == "MESH" and not o.name.startswith(NAME):
        o.hide_render = True
for nm in ("Sky", "LakeHit"):
    o = bpy.data.objects.get(NAME + nm)
    if o: o.hide_render = True

sc = bpy.context.scene
for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
    try:
        sc.render.engine = eng; break
    except Exception:
        pass
sc.render.resolution_x, sc.render.resolution_y = 1280, 800
try: sc.eevee.taa_render_samples = 32
except Exception: pass
w = bpy.data.worlds.new("SP4World"); sc.world = w; w.use_nodes = True
bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND"); bg.inputs[0].default_value = (0.02, 0.025, 0.06, 1); bg.inputs[1].default_value = 1.4
for o in [o for o in bpy.data.objects if o.type in ("LIGHT", "CAMERA")]:
    bpy.data.objects.remove(o, do_unlink=True)
def U(x, y, z): return Vector((-x, -z, y))
def light(n, e, col, rot):
    l = bpy.data.lights.new(n, "SUN"); l.energy = e; l.color = col; o = bpy.data.objects.new(n, l); sc.collection.objects.link(o); o.rotation_euler = rot
light("Key", 2.4, (1.0, 0.9, 0.8), (math.radians(35), 0, math.radians(160))); light("Fill", 0.9, (0.6, 0.7, 1.0), (math.radians(60), 0, math.radians(-30)))
pl = bpy.data.lights.new("SunPt", "POINT"); pl.energy = 400000; pl.color = (1.0, 0.82, 0.55); po = bpy.data.objects.new("SunPt", pl); sc.collection.objects.link(po); po.location = U(16, 48.78, 16)
cam = bpy.data.cameras.new("Cam"); co = bpy.data.objects.new("Cam", cam); sc.collection.objects.link(co); sc.camera = co
cam.clip_start = 0.05; cam.clip_end = 500
def shoot(name, eye, target, lens=24):
    if SHOTS and name not in SHOTS:
        return
    cam.lens = lens; co.location = U(*eye); co.rotation_euler = (U(*target) - U(*eye)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = OUT + "/" + name + ".png"; bpy.ops.render.render(write_still=True)
    print("SHOT", name)
E = 1.6; F = -1.3; HY = g["HALL_Y"]; DY = g["DECK_Y"]
shoot("o1_over", (-40, 55, -34), (16, 8, 16), 26)
shoot("o2_side", (16, 14, -52), (16, 20, 16), 26)
shoot("s1_shore", (5.5, F + E, 1.0), (16, 6, 16), 20)
shoot("s2_bridge", (8.5, -0.2 + E, 8.5), (16, 9, 16), 18)
shoot("s3_hall", (16 - 6.0, HY + E, 16 - 3.0), (16, 6, 16), 16)
shoot("s4_hall_up", (16 + 4.6, HY + E, 16 + 3.4), (16, 26, 16), 14)
shoot("s5_garden", (16, HY + 0.5 + E, 16 - 7.0), (16, 8, 16 + 4), 18)
shoot("s6_deck", (16 + 2.6, DY + E, 16 - 1.4), (16 - 6, DY - 30, 16 - 12), 18)
shoot("s7_deck_sun", (16 + 2.8, DY + E, 16 + 1.0), (16, DY + 4.5, 16), 16)
shoot("s8_lane", (16 + 14 * math.cos(math.radians(-118)), F - 0.35 + 1.04, 16 + 14 * math.sin(math.radians(-118))), (16 + 14 * math.cos(math.radians(-80)), 0.8, 16 + 14 * math.sin(math.radians(-80))), 18)
shoot("c1_city", (16 - 7.0, 3.4 + E, 16 - 2.2), (16 - 14, 3.0, 16 + 1.5), 20)
shoot("c2_maze", (16 + 9, 22, 16 - 7), (16 + 12, 2.5, 16), 24)
shoot("c3_stars", (16 + 1.8, 2.4 + E, 16 - 6.5), (16, 3.0, 16 - 15), 20)
shoot("c4_terrace", (16, 3.4 + E, 16 - 15.2), (16, 22, 16 - 9), 18)
shoot("c5_deckout", (16 - 1.2, DY + E, 16 - 2.4), (16 - 8, DY - 9, 16 - 22), 22)
shoot("c6_forest", (16, 2.2 + E, 16 + 6.0), (16, 3.5, 16 + 14), 20)
print("DONE")
