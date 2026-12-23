# Renders the weigh station's lane background (the parts that never move) and writes the scene's numbers for the game.
# Run from the repo root:  blender -b --factory-startup --python art/blender/lane.py
# Writes resources/sprites/weigh-lane.png (1280 x 720) and resources/sprites/weigh-lane.json. The json is the one
# place the scene's camera and geometry live: Lane.cs reads it, so the game's 3D flight lines up with this picture.
# Change a number here, rerun, rebuild. Flat colour with outlines (vision.md, "Weigh station: tabletop basketball").
import bpy, json, math, os
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
OUT_PNG = os.path.join(ROOT, "resources", "sprites", "weigh-lane.png")
OUT_JSON = os.path.join(ROOT, "resources", "sprites", "weigh-lane.json")
W, H = 1280, 720

# ---------- The scene, in metres: x across (right +), y down the lane (away +), z up ----------
SCENE = {
    "camera": {"pos": [0, -1.6, 0.8], "target": [0, 1.25, 0.4], "lens": 24, "sensor": 36},
    "laneTop": 0.05, "laneHalf": 0.45, "laneNear": 0.8, "laneFar": 2.4,
    "railHalf": 0.49, "railTop": 0.11, "railNear": 0.25,
    "marks": [1.2, 1.5, 1.8],
    "anchor": [0, 0.95, 0.13], "tipRest": [0, 0.42, 0.16],
    "hoop": [0, 2.0, 0.55], "hoopRadius": 0.2,
    "boardY": 2.22, "boardHalf": 0.4, "boardBottom": 0.62, "boardTop": 1.15,
    "sign": [0.7, 1.45, 0.5, 1.05], "dial": [1.075, 2.23, 0.6], "dialRadius": 0.3,
    "nugMetresPerPixel": 0.0025,
}

# Turns a #rrggbb hex into a linear RGBA tuple for object colours.
def col(h):
    h = h.lstrip("#")
    out = []
    for i in (0, 2, 4):
        c = int(h[i:i + 2], 16) / 255
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return (*out, 1.0)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

# Adds a box between two corners.
def box(x0, x1, y0, y1, z0, z1, color):
    bpy.ops.mesh.primitive_cube_add(location=((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
    o = bpy.context.object
    o.scale = ((x1 - x0) / 2, (y1 - y0) / 2, (z1 - z0) / 2)
    o.color = col(color)
    return o

S = SCENE
# Counter, back wall, lane, rails and distance marks.
box(-6, 6, -4, 5, -0.3, 0, "#8a5a3c")
box(-8, 8, 4.2, 4.3, -0.3, 4, "#3a3440")
box(-S["laneHalf"], S["laneHalf"], S["laneNear"], S["laneFar"], 0, S["laneTop"], "#367e7a")
box(-S["railHalf"], -S["laneHalf"], S["railNear"], S["laneFar"], 0, S["railTop"], "#2c6662")
box(S["laneHalf"], S["railHalf"], S["railNear"], S["laneFar"], 0, S["railTop"], "#2c6662")
for y in S["marks"]:
    box(-S["laneHalf"], S["laneHalf"], y - 0.008, y + 0.008, S["laneTop"], S["laneTop"] + 0.003, "#f3ecd9")
# The well under the spoon, between the rails, and the block the spoon is fixed to.
box(-S["laneHalf"], S["laneHalf"], S["railNear"], S["laneNear"], -0.01, 0.002, "#5c3d2a")
ax, ay, az = S["anchor"]
box(ax - 0.09, ax + 0.09, ay - 0.07, ay + 0.07, 0, az + 0.02, "#4a4250")

# Backboard on its post, the bar the hoop hangs from, and the scale's sign to the right (the game draws the dial on it).
box(-0.02, 0.02, S["boardY"] + 0.06, S["boardY"] + 0.1, S["laneTop"], S["boardTop"], "#4a4250")
box(-S["boardHalf"], S["boardHalf"], S["boardY"], S["boardY"] + 0.04, S["boardBottom"], S["boardTop"], "#f3ecd9")
box(-0.012, 0.012, S["hoop"][1] + S["hoopRadius"] - 0.02, S["boardY"], S["hoop"][2] - 0.01, S["hoop"][2] + 0.01, "#6d6577")
sx0, sx1, sz0, sz1 = S["sign"]
box(sx0, sx1, S["boardY"] + 0.02, S["boardY"] + 0.06, sz0, sz1, "#f3ecd9")
box((sx0 + sx1) / 2 - 0.02, (sx0 + sx1) / 2 + 0.02, S["boardY"] + 0.06, S["boardY"] + 0.1, 0, sz0, "#4a4250")

# Camera from the scene numbers.
c = S["camera"]
cam_data = bpy.data.cameras.new("cam")
cam_data.lens = c["lens"]
cam_data.sensor_width = c["sensor"]
cam_data.sensor_fit = 'HORIZONTAL'
cam = bpy.data.objects.new("cam", cam_data)
scene.collection.objects.link(cam)
cam.location = c["pos"]
cam.rotation_euler = (Vector(c["target"]) - Vector(c["pos"])).to_track_quat('-Z', 'Y').to_euler()
scene.camera = cam

# Workbench: flat object colours with outlines.
scene.render.engine = 'BLENDER_WORKBENCH'
sh = scene.display.shading
sh.color_type = 'OBJECT'
sh.light = 'FLAT'
sh.show_object_outline = True
sh.object_outline_color = (0.09, 0.07, 0.1)
scene.world = bpy.data.worlds.new("w")
scene.world.color = col("#26232c")[:3]
scene.view_settings.view_transform = 'Standard'
scene.render.resolution_x, scene.render.resolution_y = W, H
scene.display.render_aa = '16'
scene.render.filepath = OUT_PNG
bpy.ops.render.render(write_still=True)

# Screen points (pixels from top left) Blender gives for a few spots, so the game's own projection can be checked.
def screen(p):
    v = world_to_camera_view(scene, cam, Vector(p))
    return [round(v.x * W, 1), round((1 - v.y) * H, 1)]

check = {name: {"world": list(p), "screen": screen(p)} for name, p in
         (("tipRest", S["tipRest"]), ("anchor", S["anchor"]), ("hoop", S["hoop"]), ("dial", S["dial"]),
          ("laneFarLeft", (-S["laneHalf"], S["laneFar"], S["laneTop"])))}
with open(OUT_JSON, "w") as f:
    json.dump({**SCENE, "width": W, "height": H, "check": check}, f, indent=1)
for k, v in check.items():
    print("POS", k, *v["screen"])
