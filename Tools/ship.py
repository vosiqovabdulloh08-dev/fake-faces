"""Blender -> Unity: FBX plus a materials json and its textures (mask = metal R, occlusion G, smoothness A)."""
import bpy, json, os
import numpy as np

ART = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Assets', 'Art')


def pixels(img):
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32); img.pixels.foreach_get(a)
    return a.reshape(img.size[1], img.size[0], 4)


def save(arr, path, size=None):
    img = bpy.data.images.new('tmp', arr.shape[1], arr.shape[0], alpha=True)
    img.alpha_mode = 'CHANNEL_PACKED'; img.pixels.foreach_set(arr.astype(np.float32).ravel())
    if size and max(arr.shape[:2]) > size: img.scale(size, size)
    img.filepath_raw = path; img.file_format = 'PNG'; img.save(); bpy.data.images.remove(img)


def source(socket, depth=0):
    """First image feeding a socket, and which channel it passes through."""
    if not socket or not socket.is_linked or depth > 8: return None, None
    link = socket.links[0]; n = link.from_node
    if n.type == 'TEX_IMAGE': return n.image, link.from_socket.name
    chan = link.from_socket.name if n.type in ('SEPARATE_COLOR', 'SEPRGB') else None
    for s in n.inputs:
        img, c = source(s, depth + 1)
        if img: return img, chan or c
    return None, None


def material(m, folder, size, done={}):
    b = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None) if m.node_tree else None
    d = {'name': m.name, 'color': [1, 1, 1], 'metal': 0.0, 'smooth': 0.3, 'base': '', 'normal': '', 'mask': '', 'cut': False, 'glow': [0, 0, 0]}
    if not b: return d
    i = b.inputs
    def out(img, kind):
        key = (img.name, kind, folder)
        if key not in done:
            done[key] = f'{bpy.path.clean_name(os.path.splitext(img.name)[0])}_{kind}.png'
            save(pixels(img), f'{ART}/{folder}/{done[key]}', size)
        return done[key]
    img, _ = source(i['Base Color'])
    if img: d['base'] = out(img, 'b')
    else: d['color'] = list(i['Base Color'].default_value)[:3]
    img, _ = source(i['Normal'])
    if img: d['normal'] = out(img, 'n')
    d['metal'], d['smooth'] = i['Metallic'].default_value, 1 - i['Roughness'].default_value
    rough, rc = source(i['Roughness'])
    if rough:
        key = (rough.name, 'm', folder)
        if key not in done:
            p = pixels(rough); packed = rc in ('Green', 'G')
            mask = np.zeros_like(p); mask[..., 1] = p[..., 0] if packed and p[..., 0].mean() > .05 else 1
            mask[..., 0] = p[..., 2] if source(i['Metallic'])[0] else d['metal']
            mask[..., 3] = 1 - p[..., 1]
            done[key] = f'{bpy.path.clean_name(os.path.splitext(rough.name)[0])}_m.png'
            save(mask, f'{ART}/{folder}/{done[key]}', size)
        d['mask'] = done[key]
    d['cut'] = bool(i['Alpha'].is_linked)
    if i['Emission Strength'].default_value > 0 and not i['Emission Color'].is_linked:
        d['glow'] = [c * i['Emission Strength'].default_value for c in list(i['Emission Color'].default_value)[:3]]
    return d


def ship(objs, folder, name, size=2048, anim=False):
    os.makedirs(f'{ART}/{folder}', exist_ok=True)
    mats = {s.material for o in objs if o.type == 'MESH' for s in o.material_slots if s.material}
    with open(f'{ART}/{folder}/{name}.json', 'w', encoding='utf-8') as f:
        json.dump({'mats': [material(m, folder, size) for m in sorted(mats, key=lambda m: m.name)]}, f, indent=1)
    for o in bpy.context.view_layer.objects: o.select_set(False)
    for o in objs: o.hide_set(False); o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=f'{ART}/{folder}/{name}.fbx', use_selection=True, object_types={'MESH', 'ARMATURE', 'EMPTY'},
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=not any(o.type == 'ARMATURE' for o in objs),
        add_leaf_bones=False, use_armature_deform_only=False, mesh_smooth_type='FACE', use_mesh_modifiers=True, use_tspace=False,
        bake_anim=anim, bake_anim_use_all_actions=anim, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0)
    print('SHIP', name, sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs if o.type == 'MESH'), 'tris', len(mats), 'mats')


def sheet(path, shots, res=(600, 900), target=None):
    """Render orthographic views. shots: (name, direction, centre, height)"""
    from mathutils import Vector
    s = bpy.context.scene
    for e in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
        try: s.render.engine = e; break
        except TypeError: pass
    s.render.resolution_x, s.render.resolution_y = res; s.render.resolution_percentage = 100
    s.view_settings.view_transform = 'AgX'
    if not s.world: s.world = bpy.data.worlds.new('w')
    s.world.use_nodes = True
    bg = next(n for n in s.world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.5, .55, .6, 1); bg.inputs[1].default_value = .7
    if 'Key' not in bpy.data.objects:
        l = bpy.data.lights.new('Key', 'SUN'); l.energy = 3; l.angle = .1; o = bpy.data.objects.new('Key', l); s.collection.objects.link(o); o.rotation_euler = (.9, .15, .5)
    c = bpy.data.objects.get('ShotCam') or bpy.data.objects.new('ShotCam', bpy.data.cameras.new('ShotCam'))
    if c.name not in s.collection.objects: s.collection.objects.link(c)
    s.camera = c; c.data.type = 'ORTHO'; c.data.clip_end = 500
    for n, d, at, h in shots:
        d = Vector(d).normalized(); c.location = Vector(at) + d * max(6, h * 2); c.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); c.data.ortho_scale = h
        s.render.filepath = f'{path}_{n}.png'; bpy.ops.render.render(write_still=True)
