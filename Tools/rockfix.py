"""Rocks again from the scans. props.py simplified them without joining the seams first, so they came apart in strips. Here: weld, simplify, and for the cliffs close the open back."""
import bpy, bmesh, os, sys
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
H = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, H); import ship
T = {'namaqualand_cliff_01': 26000, 'namaqualand_cliff_02': 34000, 'namaqualand_boulder_02': 9000, 'namaqualand_boulder_05': 9000, 'namaqualand_boulders_01': 12000, 'namaqualand_stones_01': 9000}
for n, target in T.items():
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=f'{H}/patch/models/{n}.glb'); ms = [o for o in bpy.data.objects if o.type == 'MESH']
    for o in ms: mw = o.matrix_world.copy(); o.parent = None; o.data = o.data.copy(); o.data.transform(mw); o.matrix_world.identity()
    for o in bpy.data.objects: o.select_set(o in ms)
    bpy.context.view_layer.objects.active = ms[0]
    if len(ms) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = n
    for x in list(bpy.data.objects):
        if x is not o: bpy.data.objects.remove(x)
    if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.to_mesh(o.data); bm.free()
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons); m = o.modifiers.new('d', 'DECIMATE'); m.ratio = min(1, target / tris); bpy.ops.object.modifier_apply(modifier='d')
    bm = bmesh.new(); bm.from_mesh(o.data); rim = lambda: [e for e in bm.edges if e.is_boundary]; b0 = len(rim())
    if 'cliff' in n:
        for _ in range(6):
            new = {v: sum((e.other_vert(v).co for e in v.link_edges if e.is_boundary), v.co * 0) / 2 for v in {v for e in rim() for v in e.verts} if sum(e.is_boundary for e in v.link_edges) == 2}
            for v, c in new.items(): v.co = v.co.lerp(c, .5)
        # a roof to the back, then a wall down; every point knows which place of the scanned face it copies its picture from
        bmesh.ops.triangulate(bm, faces=bm.faces); tree = BVHTree.FromBMesh(bm); bm.faces.ensure_lookup_table(); front = list(bm.faces); uv = bm.loops.layers.uv.active; tri = [([v.co.copy() for v in f.verts], [l[uv].uv.copy() for l in f.loops]) for f in front]
        back = max(v.co.y for v in bm.verts); low = min(v.co.z for v in bm.verts); xs = [v.co.x for v in bm.verts]; zs = [v.co.z for v in bm.verts]; cx, cz, wx, wz = (min(xs) + max(xs)) / 2, (min(zs) + max(zs)) / 2, (max(xs) - min(xs)) / 2, (max(zs) - min(zs)) / 2
        src = {v: (v.co.x, v.co.z) for e in rim() for v in e.verts}; start = {v: v.co.copy() for v in src}
        def way(c): return (0, -1 if c.z > cz else 1) if abs(c.z - cz) / wz > abs(c.x - cx) / wx else (-1 if c.x > cx else 1, 0)
        for step in range(8):
            old = {}; R = rim()
            for e in R:
                for v in e.verts: old[v.co.copy().freeze()] = v
            for v in [g for g in bmesh.ops.extrude_edge_only(bm, edges=R)['geom'] if isinstance(g, bmesh.types.BMVert)]:
                p = old[v.co.copy().freeze()]; s0 = start[p]; start[v] = s0; k = (step % 4 + 1) / 4
                if step < 4: y = s0.y + (back + .2 - s0.y) * k; v.co = (s0.x, y, low + (s0.z - low) * (1 - .07 * k)); d = way(s0); src[v] = (s0.x + d[0] * (y - s0.y) * .9, s0.z + d[1] * (y - s0.y) * .6)
                else: top = low + (s0.z - low) * .93; v.co = (s0.x, back + .2 + .7 * k, top + (low - top) * k); src[v] = (s0.x, v.co.z)
        bmesh.ops.triangulate(bm, faces=bm.faces); done = set(front)
        def pick(x, z):
            hit = tree.ray_cast(Vector((x, -60, z)), Vector((0, 1, 0))); i = hit[2] if hit[2] is not None else tree.find_nearest(Vector((x, 0, z)))[2]; return i
        for f in bm.faces:
            if f in done: continue
            S = [src[l.vert] for l in f.loops]; mx = sum(p[0] for p in S) / 3; mz = sum(p[1] for p in S) / 3; i = pick(mx, mz); P, U = tri[i]; q = Vector((P[0].x + P[1].x + P[2].x, 0, P[0].z + P[1].z + P[2].z)) / 3
            for l, p in zip(f.loops, S):   # the same scale and direction of the picture as on the face of the rock
                a1, a2 = P[1] - P[0], P[2] - P[0]; det = a1.x * a2.z - a1.z * a2.x; dx, dz = q.x + (p[0] - mx) - P[0].x, q.z + (p[1] - mz) - P[0].z
                if abs(det) < 1e-5: l[uv].uv = U[0]; continue
                s_ = max(-4, min(5, (dx * a2.z - dz * a2.x) / det)); t_ = max(-4, min(5, (dz * a1.x - dx * a1.z) / det)); l[uv].uv = U[0] + (U[1] - U[0]) * s_ + (U[2] - U[0]) * t_
        bmesh.ops.triangulate(bm, faces=bm.faces)
    for f in bm.faces: f.smooth = True
    bm.to_mesh(o.data); bm.free(); c = [v.co for v in o.data.vertices]; lo = [min(p[i] for p in c) for i in range(3)]; hi = [max(p[i] for p in c) for i in range(3)]
    o.data.transform(Matrix.Translation((-(lo[0] + hi[0]) / 2, -(lo[1] + hi[1]) / 2, -lo[2]))); print('FIX', n, tris, '->', len(o.data.polygons), 'border', b0, [round(b - a, 2) for a, b in zip(lo, hi)])
    ship.ship([o], 'Props', n, 1024)
    for m in o.data.materials: m.use_backface_culling = True
    h = max(b - a for a, b in zip(lo, hi)) * 1.1; mid = (0, 0, (hi[2] - lo[2]) / 2); ship.sheet(f'{H}/shots/rock/{n}', [('a', (0, -1, .1), mid, h), ('b', (1, -.6, .2), mid, h), ('c', (0, 1, .2), mid, h), ('d', (-1, .8, .3), mid, h)], (600, 400))
