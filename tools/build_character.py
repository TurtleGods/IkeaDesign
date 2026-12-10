"""Build the realistic 170 cm suit character and export it as a GLB.

Run with Blender 4.2 and the MPFB add-on installed:

    blender -b --python tools/build_character.py -- <makehuman-assets-dir> <output.glb> [preview-dir]

The body, skin, hair and clothes are MakeHuman system assets (CC0). The arms are
lowered from the modelling pose and baked, so the result is a static mesh.
"""
import math
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from refine_character_face import refine_face

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

from bl_ext.user_default.mpfb.services.humanservice import HumanService

ASSETS, OUTPUT = sys.argv[sys.argv.index("--") + 1:][:2]
PREVIEW = (sys.argv[sys.argv.index("--") + 1:] + [None])[2]
# A fourth argument of "sit" builds the seated variant: thighs level, shins down, hands on the thighs.
SITTING = (sys.argv[sys.argv.index("--") + 1:] + [None, None])[3] == "sit"
# The existing long-hair asset gives a cleaner silhouette than the generated
# combed-back scalp. Keep "slicked" available for an alternate look.
HAIR = "slicked" if (sys.argv[sys.argv.index("--") + 1:] + [None] * 3)[4] == "slicked" else "parted"
HEIGHT = 1.70


def asset(*parts):
    return os.path.join(ASSETS, *parts)


bpy.ops.wm.read_factory_settings(use_empty=True)
body = HumanService.create_human(scale=0.1, macro_detail_dict={
    "gender": 1.0, "age": 0.66, "muscle": 0.55, "weight": 0.48, "proportions": 0.6, "height": 0.5,
    "cupsize": 0.5, "firmness": 0.5, "race": {"asian": 0.3, "caucasian": 0.7, "african": 0.0}})
HumanService.add_builtin_rig(body, "default", import_weights=True)
HumanService.set_character_skin(asset("skins", "middleage_caucasian_male", "middleage_caucasian_male.mhmat"), body, skin_type="GAMEENGINE")

parts = {}
for name, kind, path, material in [
    ("Eyes", "Eyes", ("eyes", "low-poly", "low-poly.mhclo"), ("eyes", "materials", "brown.mhmat")),
    ("Eyebrows", "Eyebrows", ("eyebrows", "eyebrow010", "eyebrow010.mhclo"), None),
    ("Eyelashes", "Eyelashes", ("eyelashes", "eyelashes01", "eyelashes01.mhclo"), None),
    *([("Hair", "Hair", ("hair", "long01", "long01.mhclo"), None)] if HAIR == "parted" else []),
    ("Suit", "Clothes", ("clothes", "male_elegantsuit01", "male_elegantsuit01.mhclo"), None),
    ("Shoes", "Clothes", ("clothes", "shoes01", "shoes01.mhclo"), None),
]:
    before = set(bpy.data.objects)
    HumanService.add_mhclo_asset(asset(*path), body, asset_type=kind, subdiv_levels=0, material_type="GAMEENGINE",
                                 alternative_materials={} if material is None else None)
    created = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    if not created:
        raise RuntimeError(f"{name} was not created")
    created[0].name = name
    parts[name] = created[0]
body.name = "Body"
rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")

# Lower the arms from the modelling pose to a relaxed standing pose.
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="POSE")
for name, rest in (("upperarm01", 9), ("lowerarm01", 5), ("upperleg01", 2.5)):
    for side in "LR":
        pose = rig.pose.bones[f"{name}.{side}"]
        direction = (pose.tail - pose.head).normalized()
        # Swing the limb in the frontal plane until it hangs `rest` degrees from vertical.
        current = math.atan2(direction.x, -direction.z)
        target = math.copysign(math.radians(rest), current)
        swing = Matrix.Rotation(current - target, 4, "Y")
        pose.matrix = Matrix.Translation(pose.head) @ swing @ Matrix.Translation(-pose.head) @ pose.matrix
        bpy.context.view_layer.update()
        if "arm" in name:
            # Straighten the forward elbow bend so the arm hangs beside the body.
            direction = (pose.tail - pose.head).normalized()
            swing = Matrix.Rotation(math.radians(-3) - math.atan2(direction.y, -direction.z), 4, "X")
            pose.matrix = Matrix.Translation(pose.head) @ swing @ Matrix.Translation(-pose.head) @ pose.matrix
            bpy.context.view_layer.update()

