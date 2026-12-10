"""Reference-guided facial proportions in metres, shared by standing/seated builds.

Smooth local offsets keep the source topology and UVs. They are an approximate
sculpt from the supplied portraits, not a reconstruction of unseen surfaces.
"""
import math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def refine_face(body, parts):
    eyes = parts['Eyes'].data.vertices
    centre_x = (min(v.co.x for v in eyes) + max(v.co.x for v in eyes)) / 2
    eye_z = (min(v.co.z for v in eyes) + max(v.co.z for v in eyes)) / 2
    eye_y = (min(v.co.y for v in eyes) + max(v.co.y for v in eyes)) / 2
    brow_vertices = parts['Eyebrows'].data.vertices
    brow_curves = {}
    for side in (-1,1):
        row = [v.co for v in brow_vertices if (v.co.x-centre_x)*side > 0]
        brow_curves[side] = np.polyfit([abs(v.x-centre_x) for v in row], [v.z-eye_z for v in row], 2)

    def gaussian(x, z, cx, cz, sx, sz):
        return math.exp(-((x-cx)/sx)**2 - ((z-cz)/sz)**2)

    changed = 0
    maximum = 0
    for name, mesh in [('Body', body), ('Eyes', parts['Eyes']),
                       ('Eyelashes', parts['Eyelashes']), ('Eyebrows', parts['Eyebrows'])]:
        for vertex in mesh.data.vertices:
            original = vertex.co.copy()
            x, y, z = original.x-centre_x, original.y, original.z-eye_z
            a = abs(x)
            if z < -.155 or z > .09 or y > eye_y+.025:
                continue
            sign = 1 if x >= 0 else -1
            # Recess the orbits and reduce lid aperture. Move eyes/lashes with
            # the lids so their surfaces still meet without exposed gaps.
            orbit = gaussian(a,z,.031,0,.022,.020)
            vertex.co.z -= z * .18 * orbit
            vertex.co.y += .0018 * orbit
            if name == 'Eyebrows':
                # A heavier, relatively straight brow with a lower medial end.
                baseline = float(np.polyval(brow_curves[sign],a))
                target = .009 + .004*math.exp(-((a-.037)/.024)**2)
                vertex.co.z = eye_z + target + (z-baseline)*1.35
                vertex.co.y -= .0025
                continue
            if name != 'Body':
                continue
            brow = gaussian(a,z,.027,.019,.030,.014)
            glabella = gaussian(a,z,0,.022,.014,.022)
            vertex.co.y -= .0042*brow + .0015*glabella
            vertex.co.z -= .0015*brow
            # Straighter and narrower bridge, rounded tip, distinct alar wings.
            bridge = gaussian(a,z,0,-.018,.015,.027)
            vertex.co.x -= x*.13*bridge
            vertex.co.y -= .0025*bridge
            tip = gaussian(a,z,0,-.040,.012,.010)
            vertex.co.y += .0022*tip
            vertex.co.z -= .0014*tip
            wing = gaussian(a,z,.015,-.046,.007,.009)
            vertex.co.x += sign*.0012*wing
            # Cheekbone ridge over a leaner, gently hollow lower cheek.
            cheekbone = gaussian(a,z,.057,-.024,.020,.017)
            hollow = gaussian(a,z,.049,-.055,.020,.020)
            vertex.co.y -= .0022*cheekbone
            vertex.co.y += .0040*hollow
            vertex.co.x -= sign*.0014*hollow
            # Reduce the protruding lips and broaden the mouth slightly.
            mouth = gaussian(a,z,0,-.073,.032,.014)
            vertex.co.x += x*.065*mouth
            vertex.co.z -= (z+.073)*.20*mouth
            vertex.co.y += .0020*mouth
            # Lengthen the chin, flatten its frontal plane, and define the jaw.
            chin = gaussian(a,z,0,-.105,.034,.026)
            jaw = gaussian(a,z,.056,-.092,.017,.026)
            vertex.co.z -= .0055*chin
            vertex.co.y -= .0024*chin
            vertex.co.x -= x*.035*chin
            vertex.co.x += sign*.0018*jaw
            displacement = (vertex.co-original).length
            if displacement > .00005:
                changed += 1
                maximum = max(maximum,displacement)
        mesh.data.update()
    # Reattach eyebrow cards to the sculpted forehead instead of leaving them
    # suspended at the depth of the original, differently shaped brow ridge.
    surface = BVHTree.FromPolygons([v.co for v in body.data.vertices],
                                   [p.vertices[:] for p in body.data.polygons])
    for vertex in brow_vertices:
        point, normal, index, distance = surface.ray_cast(Vector((vertex.co.x,-.4,vertex.co.z)),Vector((0,1,0)))
        if point is not None:
            vertex.co.y = point.y-.0006
    parts['Eyebrows'].data.update()
    print(f'FACE SCULPT: {changed} body vertices; maximum displacement {maximum*1000:.2f} mm')
