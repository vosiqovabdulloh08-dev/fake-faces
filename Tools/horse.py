"""Horse (clips, saddle, long tail and mane) and revolver for Unity. blender -b --python horse.py"""
import bpy, os, sys, math, random
import numpy as np
from mathutils import Vector
H = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, H); import ship
random.seed(4)
def fresh(f): bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=f'{H}/patch/{f}')
def mat(n, c, rough): m = bpy.data.materials.new(n); m.use_nodes = True; b = next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = (*c, 1); b.inputs['Roughness'].default_value = rough; return m

fresh('horse/horse.glb'); arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); body = bpy.data.objects['body']
for o in list(bpy.data.objects):
    if 'Icosphere' in o.name: bpy.data.objects.remove(o)
for t in list(arm.animation_data.nla_tracks): arm.animation_data.nla_tracks.remove(t)
arm.animation_data.action = None
for p in arm.pose.bones: p.matrix_basis.identity(); p.custom_shape = None
bpy.context.view_layer.update(); W = body.matrix_world; V = [W @ v.co for v in body.data.vertices]; N = [(W.to_3x3() @ v.normal).normalized() for v in body.data.vertices]
lo = [min(v[i] for v in V) for i in range(3)]; hi = [max(v[i] for v in V) for i in range(3)]; print('HO rest', [round(x, 2) for x in lo + hi]); B = {b.name: (arm.matrix_world @ b.head_local, arm.matrix_world @ b.tail_local) for b in arm.data.bones}
print('HO bones', {k: ([round(x, 2) for x in a], [round(x, 2) for x in b]) for k, (a, b) in B.items() if k in ('pelvis', 'spine1', 'spine2', 'chest', 'neck1', 'neck2', 'head', 'tail1', 'tail2')})
face = -1 if B['head'][0].y < B['pelvis'][0].y else 1; print('HO looks', face)
at = lambda k: B['pelvis'][0].y + (B['chest'][0].y - B['pelvis'][0].y) * k      # 0 hips, 1 chest
def shell(name, test, off, m, lift=None):
    """A skin of cloth or leather over the horse: the same faces, pushed outwards, with the same weights."""
    keep = {i for i, v in enumerate(V) if test(v)}; faces = [p for p in body.data.polygons if all(i in keep for i in p.vertices)]; used = sorted({i for p in faces for i in p.vertices}); ix = {v: k for k, v in enumerate(used)}
    me = bpy.data.meshes.new(name); me.from_pydata([V[i] + N[i] * (off + (lift(V[i]) if lift else 0)) for i in used], [], [[ix[i] for i in p.vertices] for p in faces]); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); me.materials.append(m)
    for g in body.vertex_groups: o.vertex_groups.new(name=g.name)
    for i in used:
        for g in body.data.vertices[i].groups: o.vertex_groups[g.group].add([ix[i]], g.weight, 'REPLACE')
    sol = o.modifiers.new('s', 'SOLIDIFY'); sol.thickness = .012; sol.offset = 1; a = o.modifiers.new('a', 'ARMATURE'); a.object = arm; o.parent = arm; o.matrix_parent_inverse = arm.matrix_world.inverted()
    for p in me.polygons: p.use_smooth = True
    print('HO part', name, len(faces)); return o
tg = {g.index for g in body.vertex_groups if g.name in ('tail1', 'tail2')}; ta, tb = B['tail1'][0], B['tail2'][1]; tl = (tb - ta).length; td = (tb - ta) / tl; Wi = W.inverted(); moved = 0
for i, v in enumerate(body.data.vertices):      # the model's thick black stump becomes a thin dock under the hair
    w = sum(g.weight for g in v.groups if g.group in tg)
    if w > .02: p = V[i]; ax = ta + td * max(0, (p - ta).dot(td)) * .8; V[i] = p.lerp(ax + (p - ta - td * (p - ta).dot(td)) * .30, min(1, w * 1.2)); v.co = Wi @ V[i]; moved += 1