def extent():
    graph = bpy.context.evaluated_depsgraph_get()
    points = [o.evaluated_get(graph).matrix_world @ v.co
              for o in [body] + list(parts.values()) for v in o.evaluated_get(graph).data.vertices]
    return min(p.z for p in points), max(p.z for p in points)


# Size is always taken from the standing figure, so the seated one keeps the same proportions.
standing_low, standing_high = extent()
if SITTING:
    for name, bend in (("upperleg01", -86), ("lowerleg01", 86), ("upperarm01", -10), ("lowerarm01", -62)):
        for side in "LR":
            pose = rig.pose.bones[f"{name}.{side}"]
            swing = Matrix.Rotation(math.radians(bend), 4, "X")
            pose.matrix = Matrix.Translation(pose.head) @ swing @ Matrix.Translation(-pose.head) @ pose.matrix
            bpy.context.view_layer.update()
bpy.ops.object.mode_set(mode="OBJECT")

# Bake every modifier (hidden helper geometry, skin hidden under clothes, the pose) and drop the rig.
meshes = [body] + list(parts.values())
for mesh in meshes:
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    if mesh.data.shape_keys:
        bpy.ops.object.shape_key_remove(all=True, apply_mix=True)
    for modifier in list(mesh.modifiers):
        try:
            bpy.ops.object.modifier_apply(modifier=modifier.name)
        except RuntimeError:
            mesh.modifiers.remove(modifier)
    mesh.parent = None
    mesh.vertex_groups.clear()
bpy.data.objects.remove(rig)

# Stand on the floor, centred, scaled to the target height.
corners = [mesh.matrix_world @ Vector(c) for mesh in meshes for c in mesh.bound_box]
low = min(c.z for c in corners)
factor = HEIGHT / (standing_high - standing_low)
centre_x = (min(c.x for c in corners) + max(c.x for c in corners)) / 2
for mesh in meshes:
    mesh.location = ((mesh.location.x - centre_x) * factor, mesh.location.y * factor, (mesh.location.z - low) * factor)
    mesh.scale = (factor,) * 3
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.object.shade_smooth()



def pixels(image):
    data = np.empty(image.size[0] * image.size[1] * 4, dtype=np.float32)
    image.pixels.foreach_get(data)
    return data.reshape(image.size[1], image.size[0], 4)


def store(image, data, limit=1024):
    image.pixels.foreach_set(data.ravel())
    if image.size[0] > limit:
        image.scale(limit, limit)
    image.pack()


def texture(mesh):
    return next(n.image for n in mesh.material_slots[0].material.node_tree.nodes if n.type == "TEX_IMAGE" and n.image)


eyes_box = [Vector(c) for c in parts["Eyes"].bound_box]
eye_height = sum(c.z for c in eyes_box) / 8
eye_depth = sum(c.y for c in eyes_box) / 8


if HAIR == "parted":
    # The asset hangs to the chest. Cut a layered, shoulder-length shape: shorter
    # near the cheeks, longer behind the ears, with the front strands swept back.
    keep, end = eye_height - 0.035, eye_height - 0.230
    hair = parts["Hair"].data
    lowest = min(v.co.z for v in hair.vertices)
    band = [v.co for v in hair.vertices if keep <= v.co.z < keep + 0.03]
    centre_y = (min(c.y for c in band) + max(c.y for c in band)) / 2
    radius_x = max(abs(c.x) for c in band)
    radius_y = max(abs(c.y - centre_y) for c in band)
    for v in hair.vertices:
        if v.co.z < keep:
            depth = (keep - v.co.z) / (keep - lowest)
            rear = min(1.0, max(0.0, (v.co.y - centre_y + radius_y) / (2 * radius_y)))
            v.co.z = keep - depth * (0.145 + 0.085 * rear)
            # Keep the back locks long while opening a line around the ears.
            limit = 1 - 0.27 * depth
            reach = math.hypot(v.co.x / radius_x, (v.co.y - centre_y) / radius_y)
            if reach > limit:
                v.co.x *= limit / reach
                v.co.y = centre_y + (v.co.y - centre_y) * limit / reach
            if abs(v.co.x) > 0.095 and rear < 0.58:
                v.co.y += 0.025 * depth * (1.0 - rear)
