# runs inside newbody.py: fits and colours the clothes
from mathutils.bvhtree import BVHTree
suit, boots, gloves = wear['Suit'], wear['Boots'], wear['Gloves']; sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(max(0, min(1, (x - a) / (b - a))))
def img_of(m): b = next(q for q in m.node_tree.nodes if q.type == 'BSDF_PRINCIPLED'); return b, ship.source(b.inputs['Base Color'])[0]
def tinted(m, name, colour, level, rough, keep=.15):
    """A copy of the material whose picture keeps its folds and seams but has another colour."""
    n = m.copy(); n.name = name; b, img = img_of(n); p = ship.pixels(img).copy(); l = p[..., :3].mean(2, keepdims=True); used = p[..., 3] > .5
    return n, b, img, p, l
def paint_mat(m, name, colour, rough, faces_px, gamma=1.0, contrast=1.0):
    n = m.copy(); n.name = name; b, img = img_of(n); p = ship.pixels(img).copy(); l = p[..., :3].mean(2, keepdims=True); mean = float(np.median(faces_px)); f = np.clip(1 + (l / max(mean, .02) - 1) * contrast, .25, 1.9); p[..., :3] = np.clip(np.array(colour) * f, 0, 1); p[..., 3] = 1
    new = bpy.data.images.new(name + '_tex', p.shape[1], p.shape[0], alpha=False); new.pixels.foreach_set(p.astype(np.float32).ravel()); new.pack()
    for nd in n.node_tree.nodes:
        if nd.type == 'TEX_IMAGE' and nd.image == img: nd.image = new
    for lk in list(b.inputs['Alpha'].links): n.node_tree.links.remove(lk)
    for lk in list(b.inputs['Roughness'].links): n.node_tree.links.remove(lk)
    b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = 0; return n
# the suit is three garments: find them by connected pieces and the colour of their cloth
bm = bmesh.new(); bm.from_mesh(suit.data); bm.faces.ensure_lookup_table(); uv = bm.loops.layers.uv.active; _, im = img_of(suit.data.materials[0]); px = ship.pixels(im); H_, W_ = px.shape[:2]; mws = suit.matrix_world
seen = set(); kind = {}; lum = {'jacket': [], 'shirt': [], 'jeans': []}
for f0 in bm.faces:
    if f0.index in seen: continue
    st = [f0]; seen.add(f0.index); isl = []
    while st:
        f = st.pop(); isl.append(f)
        for e in f.edges:
            for g_ in e.link_faces:
                if g_.index not in seen: seen.add(g_.index); st.append(g_)
    cs = [];
    for f in isl:
        u = sum((l[uv].uv for l in f.loops), Vector((0, 0))) / len(f.loops); cs.append(px[int(u.y % 1 * H_) % H_, int(u.x % 1 * W_) % W_, :3])
    c = np.mean(cs, 0); zs = [(mws @ v.co).z for f in isl for v in f.verts]; k = 'jeans' if min(zs) < .3 else 'jacket' if c[0] < c[1] * 1.04 and max(c) - min(c) < .09 else 'shirt'
    if len(isl) > 3: print('NB piece', len(isl), [round(float(x), 2) for x in c], round(min(zs), 2), round(max(zs), 2), k)
    for f in isl: kind[f.index] = k
    lum[k] += [float(np.mean(x)) for x in cs]
base = suit.data.materials[0]; order = ['jacket', 'shirt', 'jeans']; look_ = {'jacket': ('HeroJacket', (.40, .27, .18), .62, 1.0), 'shirt': ('HeroShirt', (.74, .68, .57), .9, .5), 'jeans': ('HeroJeans', (.24, .29, .38), .9, .8)}
mats = [paint_mat(base, look_[k][0], look_[k][1], look_[k][2], lum[k] or [.3], contrast=look_[k][3]) for k in order]
for f in bm.faces: f.material_index = order.index(kind[f.index])
# straight jeans over the boots: as wide as the jacket asks for, without a waist of a dancer
inv = mws.inverted(); hip_, knee, ankle = B['thigh_l'], B['calf_l'], B['foot_l']
jv = {v for f in bm.faces if f.material_index == 2 for v in f.verts}; cv = {v for f in bm.faces if f.material_index == 0 for v in f.verts}
def axis(z):
    a_, b_ = (hip_, knee) if z > knee.z else (knee, ankle); return a_.lerp(b_, max(0, min(1, (a_.z - z) / (a_.z - b_.z))))
