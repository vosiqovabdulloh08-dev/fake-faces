"""Horse gaits from measured numbers: footfall order, share of the stride on the ground, stride length (Vincelette 2021, Fossil Record 24; gallop checked on slow motion film).
Every clip is one stride in N frames, its first frame is the left hind landing. Forward is -Y. Hooves in stance move back at exactly the speed of the ground."""
import bpy, math
import numpy as np
from mathutils import Matrix, Vector
N = 48; TAU = 2 * math.pi; rad = math.radians
# on: landing of LH RH LF RF in parts of the stride; duty: part on the ground; lift of fore/hind hoof; fold: knee bend in the swing, degrees
G = {'Walk':   dict(S=1.80, on=(0, .50, .25, .75), duty=.62, lift=(.10, .07), fold=48, heel=48, track=.95, neck=0, tail=4),
     'Trot':   dict(S=2.50, on=(0, .50, .505, .005), duty=.42, lift=(.20, .15), fold=74, heel=62, track=.80, neck=-2, tail=14),
     'Canter': dict(S=3.10, on=(0, .25, .25, .48), duty=.36, lift=(.23, .18), fold=82, heel=66, track=.65, neck=-6, tail=28),
     'Gallop': dict(S=3.90, on=(0, .13, .41, .55), duty=.265, lift=(.29, .25), fold=98, heel=72, track=.55, neck=-17, tail=42)}
Rx = lambda a: Matrix.Rotation(-a, 4, 'X')      # + lifts the nose, + swings a hanging leg forward
Ry = lambda a: Matrix.Rotation(a, 4, 'Y'); Rz = lambda a: Matrix.Rotation(a, 4, 'Z')
c1 = lambda p, at: math.cos(TAU * (p - at)); c2 = lambda p, at: math.cos(2 * TAU * (p - at))
def smooth(t): t = max(0, min(1, t)); return t * t * (3 - 2 * t)

def trunk(g, p):
    """height of the croup and of the withers, sway, roll, yaw, tuck of the loins, neck, head"""
    if g == 'Walk': return .012 * c2(p, .31), .013 * c2(p, .06), .016 * c1(p, .31), rad(2.6) * c1(p, .31), rad(2.6) * c1(p, .0), 0, rad(4.6) * -c2(p, .14), rad(1.5) * c2(p, .14)
    if g == 'Trot': z = -.034 * c2(p, .21) - .015; return z, z * .95, .005 * c1(p, .21), rad(1.6) * c1(p, .21), rad(1.5) * c1(p, .0), 0, rad(1.4) * c2(p, .24), rad(-1) * c2(p, .24)
    if g == 'Canter': return -.035 * c1(p, .25) - .012, .062 * c1(p, .13) - .02, 0, rad(1.5) * c1(p, .1), rad(-2.5), rad(7) * c1(p, .97), rad(6.5) * c1(p, .18), rad(-2.5) * c1(p, .18)
    return -.030 * c1(p, .22) - .03, .050 * c1(p, .12) - .045, 0, rad(1.2) * c1(p, .05), rad(-2), rad(12) * c1(p, .94), rad(8) * c1(p, .16), rad(-3) * c1(p, .16) + rad(9)

def solve(links, goal, start, want):
    """Angles of a flat chain that bring its end to the goal and stay close to the wanted shape (least squares)."""
    a = np.array(start, float); L = [(math.hypot(*v), math.atan2(v[1], v[0])) for v in links]
    def res(a): x = sum(l * math.cos(t + d) for (l, t), d in zip(L, a)); z = sum(l * math.sin(t + d) for (l, t), d in zip(L, a)); return np.array([(x - goal[0]) * 60, (z - goal[1]) * 60] + want(a))
    for _ in range(40):
        r = res(a); J = np.array([(res(a + np.eye(len(a))[i] * 1e-4) - r) / 1e-4 for i in range(len(a))]).T; step = np.linalg.solve(J.T @ J + np.eye(len(a)) * .02, -J.T @ r); a += np.clip(step, -.3, .3)
        if np.abs(step).max() < 1e-5: break
    return a, math.hypot(*(res(a)[:2] / 60))

def hoof(g, p, on, fore):
    """Place of the toe (forward, up), pitch of the hoof, knee bend wanted; relative to the middle of the stance."""
    d, S, t = g['duty'], g['S'], (p - on) % 1; reach = S * d / 2; heel = rad(g['heel'])
    if t < d: s = t / d; return reach * (1 - 2 * s), 0, -heel * .72 * smooth((s - .74) / .26) ** 1.5, 0, True
    q = (t - d) / (1 - d); m = -S * (1 - d) * .42; h = (2 * q ** 3 - 3 * q ** 2 + 1) * -reach + (q ** 3 - 2 * q ** 2 + q) * m + (-2 * q ** 3 + 3 * q ** 2) * reach + (q ** 3 - q ** 2) * m
    up = g['lift'][0 if fore else 1] * math.sin(math.pi * q ** .82) ** 1.25; turn = -heel * (.72 + .55 * math.sin(math.pi * min(1, q * 1.5)) if q < .67 else .72) if False else None
    k = smooth(q / .25); pitch = -heel * ((.72 + .5 * math.sin(math.pi * min(q / .55, 1))) * (1 - smooth((q - .30) / .55))) + rad(7) * math.sin(math.pi * max(0, (q - .72) / .28)); return h, up, pitch, rad(g['fold']) * math.sin(math.pi * q ** .85) ** 1.2, False

