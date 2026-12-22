"""Real human motion (CMU mocap, BVH) on the skeleton of our clips. Used by motions.py."""
import math, os
from mathutils import Matrix, Vector, Quaternion
MAP = {'pelvis': 'Hips', 'spine_01': 'LowerBack', 'spine_02': 'Spine', 'spine_03': 'Spine1', 'neck_01': 'Neck1', 'head': 'Head'}
for s, S in (('l', 'Left'), ('r', 'Right')):
    MAP |= {f'clavicle_{s}': f'{S}Shoulder', f'upperarm_{s}': f'{S}Arm', f'lowerarm_{s}': f'{S}ForeArm', f'hand_{s}': f'{S}Hand', f'thigh_{s}': f'{S}UpLeg', f'calf_{s}': f'{S}Leg', f'foot_{s}': f'{S}Foot', f'ball_{s}': f'{S}ToeBase'}
LIMB = {f'{a}_{s}': b.format(S) for s, S in (('l', 'Left'), ('r', 'Right')) for a, b in (('upperarm', '{}ForeArm'), ('lowerarm', '{}Hand'), ('thigh', '{}Leg'), ('calf', '{}Foot'))}
C = Matrix(((1, 0, 0), (0, 0, -1), (0, 1, 0)))   # BVH: Y up, looks to +Z. Blender: Z up, looks to -Y

def apart(a, b):
    g = a.to_quaternion().rotation_difference(b.to_quaternion()).angle; return min(g, 2 * math.pi - g)

class Take:
    def __init__(t, path):
        t.j = {}; t.order = []; stack = []; n = 0; rows = None
        for line in open(path):
            w = line.split()
            if not w: continue
            if rows is not None: rows.append([float(x) for x in w]); continue
            if w[0] in ('ROOT', 'JOINT'): cur = w[1]; t.order.append(cur); t.j[cur] = [stack[-1] if stack else None, None, None, 0]
            elif w[0] == 'End': cur = None
            elif w[0] == '{': stack.append(cur)
            elif w[0] == '}': stack.pop()
            elif w[0] == 'OFFSET' and cur: t.j[cur][1] = Vector(map(float, w[1:]))
            elif w[0] == 'CHANNELS': t.j[cur][2] = w[2:]; t.j[cur][3] = n; n += int(w[1])
            elif w[0] == 'Frame': t.dt = float(w[2]); rows = []
        t.rows = rows; t.cache = {}
    def pose(t, f):
        """World rotation and place of every joint, in Blender axes."""
        f = max(0, min(len(t.rows) - 1, f))
        if f in t.cache: return t.cache[f]
        r = t.rows[f]; R = {}; P = {}
        for n in t.order:
            p, off, ch, i = t.j[n]; m = Matrix.Identity(3); pos = off.copy() if p else Vector()
            for k, c in enumerate(ch):
                v = r[i + k]
                if c.endswith('position'): pos['XYZ'.index(c[0])] = v
                else: m = m @ Matrix.Rotation(math.radians(v), 3, c[0])
            R[n] = R[p] @ m if p else m; P[n] = P[p] + R[p] @ pos if p else pos
        t.cache[f] = ({n: (C @ R[n] @ C.transposed()) for n in R}, {n: C @ P[n] for n in P}); return t.cache[f]

def cycle(t):
    both = [c for c in (stride(t, 'LeftFoot'), stride(t, 'RightFoot')) if c]; return min(both) if both else None

def stride(t, foot):
    """Best single stride (left heel to left heel): the pose at the end equals the pose at the start."""
    n = len(t.rows); ahead = []
    for f in range(0, n, 2):
        _, p = t.pose(f); a, b = t.pose(max(1, f - 20))[1]['Hips'], t.pose(min(n - 1, f + 20))[1]['Hips']; d = (b - a); d.z = 0; ahead.append((p[foot] - p['Hips']).dot(d.normalized()) if d.length > .5 else -99)
    top = [2 * i for i in range(1, len(ahead) - 1) if ahead[i] > 1 and ahead[i] == max(ahead[max(0, i - 6):i + 7])]; best = None
    for a, b in zip(top, top[1:]):
        if not .5 < (b - a) * t.dt < 1.7 or a < (b - a) / 6 + 2: continue
        ra, rb = t.pose(a)[0], t.pose(b)[0]; e = sum(apart(ra[k], rb[k]) for k in MAP.values())
        if best is None or e < best[0]: best = (e, a, b)
    return best