for v in jv:
    p = mws @ v.co; s_ = 1 if p.x > 0 else -1; ax = axis(p.z); c = Vector((s_ * ax.x, ax.y, p.z)); k = .90 + .28 * sm(.02, .22, hip_.z - p.z)      # slim where the jacket covers them, then straight
    k += .16 * sm(0, .5, hip_.z - .15 - p.z)
    q = c + (p - c) * k; q.z = p.z; below = p.z < hip_.z - .06; q.x = s_ * max(s_ * q.x, .006) if below else q.x; v.co = inv @ q
# a man, not a box: full chest, narrow waist, hollow back, flat belly; jacket and shirt go through the same shape
gn = {g.index: g.name for g in suit.vertex_groups}; dl = bm.verts.layers.deform.verify()
def curve(z, pts):
    for (z0, a0), (z1, a1) in zip(pts, pts[1:]):
        if z <= z1: return a0 + (a1 - a0) * sm(z0, z1, z)
    return pts[-1][1]
WIDE = [(.84, .97), (.96, .95), (1.09, .86), (1.30, 1.04), (1.40, 1.03), (1.50, 1)]; FRONT = [(.84, .90), (.98, .88), (1.12, .80), (1.31, 1.06), (1.42, 1.02), (1.50, 1)]; BACK = [(.84, 1.0), (.96, .98), (1.10, .80), (1.30, 1.02), (1.42, 1), (1.50, 1)]
hem = min((mws @ v.co).z for v in cv); ARM = [(B['upperarm_l'], B['lowerarm_l']), (B['lowerarm_l'], B['hand_l'])]
for v in {w for f in bm.faces if f.material_index < 2 for w in f.verts}:
    p = mws @ v.co; w = {gn[i]: k for i, k in v[dl].items()}; tot = sum(w.values()) or 1; arms = sum(k for n, k in w.items() if 'arm' in n or 'hand' in n or any(t in n for t in ('thumb', 'index', 'middle', 'ring', 'pinky'))) / tot; q = p.copy(); cy = -.018
    q.x *= curve(p.z, WIDE); q.y = cy + (p.y - cy) * curve(p.z, FRONT if p.y < cy else BACK)
    if p.z < 1.10: q.z = 1.10 - (1.10 - p.z) * .74      # a shorter jacket: longer legs, the belt and the holster can be seen
    p = p.lerp(q, 1 - arms)
    if arms > .5:       # slimmer sleeves
        s_ = 1 if p.x > 0 else -1; best = None
        for a_, b_ in ARM:
            a_, b_ = Vector((s_ * a_.x, a_.y, a_.z)), Vector((s_ * b_.x, b_.y, b_.z)); d_ = b_ - a_; t = max(0, min(1, (p - a_).dot(d_) / d_.length_squared)); c = a_ + d_ * t
            if best is None or (p - c).length < (p - best[0]).length: best = (c, t)
        p = best[0] + (p - best[0]) * (1 - .13 * sm(.5, 1, arms))
    v.co = inv @ p
