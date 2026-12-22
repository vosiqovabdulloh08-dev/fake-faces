"""Hero: his own head and hair on a real human body with separate clothes. blender -b --python newbody.py -- SUIT [export]"""
import bpy, bmesh, sys, os, glob, math
import numpy as np
from mathutils import Vector, Matrix
HERE = os.path.dirname(os.path.abspath(__file__)); SRC = os.path.dirname(HERE); sys.path.insert(0, SRC); import ship
bpy.ops.preferences.addon_enable(module='bl_ext.blender_org.mpfb')
from bl_ext.blender_org.mpfb.services.humanservice import HumanService as HS
from bl_ext.blender_org.mpfb.services.targetservice import TargetService as TS
D = os.path.join(bpy.utils.user_resource('EXTENSIONS'), '.user', 'blender_org', 'mpfb', 'data'); MH = SRC + '/mh'
args = sys.argv[sys.argv.index('--') + 1:]; SUIT = args[0]
find = lambda kind, n, ext='mhclo': sorted(glob.glob(f'{D}/{kind}/{n}/*.{ext}') + glob.glob(f'{MH}/*/{kind}/{n}/*.{ext}'))[0]
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete()
m = TS.get_default_macro_info_dict(); m.update(gender=1, age=.5, muscle=.58, weight=.42, height=float(os.environ.get('HT', .545))); m['race'] = dict(asian=.6, caucasian=.4, african=0)
h = HS.create_human(macro_detail_dict=m, scale=.1); h.name = 'Body'
from bl_ext.blender_org.mpfb.services.locationservice import LocationService as LS
for k, w in (('torso/measure-shoulder-dist-incr', .55), ('legs/upperlegs-height-incr', .35), ('legs/lowerlegs-height-incr', .35)): TS.load_target(h, f"{LS.get_mpfb_data('targets')}/{k}.target.gz", weight=w, name=k.split('/')[1])     # broader shoulders, longer legs
arm = HS.add_builtin_rig(h, 'game_engine')
HS.add_mhclo_asset(find('eyes', 'high-poly'), h, asset_type='Eyes', subdiv_levels=0)
wear = {}
for n, short in ((SUIT, 'Suit'), ('culturalibre_male_boots', 'Boots'), ('toigo_gloves_short', 'Gloves')):
    old = set(bpy.data.objects); HS.add_mhclo_asset(find('clothes', n), h, asset_type='Clothes', subdiv_levels=0)
    for o in set(bpy.data.objects) - old:
        if o.type == 'MESH': o.name = short; wear[short] = o
for o in [o for o in bpy.data.objects if o.type == 'MESH']:
    bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    if o.data.shape_keys: bpy.ops.object.shape_key_remove(all=True, apply_mix=True)
    for mod in list(o.modifiers):
        if mod.type == 'SUBSURF': o.modifiers.remove(mod)
        elif mod.type == 'MASK': bpy.ops.object.modifier_apply(modifier=mod.name)
eye = next(o for o in bpy.data.objects if 'high-poly' in o.name); ev = [eye.matrix_world @ v.co for v in eye.data.vertices]; ez = sum(p.z for p in ev) / len(ev); ey = min(p.y for p in ev); bpy.data.objects.remove(eye)
B = {b.name: arm.matrix_world @ b.head_local for b in arm.data.bones}; print('NB eye', round(ez, 3), round(ey, 3), {k: [round(x, 3) for x in v] for k, v in B.items() if '_0' not in k or 'spine' in k or 'neck' in k})
# his own head
want = ['Head', 'Hair', 'Eyes', 'Scarf', 'ScarfFront', 'Skin']
with bpy.data.libraries.load(f'{HERE}/hero_fit.blend') as (a, b): b.objects = list(want)
head = {}
for n, o in zip(want, b.objects):
    bpy.context.scene.collection.objects.link(o); w = o.matrix_world.copy(); o.parent = None; o.matrix_world = w; bpy.context.view_layer.update()
    for md in list(o.modifiers): o.modifiers.remove(md)
    head[n] = o
hv = [head['Eyes'].matrix_world @ v.co for v in head['Eyes'].data.vertices]; hz = sum(p.z for p in hv) / len(hv); hy = min(p.y for p in hv)
move = Vector((0, ey - hy + float(os.environ.get('DY', 0)), ez - hz)); print('NB move', move)
for n, o in head.items(): o.data.transform(Matrix.Translation(Vector((0, ey, ez))) @ Matrix.Scale(.97 if 'Scarf' in n else .885, 4) @ Matrix.Translation(-Vector((0, ey, ez))) @ Matrix.Translation(move) @ o.matrix_world); o.matrix_world = Matrix.Identity(4)
def rig(o):
    o.parent = arm; o.matrix_parent_inverse = arm.matrix_world.inverted(); md = o.modifiers.new('Armature', 'ARMATURE'); md.object = arm
for o in head.values(): rig(o)
# body: only the neck and the wrists are left, the face of the body goes away
nk = B['neck_01']; hd = B['head']; mw = h.matrix_world; gi = {g.index: g.name for g in h.vertex_groups}
bm = bmesh.new(); bm.from_mesh(h.data); dl = bm.verts.layers.deform.verify(); kill = []
for v in bm.verts:
    p = mw @ v.co; w = {gi[i]: k for i, k in v[dl].items()}; k_head = w.get('head', 0); t = (p.z - nk.z) / (hd.z - nk.z)
    if k_head > .55 or p.z > hd.z + .02: kill.append(v)
    elif t > .2 and abs(p.x) < .1: q = 1 - .06 * min(1, (t - .2) / .5); ax = nk.lerp(hd, min(1, max(0, t))); p.x *= q; p.y = ax.y + (p.y - ax.y) * q; v.co = mw.inverted() @ p
bmesh.ops.delete(bm, geom=kill, context='VERTS'); bm.to_mesh(h.data); bm.free()
bpy.context.scene['stage'] = 1
objs = [h, *wear.values(), *head.values()]
for o in objs: print('NB part', o.name, len(o.data.polygons), [x.name for x in o.data.materials], [round(min((o.matrix_world @ v.co)[i] for v in o.data.vertices), 3) for i in (0, 1, 2)], [round(max((o.matrix_world @ v.co)[i] for v in o.data.vertices), 3) for i in (0, 1, 2)])
if os.path.exists(HERE + '/dress.py'): exec(open(HERE + '/dress.py', encoding='utf-8').read())
bpy.ops.wm.save_as_mainfile(filepath=f'{HERE}/hero_new.blend', compress=True)
ship.sheet(SRC + '/shots/fix/neck', [('a', (.7, .7, .1), (0, 0, 1.5), .42), ('b', (1, -.1, .05), (0, 0, 1.5), .42), ('c', (0, 1, .1), (0, 0, 1.5), .42), ('d', (.5, -.85, .05), (0, 0, 1.5), .42)], (620, 620))
ship.sheet(SRC + '/shots/fix/nb', [('a', (0, -1, 0), (0, 0, .9), 1.95), ('b', (1, 0, 0), (0, 0, .9), 1.95), ('c', (0, 1, 0), (0, 0, .9), 1.95), ('d', (.6, -.8, 0), (0, 0, 1.45), .75)], (620, 820))