def calm(t, sec):
    """Quietest stretch of a standing take."""
    n = int(sec / t.dt); best = None
    for a in range(40, len(t.rows) - n - 1, 24):
        ra, rb = t.pose(a)[0], t.pose(a + n)[0]; e = sum(apart(ra[k], rb[k]) for k in MAP.values()) + 2 * max((t.pose(a + n * k // 12)[1]['Hips'] - t.pose(a)[1]['Hips']).length for k in range(13))
        if best is None or e < best[0]: best = (e, a, a + n)
    return best

RUNS = ('real-jog', 'real-run', 'real-run2', 'real-run3')
def loose(bn, m, raw):
    """The joggers held their fists at the chin: open the elbow, let the forearm hang lower."""
    q = m.to_quaternion(); raw[bn] = q; s = bn[-2:]
    if bn.startswith('lowerarm'): u = raw['upperarm' + s]; raw['open' + s] = u @ Quaternion().slerp(u.inverted() @ q, .74); return raw['open' + s].to_matrix()
    if bn.startswith('hand'): return (raw['open' + s] @ (raw['lowerarm' + s].inverted() @ q)).to_matrix()
    return m

def balance(t, a, b, Y, T, fix, rest):
    """Standing takes lean on one leg with a tilted pelvis. Turns that make the average pose nearly mirror-even; breathing and sway stay."""
    mean = {}
    for bn in rest:
        acc = [0.0] * 4; first = None
        for f in range(a, b, 8):
            q = (Y @ t.pose(f)[0][MAP[bn]] @ T[0][MAP[bn]].transposed() @ (fix[bn].to_matrix() if bn in fix else Matrix.Identity(3))).to_quaternion(); first = first or q
            if first.dot(q) < 0: q.negate()
            acc = [x + y for x, y in zip(acc, q)]
        mean[bn] = Quaternion(acc).normalized()
    out = {}
    for bn, q in mean.items():
        o = mean[bn[:-2] + {'_l': '_r', '_r': '_l'}[bn[-2:]] if bn[-2:] in ('_l', '_r') else bn]; o = Quaternion((o.w, o.x, -o.y, -o.z))
        if q.dot(o) < 0: o.negate()
        goal = q.slerp(q.slerp(o, .5), .85); easy = .85 if bn[:-2] in ('foot', 'ball') else .7 if bn[:-2] in ('thigh', 'calf') else .5 if bn == 'pelvis' else 0   # straight knees, flat soles
        i_ = Quaternion((1, 0, 0, 0)); i_ = i_ if goal.dot(i_) >= 0 else -i_; out[bn] = goal.slerp(i_, easy) @ q.inverted()
    return out

def bake(bpy, arm, path, name, fps, stand=0, fingers=None):
    t = Take(path); e, a, b = calm(t, stand) if stand else cycle(t); T = t.pose(0); N = round((b - a) * t.dt * fps); mix = max(2, N // (4 if stand else 6))
    rest = {bn: arm.data.bones[bn].matrix_local.to_3x3() for bn in MAP}; kids = {x: {'upperarm': 'lowerarm', 'lowerarm': 'hand', 'thigh': 'calf', 'calf': 'foot'}[x[:-2]] + x[-2:] for x in LIMB}
    fix = {x: (arm.data.bones[kids[x]].head_local - arm.data.bones[x].head_local).normalized().rotation_difference((T[1][LIMB[x]] - T[1][MAP[x]]).normalized()) for x in LIMB}
    leg = lambda h, f: h.z - f.z
    k = leg(arm.data.bones['pelvis'].head_local, (arm.data.bones['foot_l'].head_local + arm.data.bones['foot_r'].head_local) / 2) / leg(T[1]['Hips'], (T[1]['LeftFoot'] + T[1]['RightFoot']) / 2)
    go = t.pose(b)[1]['Hips'] - t.pose(a)[1]['Hips']
    if stand: v = t.pose(a)[0]['Hips'] @ Vector((0, -1, 0)); yaw = -math.atan2(v.x, -v.y)
    else: yaw = -math.atan2(go.x, -go.y)
    Y = Matrix.Rotation(yaw, 3, 'Z'); floor = min(min(t.pose(f)[1][s].z for s in ('LeftFoot', 'RightFoot')) for f in range(a, b, 3)) - T[1]['LeftFoot'].z
    def at(x):   # x: frame of the take, may be fractional; returns rotations, hip place
        f = math.floor(x); u = x - f; (r0, p0), (r1, p1) = t.pose(f), t.pose(f + 1); return {q: r0[q].to_quaternion().slerp(r1[q].to_quaternion(), u) for q in MAP.values()}, p0['Hips'].lerp(p1['Hips'], u)
    step = (b - a) / N; mean = sum((t.pose(a + int(i * step))[1]['Hips'] - go * (i / N) for i in range(N)), Vector()) / N
    even = balance(t, a, b, Y, T, fix, rest) if stand else {}
    act = bpy.data.actions.new(name); arm.animation_data_create(); arm.animation_data.action = act; bones = [x.name for x in arm.data.bones if x.name in MAP]; last = {}
    for i in range(N + 1):
        j = i % N; rot, hip = at(a + j * step); hip = hip - go * (j / N)
        if j > N - mix:   # the last frames melt into the ones before the first
            w = (j - N + mix) / mix; w = w * w * (3 - 2 * w); r2, h2 = at(a + (j - N) * step); h2 = h2 - go * ((j - N) / N); rot = {q: rot[q].slerp(r2[q], w) for q in rot}; hip = hip.lerp(h2, w)
        world = {}; raw = {}; turn = {}
        for bn in bones:
            q = MAP[bn]; D = Y @ rot[q].to_matrix() @ T[0][q].transposed(); m = D @ (fix[bn].to_matrix() if bn in fix else Matrix.Identity(3)); m = (even[bn] @ m.to_quaternion()).to_matrix() if bn in even else m; m = loose(bn, m, raw) if name in RUNS else m; turn[bn] = m; m = m @ rest[bn]; world[bn] = m; p = arm.data.bones[bn].parent
            pm = world.get(p.name) if p else None; pr = p.matrix_local.to_3x3() if p else Matrix.Identity(3); local = (pr.inverted() @ rest[bn]).inverted() @ ((pm if pm is not None else pr).inverted() @ m); qq = local.to_quaternion()
            if bn in last and last[bn].dot(qq) < 0: qq.negate()
            last[bn] = qq; pb = arm.pose.bones[bn]; pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = qq; pb.keyframe_insert('rotation_quaternion', frame=i)
        d = Y @ (hip - mean); z = (hip.z - T[1]['Hips'].z - floor) * k; hd = {x: arm.data.bones[x].head_local for x in bones}
        if stand:   # the hips are as high as the straighter leg needs
            legs = [[('pelvis', f'thigh_{s}'), (f'thigh_{s}', f'calf_{s}'), (f'calf_{s}', f'foot_{s}')] for s in 'lr']; z = max(sum((hd[c] - hd[p] - turn[p] @ (hd[c] - hd[p])).z for p, c in leg_) for leg_ in legs)
        pb = arm.pose.bones['pelvis']; off = Vector((d.x * k, d.y * k, z)); pb.location = rest['pelvis'].inverted() @ off; pb.keyframe_insert('location', frame=i)
        if i in (0, N):
            for bn, q in (fingers or {}).items(): pb = arm.pose.bones[bn]; pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = q; pb.keyframe_insert('rotation_quaternion', frame=i)
    print(f'MO real {name} frames {a}-{b} of {len(t.rows)} len {N / fps:.2f}s speed {go.length * k / ((b - a) * t.dt):.2f} err {e:.2f} scale {k:.4f}'); return act
TAKES = {'real-man': ('137_29', 0), 'real-a': ('07_01', 0), 'real-b': ('08_01', 0), 'real-slow': ('16_47', 0), 'real-c': ('35_01', 0),
         'real-jog': ('16_45', 0), 'real-run': ('09_02', 0), 'real-run2': ('16_55', 0), 'real-run3': ('09_01', 0), 'real-still': ('77_02', 4), 'real-still2': ('111_28', 6), 'real-still3': ('113_21', 6), 'real-talk': ('18_08', 9), 'real-talk2': ('19_08', 9)}
def all_takes(bpy, arm, fps):
    H = os.path.dirname(os.path.abspath(__file__)); ref = bpy.data.actions.get('idle-subtle'); fingers = {}
    if ref:
        arm.animation_data_create(); arm.animation_data.action = ref; arm.animation_data.action_slot = ref.slots[0]; bpy.context.scene.frame_set(5); fingers = {p.name: p.matrix_basis.to_quaternion() for p in arm.pose.bones if any(x in p.name for x in ('index', 'middle', 'ring', 'pinky', 'thumb'))}; arm.animation_data.action = None
        for p in arm.pose.bones: p.matrix_basis.identity()
    out = []
    for n, (f, s) in TAKES.items():
        try: x = bake(bpy, arm, f'{H}/patch/cmu/{f}.bvh', n, fps, s, fingers); x.use_fake_user = True; out.append(x)
        except Exception as ex: print('MO FAIL', n, f, repr(ex))
    return out