bb = bmesh.new(); bb.from_mesh(boots.data); mb = boots.matrix_world; bmesh.ops.delete(bb, geom=[v for v in bb.verts if (mb @ v.co).z > ankle.z + .10], context='VERTS'); bb.to_mesh(boots.data); bb.free()
suit.data.materials.clear()
for m_ in mats: suit.data.materials.append(m_)
# the shirt collar is hidden by the scarf: above its lower edge it only sticks out in shreds
sz = [(head['Scarf'].matrix_world @ v.co).z for v in head['Scarf'].data.vertices]; cut = min(sz) + .02; print('NB scarf', min(sz), max(sz))
bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index == 1 and (mws @ f.calc_center_median()).z > cut], context='FACES')
bm.to_mesh(suit.data); bm.free()
for o, nm, col, ro in ((boots, 'HeroBoots', (.29, .19, .13), .6), (gloves, 'HeroGloves', (.33, .23, .16), .7)):
    mt = o.data.materials[0]; b, im = img_of(mt)
    if im: p = ship.pixels(im); o.data.materials[0] = paint_mat(mt, nm, col, ro, p[..., :3].mean(2)[p[..., 3] > .5], contrast=.7)
    else: n = mt.copy(); n.name = nm; b = img_of(n)[0]; b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = ro; o.data.materials[0] = n
for o in (suit,):     # rounder folds
    s = o.modifiers.new('s', 'SUBSURF'); s.levels = 1; bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_move_to_index(modifier='s', index=0); bpy.ops.object.modifier_apply(modifier='s')
for o in (suit, boots, gloves):
    for p in o.data.polygons: p.use_smooth = True
# of the old skin only the neck and the ears stay
sk = head['Skin']; bm = bmesh.new(); bm.from_mesh(sk.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < 1.33 or abs(v.co.x) > .2], context='VERTS'); bm.to_mesh(sk.data); bm.free(); z_ = [v.co.z for v in sk.data.vertices]; print('NB skin left', len(z_), min(z_) if z_ else '', max(z_) if z_ else '')
tone = []; _, si = img_of(sk.data.materials[0]); sp = ship.pixels(si); su = sk.data.uv_layers.active.data
for p in sk.data.polygons:
    if p.center.z < 1.56:
        for l_ in p.loop_indices: u = su[l_].uv; tone.append(sp[int(u.y % 1 * sp.shape[0]) % sp.shape[0], int(u.x % 1 * sp.shape[1]) % sp.shape[1], :3])
tone = np.median(np.array(tone), 0); print('NB skin tone', tone, si.colorspace_settings.name)
nm = bpy.data.materials.new('HeroNeck'); nm.use_nodes = True; b = next(q for q in nm.node_tree.nodes if q.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = (*[float(x) ** 2.2 for x in tone], 1); b.inputs['Roughness'].default_value = .6; h.data.materials.clear(); h.data.materials.append(nm)
for p in h.data.polygons: p.use_smooth = True
# the old skin ends in a torn line: its last rows sink into the new neck, so the two meet without a step
bm = bmesh.new(); bm.from_mesh(sk.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0002); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < 1.552 and v.co.y > B['neck_01'].y - .045], context='VERTS')
ringed = {v: 0 for e in bm.edges if e.is_boundary for v in e.verts if v.co.z < 1.535}; edge = list(ringed)
for n_ in range(1, 9):
    nxt = {o_ for v in edge for e in v.link_edges for o_ in e.verts if o_ not in ringed}; ringed.update({v: n_ for v in nxt}); edge = list(nxt)
ax0, ax1 = B['neck_01'], B['head']
for v, n_ in ringed.items():
    t = max(0, min(1, (v.co.z - ax0.z) / (ax1.z - ax0.z))); c = ax0.lerp(ax1, t); d_ = Vector((v.co.x - c.x, v.co.y - c.y, 0))
    if d_.length > .02: v.co -= d_.normalized() * (.013 * (1 - n_ / 9) ** 1.5)
bm.to_mesh(sk.data); bm.free()
# the face is a mask: its edge under the jaw and behind the ears sinks in the same way
fc = head['Head']; bm = bmesh.new(); bm.from_mesh(fc.data); ringed = {v: 0 for e in bm.edges if e.is_boundary for v in e.verts if v.co.z < 1.54 and v.co.y > -.115}; edge = list(ringed); print('NB face edge', len(edge))
for n_ in range(1, 12):
    nxt = {o_ for v in edge for e in v.link_edges for o_ in e.verts if o_ not in ringed and o_.co.z < 1.55}; ringed.update({v: n_ for v in nxt}); edge = list(nxt)