print('HO tail', moved, [round(x, 2) for x in (*ta, *tb)])
top = max(v.z for v in V if abs(v.y - at(.55)) < .05); y0, y1 = sorted((at(.28), at(.84))); mid = (y0 + y1) / 2; half = (y1 - y0) / 2
from mathutils.bvhtree import BVHTree; from mathutils.kdtree import KDTree
tree = BVHTree.FromPolygons(V, [tuple(p.vertices) for p in body.data.polygons]); kd = KDTree(len(V)); [kd.insert(v, i) for i, v in enumerate(V)]; kd.balance()
def shell(name, ya, yb, ang, off, m, lift=None, round_=0, start=None):
    """Cloth or leather laid over the horse: an even net dropped on its skin, so the edges are straight. ang: degrees down each side."""
    n, k = 22, 64; a0 = -ang if start is None else start; vs = []; axis = top - .40
    for i in range(n + 1):
        for q in range(k + 1):
            u, t = i / n, q / k; y = ya + (yb - ya) * u; c = abs(2 * t - 1); y = (ya + yb) / 2 + (y - (ya + yb) / 2) * (1 - round_ * max(0, c - .8) ** 2 * 12)
            a = math.radians(a0 + (ang - a0) * t); d = Vector((math.sin(a), 0, math.cos(a))); e = Vector((0, y, axis)); hit, nor, _, _ = tree.ray_cast(e + d * 1.2, -d); hit = hit or e + d * .3; nor = nor if nor and nor.dot(d) > 0 else d; vs.append(hit + d * (off + (lift(hit) if lift else 0)))
    for _ in range(3):
        vs = [v if i % (k + 1) in (0, k) or i < k + 1 or i >= n * (k + 1) else (v * 2 + vs[i - 1] + vs[i + 1] + vs[i - k - 1] + vs[i + k + 1]) / 6 for i, v in enumerate(vs)]
    fs = [(i * (k + 1) + q, i * (k + 1) + q + 1, (i + 1) * (k + 1) + q + 1, (i + 1) * (k + 1) + q) for i in range(n) for q in range(k)]
    me = bpy.data.meshes.new(name); me.from_pydata(vs, [], fs); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); me.materials.append(m)
    for g in body.vertex_groups: o.vertex_groups.new(name=g.name)
    for i, v in enumerate(vs):
        for g in body.data.vertices[kd.find(v)[1]].groups: o.vertex_groups[g.group].add([i], g.weight, 'REPLACE')
    sol = o.modifiers.new('s', 'SOLIDIFY'); sol.thickness = .012; sol.offset = 0; a = o.modifiers.new('a', 'ARMATURE'); a.object = arm; o.parent = arm; o.matrix_parent_inverse = arm.matrix_world.inverted()
    for p in me.polygons: p.use_smooth = True
    print('HO part', name, len(fs)); return o
