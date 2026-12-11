"""Create two dimensioned wall AC units from editable definitions using Blender.

Run: blender --background --factory-startup --python tools/build_air_conditioner_pack.py
No source photograph is embedded; each part is independent, authored 3D geometry.
"""
from pathlib import Path
import hashlib
import json
import math
import struct
import sys
import zipfile

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]
PACK = ROOT / 'model-packs' / 'air-conditioning'
WORK = ROOT / '.tools' / 'air-conditioning'
WORK.mkdir(parents=True, exist_ok=True)
(PACK / 'models').mkdir(parents=True, exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)


def material(name, color, roughness=.35, metallic=0):
    result = bpy.data.materials.new(name)
    result.diffuse_color = (*color, 1)
    result.use_nodes = True
    bsdf = result.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = (*color, 1)
    bsdf.inputs['Roughness'].default_value = roughness
    bsdf.inputs['Metallic'].default_value = metallic
    return result


white = material('Warm white satin ABS', (.88, .89, .885), .26)
side_white = material('Side cover ABS', (.78, .80, .79), .32)
silver = material('Outlet graphite silver', (.27, .29, .30), .38, .25)
dark = material('Recessed outlet interior', (.018, .022, .025), .8)
display = material('Smoked display lens', (.065, .075, .08), .2)
ink = material('Fine dark lettering', (.045, .05, .052), .55)
led = material('Subtle green status indicator', (.18, .4, .24), .3)


def position(point):
    # Author in the application's X / up-Y / front-Z coordinates.
    return (point[0], -point[2], point[1])


def rounded_box(name, size, center, mat, radius=.005):
    bpy.ops.mesh.primitive_cube_add(size=1, location=position(center))
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = (size[0], size[2], size[1])
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(mat)
    bevel = obj.modifiers.new('Molded edge radii', 'BEVEL')
    bevel.width = min(radius, min(size) * .46)
    bevel.segments = 5
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    weighted = obj.modifiers.new('Weighted panel normals', 'WEIGHTED_NORMAL')
    weighted.keep_sharp = True
    bpy.ops.object.modifier_apply(modifier=weighted.name)
    return obj


def curved_cover(width):
    vertices, faces = [], []
    nx, ny = 48, 20
    for row in range(ny + 1):
        t = row / ny
        for col in range(nx + 1):
            u = col / nx * 2 - 1
            z = .1207 + .0143 * (1 - u**2) * math.sin(math.pi * t)
            vertices.append(position((u * (width - .04) / 2, .084 + .221 * t, z)))
    for row in range(ny):
        for col in range(nx):
            a = row * (nx + 1) + col
            faces.append((a, a + 1, a + nx + 2, a + nx + 1))
    mesh = bpy.data.meshes.new('Curved front cover mesh')
    mesh.from_pydata(vertices, [], faces)
    mesh.materials.append(white)
    obj = bpy.data.objects.new('Gently_bowed_front_cover', mesh)
    bpy.context.collection.objects.link(obj)
    for poly in mesh.polygons:
        poly.use_smooth = True
    return obj


def lettering(name, text, location, size):
    curve = bpy.data.curves.new(name, 'FONT')
    curve.body = text
    curve.size = size
    curve.extrude = .00003
    obj = bpy.data.objects.new(name, curve)
    bpy.context.collection.objects.link(obj)
    obj.location = position(location)
    obj.rotation_euler = (math.pi / 2, 0, 0)
    obj.data.materials.append(ink)
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.convert(target='MESH')
    return bpy.context.object