for v, n_ in ringed.items():
    t = max(0, min(1, (v.co.z - ax0.z) / (ax1.z - ax0.z))); c = ax0.lerp(ax1, t); d_ = Vector((v.co.x - c.x, v.co.y - c.y, 0))
    if d_.length > .02: v.co -= d_.normalized() * (.010 * (1 - n_ / 12) ** 1.4)
bm.to_mesh(fc.data); bm.free()
# at the back the scarf goes inside the collar of the jacket, not through it
sc = head['Scarf']; ys = [v.co.y for v in sc.data.vertices]; cy = (min(ys) + max(ys)) / 2
for v in sc.data.vertices: k = 1 - .30 * sm(cy - .01, cy + .05, v.co.y); v.co.x *= k; v.co.y = cy + (v.co.y - cy) * k; v.co.z -= .026 * sm(cy - .02, cy + .04, v.co.y)
# the triangle of the scarf lies on the shirt instead of hanging in the air
dg = bpy.context.evaluated_depsgraph_get(); pts, fcs = [], []
for o in (suit, h): k = len(pts); pts += [o.matrix_world @ v.co for v in o.data.vertices]; fcs += [[i + k for i in p.vertices] for p in o.data.polygons]
tree = BVHTree.FromPolygons(pts, fcs); sf = head['ScarfFront']; A, y = [], []
for v in sf.data.vertices:
    hit = tree.ray_cast(Vector((v.co.x, -1, v.co.z)), Vector((0, 1, 0)))[0]
    if hit: A.append([1, v.co.x, v.co.x ** 2, v.co.z, v.co.z ** 2, v.co.z * v.co.x ** 2]); y.append(hit.y - v.co.y)
fit_, *_ = np.linalg.lstsq(np.array(A), np.array(y), rcond=None); back = max(y)
res = [yy - float(np.dot(a, fit_)) for a, yy in zip(A, y)]; print('NB scarf gap', min(y), max(y), 'residual', min(res), max(res)); lift = float(np.percentile(res, 12))
for v in sf.data.vertices: v.co.y += float(np.dot([1, v.co.x, v.co.x ** 2, v.co.z, v.co.z ** 2, v.co.z * v.co.x ** 2], fit_)) + lift - .004
import swing
swing.coat(arm, suit, sorted({i for p in suit.data.polygons if p.material_index == 0 for i in p.vertices}), B['spine_01'].z + .05); swing.strand(arm, sf, 'scarf', 'spine_03', max(v.co.z for v in sf.data.vertices) - .02, 2, .04)
# the armholes of the jacket are open: what shows through them is lining of the same cloth, not the pale shirt
lining = [f for f in suit.data.polygons if f.material_index == 1 and abs((suit.matrix_world @ f.center).x) > .09]; print('NB lining', len(lining), 'of', sum(f.material_index == 1 for f in suit.data.polygons))
for f in lining: f.material_index = 0
objs = [h, suit, boots, gloves, *head.values()]
keepb = {b_.name for b_ in arm.data.bones}
for o in objs:
    for g_ in list(o.vertex_groups):
        if g_.name not in keepb: o.vertex_groups.remove(g_)
low = min((boots.matrix_world @ v.co).z for v in boots.data.vertices); top = max(v.co.z for v in head['Hair'].data.vertices); print('NB TALL', round(top - low, 3), 'boots', low)
lift = Matrix.Translation((0, 0, -.011 - low))     # longer legs grew downwards: the soles go back to the ground
for o in (arm, *objs): o.data.transform(o.matrix_world.inverted() @ lift @ o.matrix_world)
arm.name = 'Hero'; arm.data.name = 'Hero'
if 'export' in args: ship.ship([arm] + objs, 'Hero', 'Hero', 4096)