shell('Blanket', y0, y1, 92, .016, mat('SaddleBlanket', (.16, .035, .03), .95), round_=.12)
L = mat('SaddleLeather', (.10, .042, .018), .5)
def seat(v): k = abs(v.y - mid) / (half * .72); return (.03 + .12 * max(0, k - .5) ** 1.5 * 2.2) * max(0, 1 - abs(v.x) / .19)
shell('Saddle', mid - half * .72, mid + half * .72, 46, .034, L, seat, .5); shell('Flap', mid - half * .40, mid + half * .40, 104, .028, L, None, .9); shell('Girth', mid + face * half * .25 - .04, mid + face * half * .25 + .04, 260, .012, L, None, 0, 100)
bpy.ops.mesh.primitive_uv_sphere_add(radius=.035, segments=12, ring_count=8, location=(0, mid + face * half * .72, top + .135)); horn = bpy.context.object; horn.name = 'Horn'; horn.scale = (1, 1, .8); horn.data.materials.append(L)
bpy.ops.mesh.primitive_cylinder_add(radius=.016, depth=.10, location=(0, mid + face * half * .72, top + .09)); post = bpy.context.object; post.name = 'HornPost'; post.data.materials.append(L); parts = [horn, post]
for s in (-1, 1):
    bpy.ops.mesh.primitive_torus_add(major_radius=.07, minor_radius=.011, major_segments=18, minor_segments=8, location=(s * .37, mid + face * .05, top - .74), rotation=(0, math.pi / 2, 0)); r = bpy.context.object; r.name = f'Stirrup{s}'; r.data.materials.append(L); parts.append(r)
    bpy.ops.mesh.primitive_cube_add(size=1, location=(s * .36, mid + face * .05, top - .56)); q = bpy.context.object; q.scale = (.008, .035, .28); q.rotation_euler = (0, -s * .05, 0); q.name = f'Strap{s}'; q.data.materials.append(L); parts.append(q)
def stick(o, bone):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); g = o.vertex_groups.new(name=bone); g.add(range(len(o.data.vertices)), 1, 'REPLACE'); a = o.modifiers.new('a', 'ARMATURE'); a.object = arm; o.parent = arm; o.matrix_parent_inverse = arm.matrix_world.inverted()
for p in parts: stick(p, 'spine2')
hair = mat('HorseHair', (.012, .009, .008), .9)
def ribbons(name, strands):   # strand: (points, width, bones)
    vs, fs, w = [], [], []
    for pts, wide, bones in strands:
        a = random.random() * math.pi; side = Vector((math.cos(a), math.sin(a), 0))
        for i, p in enumerate(pts):
            k = i / (len(pts) - 1); e = side * wide * (1 - k) ** .6 * .5 + side * .0008; vs += [p - e, p + e]; w += [bones[min(len(bones) - 1, int(k * len(bones)))]] * 2
            if i: n = len(vs); fs.append((n - 4, n - 3, n - 1, n - 2))
    me = bpy.data.meshes.new(name); me.from_pydata(vs, [], fs); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); me.materials.append(hair)
    for b in sorted(set(w)): o.vertex_groups.new(name=b).add([i for i, x in enumerate(w) if x == b], 1, 'REPLACE')
    for p in me.polygons: p.use_smooth = True
    a = o.modifiers.new('a', 'ARMATURE'); a.object = arm; o.parent = arm; o.matrix_parent_inverse = arm.matrix_world.inverted(); return o
t0, t1 = B['tail1'][0], B['tail2'][1]; back = -face; S = []
for _ in range(420):
    k0 = random.random() ** .7; root = t0.lerp(t1, k0) + Vector((random.gauss(0, .018), random.gauss(0, .015), random.gauss(0, .015))); ln = random.uniform(.55, .95) * (1 - .25 * k0); out = random.uniform(.02, .13) * (1 - k0 * .6); sx = random.gauss(0, .045)
    S.append(([root + Vector((sx * k ** .8 + .012 * math.sin(k * 7 + sx * 90), back * out * math.sin(min(1, k * 1.6) * math.pi / 2), -ln * k)) for k in np.linspace(0, 1, 8)], .016, ['tail1', 'tail2', 'tail2']))
tail = ribbons('TailHair', S); S = []
n0, n1 = B['neck1'][0], B['head'][0]
for _ in range(520):
    k = random.random(); y = n0.y + (n1.y - n0.y) * (k * 1.12 - .02); crest = max((v for v in V if abs(v.y - y) < .03 and abs(v.x) < .03), key=lambda v: v.z, default=None)
    if not crest: continue
    ln = random.uniform(.16, .30); fl = .045 + random.uniform(0, .05); root = crest + Vector((random.gauss(0, .008), 0, -.004)); back_ = -face * random.uniform(.0, .05)
    S.append(([root + Vector((-(.02 + fl * 1.5) * math.sin(min(1, u * 1.3) * math.pi / 2), back_ * u, .022 * math.sin(u * math.pi) - ln * u ** 1.4)) for u in np.linspace(0, 1, 7)], .015, ['neck1' if k < .5 else 'neck2']))