def build(definition):
    width, height, depth = definition['dimensions_m']
    parts = []
    def box(name, size, center, mat=white, radius=.005):
        obj = rounded_box(name, size, center, mat, radius)
        parts.append(obj)
        return obj
    # Full rear housing plus an upper cover leave a real open outlet under the face.
    box('Rear_housing_and_mounting_back', [width-.008, .315, .11], [0, .1575, -.080], white, .014)
    box('Rounded_upper_shell', [width, .240, .255], [0, .195, -.0075], white, .019)
    parts.append(curved_cover(width))
    for side in [-1, 1]:
        box(f'Side_cover_seam_{side}', [.003, .277, .229], [side*(width/2-.010), .155, -.008], side_white, .001)
    box('Recessed_dark_outlet_cavity', [width-.062, .048, .067], [0, .057, .039], dark, .006)
    box('Silver_outlet_upper_lip', [width-.055, .014, .042], [0, .078, .095], silver, .003)
    box('Outlet_lower_shadow_line', [width-.085, .005, .028], [0, .035, .080], dark, .001)
    for step in range(9):
        x = (step/8-.5)*(width-.112)
        box(f'Outlet_vertical_direction_vane_{step}', [.002, .036, .045], [x, .055, .078], silver, .0006)
    box('Lower_air_direction_flap', [width-.047, .026, .085], [0, .025, .080], white, .011)
    box('Lower_flap_rear_edge', [width-.06, .004, .003], [0, .039, .119], silver, .001)
    # Opaque smoked lens matches the long oval on the right of the reference.
    box('Oval_display_bezel', [.136, .020, .004], [width*.315, .068, .123], silver, .009)
    box('Smoked_display_window', [.128, .015, .002], [width*.315, .068, .126], display, .007)
    box('Small_status_LED', [.005, .0015, .0005], [width*.315-.046, .068, .1274], led, .0005)
    for step in range(6):
        box(f'Top_air_intake_slot_{step}', [width-.080, .001, .003], [0, .315, -.100+step*.013], dark, .0004)
    parts.append(lettering('Front_brand_lettering', 'HITACHI', [-width*.38, .193, .134], .007))
    parts.append(lettering('Small_front_caption', 'ROOM AIR CONDITIONER', [-width*.38, .189, .134], .0018))

    # Normalize the evaluated exterior, including bevels and fine parts, to exact dimensions.
    bpy.context.view_layer.update()
    points = [obj.matrix_world @ vertex.co for obj in parts for vertex in obj.data.vertices]
    low = Vector([min(p[i] for p in points) for i in range(3)])
    high = Vector([max(p[i] for p in points) for i in range(3)])
    center = Vector(((low.x+high.x)/2, (low.y+high.y)/2, low.z))
    target = Vector((width, depth, height))
    scale = Vector([target[i]/(high[i]-low[i]) for i in range(3)])
    for obj in parts:
        transform = obj.matrix_world.copy()
        for vertex in obj.data.vertices:
            point = transform @ vertex.co - center
            vertex.co = Vector([point[i]*scale[i] for i in range(3)])
        obj.matrix_world.identity()
    bpy.ops.object.empty_add()
    root = bpy.context.object
    root.name = definition['name']
    root['homeform_properties'] = definition['properties']
    root['coverage_label_ping'] = definition['coverage_label_ping']
    root['recommended_bottom_height_m'] = definition['recommended_bottom_height_m']
    root['reference'] = definition['reference']
    root['accuracy'] = definition['accuracy']
    for obj in parts:
        obj.parent = root
    bpy.ops.object.select_all(action='DESELECT')
    root.select_set(True)
    for obj in parts:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root
    destination = PACK / 'models' / (definition['id']+'.glb')
    bpy.ops.export_scene.gltf(filepath=str(destination), export_format='GLB', use_selection=True,
                              export_apply=True, export_extras=True, export_yup=True)
    data = destination.read_bytes()
    old_length = struct.unpack_from('<I', data, 12)[0]
    document = json.loads(data[20:20+old_length])
    document['extras'] = {'dimensions_m': definition['dimensions_m'], 'origin': 'bottom center', 'front': '+Z',
                          'homeform_properties': definition['properties'], 'reference': definition['reference'],
                          'accuracy': definition['accuracy'], 'coverage_label_ping': definition['coverage_label_ping']}
    encoded = json.dumps(document, ensure_ascii=False, separators=(',', ':')).encode('utf-8')
    encoded += b' '*((-len(encoded)) % 4)
    tail = data[20+old_length:]
    destination.write_bytes(struct.pack('<III', 0x46546C67, 2, 20+len(encoded)+len(tail))
                            + struct.pack('<II', len(encoded), 0x4E4F534A)+encoded+tail)
    print(f'Built {destination.name}: {width} x {height} x {depth} m')
    return root


