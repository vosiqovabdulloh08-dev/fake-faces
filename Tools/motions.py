"""Puts the CC0 human clips on one skeleton and exports them for Unity. blender -b --python motions.py"""
import bpy, glob, os, sys
H = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, H); import mocap; bpy.ops.wm.read_factory_settings(use_empty=True); arm = None; keep = []
for f in sorted(glob.glob(f'{H}/patch/m2m/*.glb'), key=lambda f: 'rest-pose' not in f):
    old = set(bpy.data.actions); objs = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=f); n = os.path.basename(f)[:-4]
    new = [a for a in bpy.data.actions if a not in old]; a = max(new, key=lambda a: a.frame_range[1]) if new else None
    here = [o for o in bpy.data.objects if o not in objs]; r = next(o for o in here if o.type == 'ARMATURE')
    if arm is None: arm = r; print('MO bones', [(b.name) for b in r.data.bones], r.scale[:], [o.type for o in here])
    else:
        for o in here: bpy.data.objects.remove(o)
    if a and n != 'rest-pose': a.name = n; a.use_fake_user = True; keep.append(a); print('MO', n, [round(x) for x in a.frame_range])
for a in list(bpy.data.actions):
    if a not in keep: bpy.data.actions.remove(a)
arm.animation_data_clear()
for p in arm.pose.bones: p.matrix_basis.identity()
bpy.ops.object.select_all(action='SELECT')   # Rest.fbx: the plain T pose. The big file stores the pose of its last clip, so Unity must not measure joints from it
bpy.ops.export_scene.fbx(filepath=f'{H}/../Assets/Art/Motion/Rest.fbx', use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=False)
arm.animation_data_create(); fps = bpy.context.scene.render.fps = max(24, bpy.context.scene.render.fps); keep += mocap.all_takes(bpy, arm, fps); arm.animation_data.action = None
for a in keep:
    t = arm.animation_data.nla_tracks.new(); t.name = a.name; s = t.strips.new(a.name, int(a.frame_range[0]), a); s.name = a.name; s.extrapolation = 'NOTHING'
for p in arm.pose.bones: p.matrix_basis.identity()
bpy.context.scene.render.fps = 30 if bpy.context.scene.render.fps < 24 else bpy.context.scene.render.fps
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=f'{H}/../Assets/Art/Motion/Human.fbx', use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=.2)
print('MO done', bpy.context.scene.render.fps, len(keep))