else:
    # Slicked straight back off the forehead, clear of the ears. The cap is grown from the scalp, so it always fits.
    def hairline(v):
        back = v.y - eye_depth
        if back < 0.030:
            return eye_height + 0.040 + (0.008 if 0.028 < abs(v.x) < 0.058 else 0.0)
        if back < 0.050:
            return eye_height + 0.040 - (back - 0.030) / 0.020 * 0.034
        if back < 0.074:
            return eye_height - 0.020
        if back < 0.096:
            return eye_height + 0.018
        return eye_height - 0.095


    source = body.data
    scalp = {v.index for v in source.vertices
             if abs(v.co.x) < 0.12 and v.co.z > eye_height - 0.12 and v.co.z > hairline(v.co)}
    faces = [p.vertices[:] for p in source.polygons if all(i in scalp for i in p.vertices)]
    used = sorted({i for f in faces for i in f})
    remap = {old: new for new, old in enumerate(used)}
    hair_mesh = bpy.data.meshes.new("Hair")
    hair_mesh.from_pydata([source.vertices[i].co.copy() for i in used], [], [[remap[i] for i in f] for f in faces])
    hair_object = bpy.data.objects.new("Hair", hair_mesh)
    bpy.context.scene.collection.objects.link(hair_object)

    bm = bmesh.new()
    bm.from_mesh(hair_mesh)
    bm.normal_update()
    rim = {v for e in bm.edges if e.is_boundary for v in e.verts}
    rings = {v: 0 for v in rim}
    frontier = list(rim)
    while frontier:
        following = []
        for v in frontier:
            for e in v.link_edges:
                other = e.other_vert(v)
                if other not in rings:
                    rings[other] = rings[v] + 1
                    following.append(other)
        frontier = following
    nape = [e for e in bm.edges if e.is_boundary and all(v.co.y - eye_depth > 0.096 for v in e.verts)]
    nape_verts = {v for e in nape for v in e.verts}
    for v in bm.verts:
        back = v.co.y - eye_depth
        thickness = 0.012 + 0.016 * min(1.0, max(0.0, back / 0.16))
        lift = 1.0 if v in nape_verts else min(1.0, 0.12 + rings[v] / 3)
        v.co += v.normal * thickness * lift
    centre = Vector((0, eye_depth + 0.085))
    for step, (drop, spread) in enumerate(((0.030, 1.08), (0.030, 1.07), (0.030, 1.10))):
        made = bmesh.ops.extrude_edge_only(bm, edges=nape)
        fresh = [g for g in made["geom"] if isinstance(g, bmesh.types.BMVert)]
        nape = [g for g in made["geom"] if isinstance(g, bmesh.types.BMEdge) and g.is_boundary and all(v in fresh for v in g.verts)]
        for v in fresh:
            v.co.z -= drop
            v.co.x = centre.x + (v.co.x - centre.x) * spread * 0.94
            v.co.y = centre.y + (v.co.y - centre.y) * spread * 0.97
    # Strands circle the ear-to-ear axis, which is the direction slicked-back hair is combed.
    layer = bm.loops.layers.uv.new("UVMap")
    for face in bm.faces:
        for loop in face.loops:
            co = loop.vert.co
            radius = math.hypot(co.y - centre.y, co.z - eye_height)
            loop[layer].uv = (0.5 + math.atan2(co.x, radius) / math.pi * 3.0, math.atan2(co.z - eye_height, co.y - centre.y) / math.pi)
    bm.to_mesh(hair_mesh)
    bm.free()
    smooth = hair_object.modifiers.new("Smooth", "SUBSURF")
    smooth.levels = 2
    bpy.context.view_layer.objects.active = hair_object
    bpy.ops.object.modifier_apply(modifier="Smooth")
    for polygon in hair_mesh.polygons:
        polygon.use_smooth = True

    # Comb marks: raise and lower the surface in locks that follow the strand direction, and leave the ends uneven.
    strand_u = {}
    for loop in hair_mesh.loops:
        strand_u[loop.vertex_index] = hair_mesh.uv_layers.active.data[loop.index].uv[0]
    for v in hair_mesh.vertices:
        u = strand_u.get(v.index, 0.5)
        lock = 0.55 * math.sin(u * 95) + 0.30 * math.sin(u * 230 + 1.3) + 0.15 * math.sin(u * 510 + 0.4)
        v.co += v.normal * 0.0022 * lock
        below = (eye_height - 0.10) - v.co.z
        if below > 0:
            v.co.z += min(1.0, below / 0.06) * 0.016 * (0.5 + 0.5 * math.sin(u * 140 + 2.1))

    rng = np.random.default_rng(3)
    fine = rng.random(2048, dtype=np.float32)
    fine = (fine + np.roll(fine, 1)) / 2
    coarse = np.repeat(rng.random(128, dtype=np.float32), 16)
    strands = 0.6 * fine + 0.4 * coarse
    shade = 0.012 + 0.26 * strands ** 3
    strip = np.ones((8, 2048, 4), dtype=np.float32)
    strip[..., 0] = shade * 1.00
    strip[..., 1] = shade * 0.92
    strip[..., 2] = shade * 0.86
    hair_image = bpy.data.images.new("hair_strands", 2048, 8, alpha=False)
    hair_image.pixels.foreach_set(strip.ravel())
    hair_image.pack()
    slope = np.clip((np.roll(strands, -1) - np.roll(strands, 1)) * 4.0, -0.9, 0.9)
    bump = np.ones((8, 2048, 4), dtype=np.float32)
    bump[..., 0] = 0.5 - 0.5 * slope
    bump[..., 1] = 0.5
    bump[..., 2] = 0.5 + 0.5 * np.sqrt(1 - slope ** 2)
    hair_normal = bpy.data.images.new("hair_strands_normal", 2048, 8, alpha=False, is_data=True)
    hair_normal.pixels.foreach_set(bump.ravel())
    hair_normal.pack()
    hair_material = bpy.data.materials.new("Hair")
    hair_material.use_nodes = True
    tree = hair_material.node_tree
    shader = tree.nodes["Principled BSDF"]
    node = tree.nodes.new("ShaderNodeTexImage")
    node.image = hair_image
    tree.links.new(node.outputs["Color"], shader.inputs["Base Color"])
    normal_image = tree.nodes.new("ShaderNodeTexImage")
    normal_image.image = hair_normal
    normal_map = tree.nodes.new("ShaderNodeNormalMap")
    normal_map.inputs["Strength"].default_value = 0.38
    tree.links.new(normal_image.outputs["Color"], normal_map.inputs["Color"])
    tree.links.new(normal_map.outputs["Normal"], shader.inputs["Normal"])
    hair_mesh.materials.append(hair_material)
    parts["Hair"] = hair_object
    meshes.append(hair_object)