definitions = [json.loads(path.read_text(encoding='utf-8')) for path in sorted((PACK / 'source').glob('*.json'), reverse=True)]
units = [build(definition) for definition in definitions]
manifest = {'format': 'homeform-model-pack-v1', 'id': 'homeform-air-conditioning',
            'version': '1.0.0', 'name': '白色壁掛冷氣套件', 'models': []}
for definition in definitions:
    name = 'models/'+definition['id']+'.glb'
    manifest['models'].append({'id': definition['id'], 'name': definition['name'], 'file': name,
                              'dimensions_m': definition['dimensions_m'],
                              'sha256': hashlib.sha256((PACK/name).read_bytes()).hexdigest(),
                              'properties': definition['properties'], 'accuracy': definition['accuracy']})
(PACK/'catalog.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
archive = PACK/'Homeform-Air-Conditioning-1.0.0.zip'
with zipfile.ZipFile(archive, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=9) as output:
    files = [PACK/'catalog.json', PACK/'README.md', *sorted((PACK/'source').glob('*.json')), *sorted((PACK/'models').glob('*.glb'))]
    for file in files:
        info = zipfile.ZipInfo(file.relative_to(PACK).as_posix(), date_time=(2026, 1, 1, 0, 0, 0))
        info.compress_type = zipfile.ZIP_DEFLATED
        output.writestr(info, file.read_bytes())
(Path(str(archive)+'.sha256')).write_text(hashlib.sha256(archive.read_bytes()).hexdigest()+'  '+archive.name+'\n', encoding='utf-8')
if '--no-preview' in sys.argv:
    print(f'Created package {archive}')
    sys.exit(0)

# Save an editable scene and an honest render of the actual exported geometry.
for unit, x in zip(units, [-.51, .51]):
    unit.location = (x, 0, .22)
wall_mat = material('Preview plaster wall', (.71, .73, .72), .9)
rounded_box('Preview_wall', [3, 1.65, .06], [0, .52, -.178], wall_mat, .005)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.samples = 32
scene.cycles.use_denoising = True
scene.render.resolution_x = 1400
scene.render.resolution_y = 720
scene.render.resolution_percentage = 100
scene.world.color = (.25, .25, .25)
for name, location, energy, size in [('Large softbox', (-2,-3,3), 550, 3), ('Right fill', (2,-1,2), 200, 2)]:
    bpy.ops.object.light_add(type='AREA', location=location)
    light = bpy.context.object
    light.name = name
    light.data.energy = energy
    light.data.shape = 'DISK'
    light.data.size = size
    light.rotation_euler = (Vector((0,0,.4))-light.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(1.05,-3.8,1.38))
camera = bpy.context.object
camera.rotation_euler = (Vector((0,0,.39))-camera.location).to_track_quat('-Z','Y').to_euler()
camera.data.type = 'ORTHO'
camera.data.ortho_scale = 2.28
scene.camera = camera
scene.view_settings.view_transform = 'AgX'
scene.render.image_settings.file_format = 'PNG'
scene.render.filepath = str(WORK/'wall-ac-pair.png')
bpy.ops.wm.save_as_mainfile(filepath=str(WORK/'wall-ac-pair.blend'))
bpy.ops.render.render(write_still=True)
print(f'Created package {archive} and model preview {scene.render.filepath}')
