"""Tumbleweed: a ball of dry twigs. blender -b --python weed.py"""
import bpy, math, os, random, sys
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import ship
bpy.ops.wm.read_factory_settings(use_empty=True); random.seed(5); c = bpy.data.curves.new('Tumbleweed', 'CURVE'); c.dimensions = '3D'; c.bevel_depth = .0042; c.bevel_resolution = 0; c.resolution_u = 2
for _ in range(150):
    d = Vector([random.gauss(0, 1) for _ in 3 * [0]]).normalized(); p = d * random.uniform(.02, .12); v = (d + Vector([random.gauss(0, .5) for _ in 3 * [0]])).normalized(); pts = []
    for k in range(9):
        pts.append(p.copy()); v = (v + Vector([random.gauss(0, .55) for _ in 3 * [0]])).normalized(); p = p + v * .075
        if p.length > .36: p = p.normalized() * .36; n = p.normalized(); v = (v - n * v.dot(n)).normalized()
    s = c.splines.new('POLY'); s.points.add(len(pts) - 1)
    for q, w in zip(s.points, pts): q.co = (*w, 1)
    for i, q in enumerate(s.points): q.radius = 1.5 - i * .12
o = bpy.data.objects.new('Tumbleweed', c); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.convert(target='MESH'); o = bpy.context.object
m = bpy.data.materials.new('DryTwig'); m.use_nodes = True; b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = (.30, .19, .09, 1); b.inputs['Roughness'].default_value = .95; o.data.materials.clear(); o.data.materials.append(m)
ship.ship([o], 'Props', 'Tumbleweed'); print('WEED', [round(x, 2) for x in o.dimensions])