def make(arm):
    pb, B, W = arm.pose.bones, arm.data.bones, arm.matrix_world; rest = {b.name: W @ b.matrix_local for b in B}; head = {b.name: W @ b.head_local for b in B}; tail = {b.name: W @ b.tail_local for b in B}; order = [b.name for b in B]; order.sort(key=lambda n: len(B[n].parent_recursive)); Wi = W.inverted(); worst = {}
    for p in pb: p.rotation_mode = 'QUATERNION'
    uz = lambda v: (-v.y, v.z)
    for gait, g in G.items():
        act = bpy.data.actions.new(gait); act.use_fake_user = True; arm.animation_data.action = act; err = 0; slip = 0; prev = {}
        for f in range(N + 1):
            ph = f / N % 1; zc, zw, sway, roll, yaw, tuck, neck, nod = trunk(gait, ph); pitch = (zw - zc) / 1.05; M = {}
            def put(n, Q=None, move=None):
                b = B[n].parent; base = M[b.name] @ rest[b.name].inverted() @ rest[n] if b else rest[n].copy(); h = base.translation.copy(); m = (Matrix.Translation(h + (move or Vector()))) @ (Q or Matrix()) @ Matrix.Translation(-h) @ base; M[n] = m
            put('pelvis', Rz(yaw) @ Ry(roll) @ Rx(pitch + tuck), Vector((sway, -math.sin(tuck) * .05, zc))); put('spine1', Rz(-yaw * .9) @ Ry(-roll * .5) @ Rx(-tuck * .75)); put('spine2', Rz(-yaw * .6) @ Ry(-roll * .7) @ Rx(-tuck * .25)); put('chest', Ry(-roll * .2))
            base = rad(g['neck']); put('neck1', Rx(base * .6 + neck * .6 - pitch * .6)); put('neck2', Rx(base * .4 + neck * .4)); put('head', Rx(nod - base * .35 - pitch * .3))
            put('tail1', Rz(rad(5) * c1(ph, .35)) @ Rx(-rad(g['tail']) - rad(3 + g['tail'] * .12) * (c2(ph, .3) if gait in ('Walk', 'Trot') else c1(ph, .3)))); put('tail2', Rz(rad(6) * c1(ph, .5)) @ Rx(-rad(g['tail'] * .35) - rad(4) * (c2(ph, .42) if gait in ('Walk', 'Trot') else c1(ph, .42))))
            for k, (side, fore) in enumerate((('L', 0), ('R', 0), ('L', 1), ('R', 1))):
                names = [f'{n}_{side}' for n in (('scapula', 'upperarm', 'forearm', 'metacarpus', 'fpaw') if fore else ('thigh', 'shin', 'metatarsus', 'hpaw'))]; paw = names[-1]; chain = names[:-1]; toe = Vector((0, -.53 if fore else .76, 0)); ah, up, pit, fold, down = hoof(g, ph, g['on'][k], fore)
                mid = -.11 if fore else .07; place = (-toe.y + ah + mid, up); fl = uz(head[paw]); rel = (fl[0] + toe.y, fl[1]); c, s = math.cos(pit), math.sin(pit); goal3 = (place[0] + rel[0] * c - rel[1] * s, place[1] + rel[0] * s + rel[1] * c)
                b = B[names[0]].parent.name; piv = (M[b] @ rest[b].inverted() @ rest[names[0]]).translation; pts = [uz(head[n]) for n in names]; links = [(pts[i + 1][0] - pts[i][0], pts[i + 1][1] - pts[i][1]) for i in range(len(chain))]; goal = (goal3[0] + piv.y, goal3[1] - piv.z); th = math.atan2(goal[0], -goal[1]) - math.atan2(pts[-1][0] - pts[0][0], pts[0][1] - pts[-1][1])
                if fore: want = lambda a: [(a[0] - th * .34 - fold * .10) * 2.2, (a[1] - th * .9 - fold * .25) * .5, (a[2] - a[3] - fold) * 1.6, min(0, a[2] - a[3] + .02) * 30]; st = (th * .34, th, th + fold * .5, th - fold * .5)
                else: want = lambda a: [(a[0] - a[2]) * 1.3, (a[0] - th - fold * .28) * .5, max(0, a[1] - a[0] - .28) * 20]; st = (th, th, th)
                a, e = solve(links, goal, st, want); worst[gait, names[0]] = max(worst.get((gait, names[0]), (0, 0)), (round(e * 1000, 1), f)); err = max(err, e); wide = head[paw].x * g['track'] - (piv.x + head[paw].x - head[names[0]].x); lean = math.asin(max(-.3, min(.3, -wide / max(.5, piv.z - goal3[1])))); at = piv
                for n, v, ang in zip(chain, range(len(chain)), a): Q = Ry(lean) @ Rx(ang); M[n] = Matrix.Translation(at) @ Q @ Matrix.Translation(-head[n]) @ rest[n]; at = at + Q.to_3x3() @ (head[names[v + 1]] - head[n])
                M[paw] = Matrix.Translation(at) @ Rx(pit) @ Matrix.Translation(-head[paw]) @ rest[paw]; tip = M[paw] @ rest[paw].inverted() @ Vector((head[paw].x, toe.y, 0))
                if down and prev.get(k) is not None: slip = max(slip, abs((tip.y - prev[k].y) - g['S'] / N), abs(tip.z) * .5)
                prev[k] = tip if down else None
            for n in order:
                if n not in M: put(n)
                b = B[n].parent; base = M[b.name] @ rest[b.name].inverted() @ rest[n] if b else rest[n]; pb[n].matrix_basis = base.inverted() @ M[n]
                for ch in ('location', 'rotation_quaternion'): pb[n].keyframe_insert(ch, frame=f)
        print(f'HG {gait} reach error {err * 1000:.1f} mm, hoof slip {slip * 1000:.1f} mm a frame', {k[1]: v for k, v in worst.items() if k[0] == gait})