# The hair adds a little height, so bring the whole figure back to the target.
top = max((mesh.matrix_world @ Vector(c)).z for mesh in meshes for c in mesh.bound_box)
shrink = (0.989 if HAIR == "slicked" else 1.0) if SITTING else HEIGHT / top
print(f"HAIR rescale {HEIGHT / top:.4f}")
for mesh in meshes:
    mesh.scale = (shrink,) * 3
    mesh.location = mesh.location * shrink
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# Near-black hair and shoes, and a plain black tie instead of the striped blue one.
for name, gain in (("Shoes", 0.22), ("Eyebrows", 0.8)) + ((("Hair", 0.25),) if HAIR == "parted" else ()):
    image = texture(parts[name])
    data = pixels(image)
    data[..., :3] *= gain
    store(image, data)
image = texture(parts["Suit"])
data = pixels(image)
h, w = data.shape[:2]
box = data[int(h * (1 - 0.19)):int(h * (1 - 0.08)), int(w * 0.355):int(w * 0.42)]
tie = box[..., 2] > box[..., 0] + 0.04
for _ in range(5):
    grown = tie.copy()
    grown[1:] |= tie[:-1]; grown[:-1] |= tie[1:]; grown[:, 1:] |= tie[:, :-1]; grown[:, :-1] |= tie[:, 1:]
    tie = grown