mane = ribbons('ManeHair', S)
for a in list(bpy.data.actions):
    a.name = a.name.split('|')[-1]
    if a.name != 'Idle': bpy.data.actions.remove(a)
for p_ in arm.pose.bones: p_.matrix_basis.identity()
import hgait; hgait.make(arm)   # walk, trot, canter, gallop
arm.name = 'Horse'; s = bpy.context.scene; print('HO clips', [(a.name, a.frame_range[:]) for a in bpy.data.actions], s.render.fps)
for o in bpy.data.objects: o.hide_set(False)
d = (1, -.6 * -face, .25); ship.sheet(f'{H}/shots/horse', [('a', (1, face * .6, .2), (0, 0, 1.1), 3), ('b', (-.9, face * -.7, .35), (0, 0, 1.1), 3)], (900, 900))
for n in ('Key', 'ShotCam'): bpy.data.objects.remove(bpy.data.objects[n])
for gait in hgait.G:   # eight moments of every stride, from the side
    arm.animation_data.action = bpy.data.actions[gait]
    for k in range(8): s.frame_set(k * 6); ship.sheet(f'{H}/shots/gait/{gait}{k}', [('a', (1, 0, .06), (0, -.1, 1.15), 2.9)], (380, 330))
for n in ('Key', 'ShotCam'): bpy.data.objects.remove(bpy.data.objects[n])
s.frame_set(0); bpy.ops.wm.save_as_mainfile(filepath=f'{H}/horse_gaits.blend', compress=True)
if 'look' in sys.argv: sys.exit()
objs = [arm] + [o for o in bpy.data.objects if o.type == 'MESH']; ship.ship(objs, 'Animals', 'Horse', 2048, anim=True)

fresh('gun/engraved_silver_revolver.glb'); g = next(o for o in bpy.data.objects if o.type == 'MESH'); bpy.ops.object.select_all(action='DESELECT'); g.select_set(True); bpy.context.view_layer.objects.active = g
m = g.matrix_world.copy(); g.parent = None; g.matrix_world = m; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); k = .27
for v in g.data.vertices: x, y, z = v.co; v.co = (y * k, (x - .30) * k, (z - .26) * k)     # barrel to -Y (Unity +Z), origin in the grip
g.data.flip_normals() if False else None
g.name = 'Revolver'; mm = g.data.materials[0]; mm.name = 'Revolver'; print('HO gun', [round(x, 3) for x in g.dimensions])
steel = mat('RevolverSteel', (.30, .29, .28), .28); next(x for x in steel.node_tree.nodes if x.type == 'BSDF_PRINCIPLED').inputs['Metallic'].default_value = 1; dark = mat('RevolverDark', (.03, .03, .03), .5)
def rod(r, l, at, m, v=32): bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=l, vertices=v, location=at, rotation=(math.pi / 2, 0, 0)); o = bpy.context.object; o.data.materials.append(m); return o
drum = [rod(.0235, .050, (0, -.075, .045), steel)] + [rod(.0062, .036, (math.cos(a) * .0235, -.083, .045 + math.sin(a) * .0235), dark, 12) for a in [q * math.pi / 3 + .5 for q in range(6)]]
for o in drum: o.data.polygons.foreach_set('use_smooth', [len(p.vertices) == 4 for p in o.data.polygons])
ship.sheet(f'{H}/shots/horse', [('c', (1, 0, 0), (0, -.05, 0), .4), ('d', (.5, -.9, .3), (0, 0, 0), .4)], (900, 900))
ship.ship([g] + drum, 'Props', 'Revolver', 2048)
