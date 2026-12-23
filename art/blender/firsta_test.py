# Test render of the First person A weigh station: looking down the lane from behind the flick spoon.
# Run: blender -b --factory-startup --python firsta.py -- <out.png> <flat|soft>
import bpy, bmesh, math, sys
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = argv[0]
VARIANT = argv[1] if len(argv) > 1 else "flat"
CAM_X = float(argv[2]) if len(argv) > 2 else 0.0

# Turns a #rrggbb hex into a linear RGBA tuple for object colours.
def col(h):
    h = h.lstrip("#")
    out = []
    for i in (0, 2, 4):
        c = int(h[i:i + 2], 16) / 255
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return (*out, 1.0)

# Clears the default scene.
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

# Adds a box between two corners.
def box(name, x0, x1, y0, y1, z0, z1, color):
    bpy.ops.mesh.primitive_cube_add(location=((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
    o = bpy.context.object
    o.name = name
    o.scale = ((x1 - x0) / 2, (y1 - y0) / 2, (z1 - z0) / 2)
    o.color = col(color)
    return o

# Adds a sphere.
def ball(loc, r, color, scale=(1, 1, 1)):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=loc, segments=24, ring_count=12)
    o = bpy.context.object
    o.scale = scale
    o.color = col(color)
    return o

# Adds a nug: a cluster of green lumps with orange hairs.
def nug(at, s=1.0):
    x, y, z = at
    ball((x, y, z), 0.045 * s, "#6cbf4f", (1, 1, 0.85))
    ball((x - 0.03 * s, y + 0.005, z + 0.02 * s), 0.03 * s, "#5aa840")
    ball((x + 0.028 * s, y - 0.004, z + 0.022 * s), 0.028 * s, "#7fd060")
    ball((x - 0.01 * s, y - 0.04 * s, z + 0.012 * s), 0.008 * s, "#e07a2c")
    ball((x + 0.018 * s, y - 0.036 * s, z - 0.006 * s), 0.006 * s, "#e07a2c")

# Counter, back wall, lane, rails and distance marks.
box("counter", -2.5, 2.5, -1, 4, -0.3, 0, "#8a5a3c")
box("counter-edge", -2.5, 2.5, -1.02, -0.98, -0.3, 0.005, "#a06c48")
box("wall", -3, 3, 3.6, 3.7, -0.3, 3, "#3a3440")
box("lane", -0.33, 0.33, 0.8, 3.3, 0, 0.05, "#367e7a")
box("rail-l", -0.37, -0.33, 0.25, 3.3, 0, 0.11, "#2c6662")
box("rail-r", 0.33, 0.37, 0.25, 3.3, 0, 0.11, "#2c6662")
for y in (1.4, 1.9, 2.4, 2.9):
    box("mark", -0.33, 0.33, y - 0.008, y + 0.008, 0.05, 0.053, "#f3ecd9")

# The spoon: anchor block at the court end, springy arm back toward the player, tip pulled down, cup at the tip.
ANCHOR = Vector((0, 0.95, 0.13))
TIP_REST = Vector((0, 0.42, 0.16))
PULL = 0.11
box("anchor", -0.09, 0.09, 0.88, 1.02, 0.0, 0.15, "#4a4250")

# Builds the bent arm as a strip of boxes along a cantilever curve.
def arm(pull, color, name):
    bm = bmesh.new()
    n = 16
    half_w, half_t = 0.028, 0.008
    rings = []
    for i in range(n + 1):
        s = i / n
        p = ANCHOR.lerp(TIP_REST, s)
        p.z -= pull * (3 * s * s - s * s * s) / 2
        ring = [bm.verts.new((p.x + dx, p.y, p.z + dz)) for dx, dz in
                ((-half_w, -half_t), (half_w, -half_t), (half_w, half_t), (-half_w, half_t))]
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for k in range(4):
            bm.faces.new((a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]))
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    o = bpy.data.objects.new(name, me)
    scene.collection.objects.link(o)
    o.color = col(color)
    end = ANCHOR.lerp(TIP_REST, 1.0)
    end.z -= pull
    return end

tip = arm(PULL, "#e07a2c", "arm")
bpy.ops.mesh.primitive_cylinder_add(radius=0.055, depth=0.02, location=(tip.x, tip.y, tip.z + 0.012))
bpy.context.object.color = col("#c9bfa6")
nug((tip.x, tip.y, tip.z + 0.06), 1.0)

# Backboard with the scale dial, the hoop and the bag hanging below it.
box("post", -0.02, 0.02, 3.18, 3.22, 0.05, 1.3, "#4a4250")
box("board", -0.3, 0.3, 3.12, 3.16, 0.78, 1.3, "#f3ecd9")
DIAL = Vector((0, 3.11, 1.05))
bpy.ops.mesh.primitive_cylinder_add(radius=0.19, depth=0.01, location=DIAL, rotation=(math.pi / 2, 0, 0))
bpy.context.object.color = col("#fffaf0")

# Adds a flat bar on the dial face from the centre at an angle (0 = straight up, positive = clockwise).
def needle(angle_deg, length, width, color, y_off, r0=0.0):
    a = math.radians(angle_deg)
    mid = (r0 + length) / 2
    bpy.ops.mesh.primitive_cube_add(location=(DIAL.x + math.sin(a) * mid, DIAL.y - y_off, DIAL.z + math.cos(a) * mid))
    o = bpy.context.object
    o.scale = (width / 2, 0.003, (length - r0) / 2)
    o.rotation_euler = (0, a, 0)
    o.color = col(color)

for a in range(20, 41, 2):
    needle(a, 0.17, 0.035, "#6cbf4f", 0.008, 0.135)
needle(5, 0.155, 0.012, "#b9b2a6", 0.012)
needle(-12, 0.16, 0.016, "#d9453a", 0.016)
bpy.ops.mesh.primitive_cylinder_add(radius=0.018, depth=0.02, location=(DIAL.x, DIAL.y - 0.02, DIAL.z), rotation=(math.pi / 2, 0, 0))
bpy.context.object.color = col("#2a2530")

HOOP = Vector((0, 2.98, 0.7))
box("hoop-bar", -0.012, 0.012, 3.0, 3.12, 0.69, 0.71, "#6d6577")
bpy.ops.mesh.primitive_torus_add(major_radius=0.12, minor_radius=0.012, location=HOOP)
bpy.context.object.color = col("#e07a2c")
bpy.ops.mesh.primitive_cone_add(radius1=0.09, radius2=0.115, depth=0.22, location=(HOOP.x, HOOP.y, HOOP.z - 0.115), end_fill_type='NOTHING')
bpy.context.object.color = col("#aacddc")
nug((HOOP.x - 0.03, HOOP.y + 0.01, HOOP.z - 0.03), 0.8)
nug((HOOP.x + 0.035, HOOP.y - 0.01, HOOP.z - 0.02), 0.8)

# Flight path from the resting tip to the hoop as a dotted arc, with a nug in flight and its shadow on the lane.
P0 = TIP_REST + Vector((0, 0, 0.06))
P1 = HOOP + Vector((0, 0, 0.03))
PEAK = 0.75

# Gives the point on the arc at t in 0..1.
def arc(t):
    p = P0.lerp(P1, t)
    p.z += PEAK * 4 * t * (1 - t)
    return p

for i in range(1, 40):
    t = i / 40
    if abs(t - 0.42) > 0.03:
        ball(arc(t), 0.007, "#f3ecd9")
fly = arc(0.42)
nug((fly.x, fly.y, fly.z), 1.0)
bpy.ops.mesh.primitive_cylinder_add(radius=0.045, depth=0.002, location=(fly.x, fly.y, 0.052))
bpy.context.object.scale = (1, 0.7, 1)
bpy.context.object.color = col("#24504d")

# A missed nug lying on the counter beside the lane.
nug((0.62, 1.7, 0.035), 1.0)

# Two jars on the counter to the left for context.
for x, lid in ((-0.75, "#6cbf4f"), (-0.95, "#7a4fb0")):
    bpy.ops.mesh.primitive_cylinder_add(radius=0.08, depth=0.2, location=(x, 1.2, 0.1))
    bpy.context.object.color = col("#aacddc")
    bpy.ops.mesh.primitive_cylinder_add(radius=0.088, depth=0.04, location=(x, 1.2, 0.22))
    bpy.context.object.color = col(lid)

# Camera behind and above the spoon tip, looking down the lane.
cam_data = bpy.data.cameras.new("cam")
cam_data.lens = 26
cam = bpy.data.objects.new("cam", cam_data)
scene.collection.objects.link(cam)
cam.location = (CAM_X, -1.3, 1.2)
direction = Vector((0, 1.2, 0.51)) - cam.location
cam.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
scene.camera = cam

# Workbench: object colours, outlines, flat or soft light.
scene.render.engine = 'BLENDER_WORKBENCH'
sh = scene.display.shading
sh.color_type = 'OBJECT'
sh.light = 'FLAT' if VARIANT == "flat" else 'STUDIO'
sh.show_object_outline = True
sh.object_outline_color = (0.09, 0.07, 0.1)
if VARIANT == "soft":
    sh.show_shadows = True
    sh.shadow_intensity = 0.35
    sh.show_cavity = True
scene.world = bpy.data.worlds.new("w")
scene.world.color = col("#26232c")[:3]
scene.view_settings.view_transform = 'Standard'
scene.render.resolution_x = 1280
scene.render.resolution_y = 720
scene.render.film_transparent = False
scene.display.render_aa = '16'
scene.render.filepath = OUT
bpy.ops.render.render(write_still=True)

# Prints screen positions (pixels from top left) of points the 2D overlay needs.
def screen(p):
    v = world_to_camera_view(scene, cam, Vector(p))
    return round(v.x * 1280), round((1 - v.y) * 720)

for name, p in (("tip", tip + Vector((0, 0, 0.06))), ("tip_rest", P0), ("dial", DIAL), ("hoop", HOOP),
                ("fly", fly), ("missed", (0.62, 1.7, 0.035)), ("anchor", ANCHOR)):
    print("POS", name, *screen(p))