box[tie, :3] = box[tie, :3].mean(axis=-1, keepdims=True) * 0.08 + 0.02
# The supplied suit atlas has a bright white shirt. Retain its painted folds while
# remapping it to the charcoal shirt shown in the later full-body references.
rgb = data[..., :3]
brightness = rgb.mean(axis=-1)
chroma = rgb.max(axis=-1) - rgb.min(axis=-1)
shirt = (brightness > 0.49) & (chroma < 0.17)
fold = np.clip((brightness - 0.49) / 0.51, 0, 1)
charcoal = 0.027 + fold[..., None] * np.array([0.075, 0.078, 0.085], dtype=np.float32)
rgb[shirt] = charcoal[shirt]
# Compress the cloth's baked highlights. The supplied atlas looks glossy under
# game lighting even when its PBR roughness is high.
jacket_cloth = ~shirt
rgb[jacket_cloth] = np.clip(rgb[jacket_cloth] * 0.48 + 0.018, 0.012, 0.20)
store(image, data)

# Paint a short greying beard and moustache onto the skin texture, located from the eyes.
eyes = [Vector(c) for c in parts["Eyes"].bound_box]
eye_z = sum(c.z for c in eyes) / 8
eye_y = sum(c.y for c in eyes) / 8

refine_face(body, parts)
mouth, nose, chin = eye_z - 0.070, eye_z - 0.044, eye_z - 0.120


def beard(v):
    x, z = abs(v.x), v.z
    if v.y > eye_y + 0.075 or z > eye_z - 0.012 or z < chin - 0.006 or (z < chin + 0.012 and v.y > eye_y + 0.030):
        return 0.0
    if x < 0.027 and mouth - 0.012 < z < mouth + 0.007:
        return 0.0
    if x < 0.034 and mouth + 0.005 <= z < nose:
        return 1.0
    if z < mouth - 0.010 + max(0.0, x - 0.030) * 1.35:
        return 1.0 if x < 0.058 or z < eye_z - 0.035 else 0.6
    if 0.020 < x < 0.042 and mouth - 0.024 < z < mouth + 0.012:
        return 0.9
    return 0.0


image = texture(body)
data = pixels(image)
h, w = data.shape[:2]
weight = np.zeros((h, w), dtype=np.float32)
uv = body.data.uv_layers.active.data
body.data.calc_loop_triangles()
for tri in body.data.loop_triangles:
    values = [beard(body.data.vertices[i].co) for i in tri.vertices]
    if max(values) == 0:
        continue
    pts = np.array([(uv[l].uv[0] * w, uv[l].uv[1] * h) for l in tri.loops])
    x0, y0 = np.floor(pts.min(axis=0)).astype(int)
    x1, y1 = np.ceil(pts.max(axis=0)).astype(int)
    gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
    (ax, ay), (bx, by), (cx, cy) = pts
    area = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay)
    if abs(area) < 1e-9:
        continue
    wa = ((bx - gx) * (cy - gy) - (cx - gx) * (by - gy)) / area
    wb = ((cx - gx) * (ay - gy) - (ax - gx) * (cy - gy)) / area
    wc = 1 - wa - wb
    inside = (wa >= -0.02) & (wb >= -0.02) & (wc >= -0.02)
    patch = weight[y0:y1 + 1, x0:x1 + 1]
    value = wa * values[0] + wb * values[1] + wc * values[2]
    patch[inside] = np.maximum(patch[inside], value[inside])
rng = np.random.default_rng(7)
grain = rng.random((h, w), dtype=np.float32)
streak = (grain + np.roll(grain, 1, axis=0) + np.roll(grain, 2, axis=0)) / 3
for _ in range(2):
    weight = (weight * 4 + np.roll(weight, 1, 0) + np.roll(weight, -1, 0)
              + np.roll(weight, 1, 1) + np.roll(weight, -1, 1)) / 8
cover = np.clip(weight * 1.1, 0, 1) * (0.49 + 0.28 * streak)
grey = (streak > 0.67).astype(np.float32) * 0.23
colour = np.stack([0.105 + grey, 0.095 + grey, 0.088 + grey], axis=-1)
data[..., :3] = data[..., :3] * (1 - cover[..., None]) + colour * cover[..., None]
store(image, data, limit=2048)


