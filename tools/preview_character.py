"""Render actual Blender geometry in repeatable portrait views (no image generation)."""
import os
import sys
import bpy
from mathutils import Vector

source, output = sys.argv[sys.argv.index('--') + 1:][:2]
bpy.ops.wm.open_mainfile(filepath=source)
os.makedirs(output, exist_ok=True)
eyes = bpy.data.objects['Eyes']
eye_z = sum(v.co.z for v in eyes.data.vertices) / len(eyes.data.vertices)
body = bpy.data.objects['Body']
for offset in (.04, .02, 0, -.02, -.04, -.06, -.08, -.10, -.12, -.14):
    row = [v.co for v in body.data.vertices if abs(v.co.x) < .008 and abs(v.co.z-eye_z-offset) < .005]
    if row:
        print('PROFILE', round(offset,3), tuple(round(a,4) for a in min(row,key=lambda c:c.y)))
print('EYES', eye_z, [(a, min(getattr(v.co,a) for v in eyes.data.vertices), max(getattr(v.co,a) for v in eyes.data.vertices)) for a in 'xyz'])
scene = bpy.context.scene
scene.render.engine = 'BLENDER_WORKBENCH'
scene.render.resolution_x = 840
scene.render.resolution_y = 960
scene.render.resolution_percentage = 100
scene.display.shading.light = 'STUDIO'
scene.display.shading.studiolight_rotate_z = .35
scene.display.shading.color_type = 'TEXTURE'
scene.display.shading.show_shadows = True
scene.display.shading.show_cavity = True
scene.display.shading.cavity_type = 'BOTH'
scene.display.shading.curvature_ridge_factor = 1.1
scene.display.shading.curvature_valley_factor = .8
scene.display.shading.background_type = 'WORLD'
if scene.world is None:
    scene.world = bpy.data.worlds.new('ReviewWorld')
scene.world.color = (.19, .20, .22)
camera = bpy.data.objects.new('ReviewCamera', bpy.data.cameras.new('ReviewCamera'))
scene.collection.objects.link(camera)
scene.camera = camera
camera.data.type = 'ORTHO'
camera.data.ortho_scale = .37
target = Vector((0, -.015, eye_z-.027))
for clay in (False, True):
    scene.display.shading.color_type = 'OBJECT' if clay else 'TEXTURE'
    for obj in bpy.data.objects:
        if obj.type == 'MESH':
            obj.color = (.48,.48,.48,1) if obj.name == 'Body' else (.08,.08,.08,1)
    bpy.data.objects['Hair'].hide_render = clay
    bpy.data.objects['Eyebrows'].hide_render = clay
    bpy.data.objects['Eyelashes'].hide_render = clay
    for name, direction in [('front',(0,-1,.015)), ('three-quarter',(.55,-1,.035)), ('profile',(1,-.04,.015))]:
        camera.location = target + Vector(direction).normalized()
        camera.rotation_euler = (target-camera.location).to_track_quat('-Z','Y').to_euler()
        scene.render.filepath = os.path.join(output, ('clay-' if clay else '')+name+'.png')
        bpy.ops.render.render(write_still=True)