def micro_normal(mesh, label, seed, strength, weave=False):
    """Bake a small, tileable surface relief to a glTF-compatible tangent normal map."""
    size = 1024
    random = np.random.default_rng(seed)
    height = random.random((size, size), dtype=np.float32)
    height = (height + np.roll(height, 1, 0) + np.roll(height, 1, 1)) / 3
    if weave:
        coord = np.arange(size, dtype=np.float32)
        height += 0.13 * np.sin(coord[None, :] * math.pi / 2)
        height += 0.13 * np.sin(coord[:, None] * math.pi / 2)
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * strength
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * strength
    length = np.sqrt(dx * dx + dy * dy + 1)
    normal = np.empty((size, size, 4), dtype=np.float32)
    normal[..., 0] = 0.5 - dx / (2 * length)
    normal[..., 1] = 0.5 - dy / (2 * length)
    normal[..., 2] = 0.5 + 1 / (2 * length)
    normal[..., 3] = 1
    result = bpy.data.images.new(label, size, size, alpha=False, is_data=True)
    result.pixels.foreach_set(normal.ravel())
    result.pack()
    material = mesh.material_slots[0].material
    tree = material.node_tree
    shader = next(n for n in tree.nodes if n.type == "BSDF_PRINCIPLED")
    for link in list(shader.inputs["Normal"].links):
        tree.links.remove(link)
    source = tree.nodes.new("ShaderNodeTexImage")
    source.image = result
    source.image.colorspace_settings.name = "Non-Color"
    tangent = tree.nodes.new("ShaderNodeNormalMap")
    tangent.inputs["Strength"].default_value = 0.32 if weave else 0.20
    tree.links.new(source.outputs["Color"], tangent.inputs["Color"])
    tree.links.new(tangent.outputs["Normal"], shader.inputs["Normal"])


micro_normal(body, "skin_pores_normal", 19, 0.33)
micro_normal(parts["Suit"], "suit_weave_normal", 23, 0.50, weave=True)

for mesh, roughness in ((body, 0.7), (parts["Suit"], 0.95), (parts["Hair"], 0.8), (parts["Shoes"], 0.48)):
    shader = next(n for n in mesh.material_slots[0].material.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    for link in list(shader.inputs["Roughness"].links):
        mesh.material_slots[0].material.node_tree.links.remove(link)
    shader.inputs["Roughness"].default_value = roughness

corners = [Vector(c) for mesh in meshes for c in mesh.bound_box]
size = [max(getattr(c, a) for c in corners) - min(getattr(c, a) for c in corners) for a in "xyz"]
print(f"CHARACTER size {size[0]:.3f} x {size[1]:.3f} x {size[2]:.3f} m, "
      f"{sum(len(m.data.loop_triangles) or len(m.data.polygons) * 2 for m in meshes)} triangles")
if SITTING:
    seat = [v.co for v in parts["Suit"].data.vertices if v.co.y > 0.02 and v.co.z > 0.25]
    under = min(c.z for c in seat)
    print(f"SEAT underside {under:.3f} m above the soles, back of the hips {max(c.y for c in seat if c.z < under + 0.2):.3f} m behind the origin")

os.makedirs(os.path.dirname(OUTPUT), exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.splitext(OUTPUT)[0] + ".blend")
bpy.ops.export_scene.gltf(filepath=OUTPUT, export_format="GLB", export_apply=True, export_yup=True,
                          export_image_format="AUTO")
print("EXPORTED", OUTPUT, os.path.getsize(OUTPUT))

if PREVIEW:
    os.makedirs(PREVIEW, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    scene.render.resolution_x, scene.render.resolution_y = 900, 1100
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    for name, position, target, lens in [("full", (0.9, -4.6, 1.2), (0, 0, 0.86), 50), ("face", (0.12, -1.0, 1.6), (0, 0, 1.56), 60),
                                         ("side", (4.4, -1.6, 1.2), (0, 0, 0.86), 50), ("head-side", (1.0, -0.25, 1.6), (0, 0.02, 1.56), 60), ("head-back", (-0.45, 0.95, 1.62), (0, 0.02, 1.54), 60), ("back", (-0.9, 4.6, 1.3), (0, 0, 0.86), 50)]:
        camera.location = position
        camera.data.lens = lens
        camera.rotation_euler = (Vector(target) - Vector(position)).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(PREVIEW, f"realistic-{name}.png")
        bpy.ops.render.render(write_still=True)
