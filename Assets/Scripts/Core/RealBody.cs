using System.Collections.Generic; using System.Linq; using UnityEngine;

/// A skinned person. Clip speed follows real speed, the body leans into turns, the head looks at whoever is near.
public class RealBody : Body
{
    public Animator anim; public Material robot, robotEye; public float walk = .9f, jog = 4.72f, toes, posture, stance; public bool hero; public Transform palm; [System.NonSerialized] public Horse horse; [System.NonSerialized] public float sit; [System.NonSerialized] public Vector3 ground;   // toes, posture: degrees that correct how this model was built
    Transform shinL, shinR, toeL, toeR, foreL, knuckleL, knuckleR, head, hand, armL, armR, foreR, handR, hips, chest, footL, footR, legL, legR; readonly Dictionary<Renderer, Material[]> was = new(); float v, hold, upper, phase, lean, yaw, look, gait, fist, aim; [System.NonSerialized] public string now = ""; bool frozen, shown; Vector3 lookAt;
    static readonly int Speed = Animator.StringToHash("Speed"), Rate = Animator.StringToHash("Rate"), Gait = Animator.StringToHash("Gait");
    /// state, seconds, whole body (otherwise only the upper half, over walking)
    public static readonly Dictionary<string, (string state, float time, bool full)> Acts = new() {
        ["Drink"] = ("consume", 99, true), ["Hammer"] = ("hammering", 99, true), ["Fix"] = ("fixing-kneeling", 99, true), ["Talk"] = ("real-talk", 99, true), ["Listen"] = ("real-still2", 99, true), ["Arms"] = ("idle-foldarms", 99, true), ["Knock"] = ("knock", 99, true), ["Sit"] = ("sitting-idle", 99, true), ["SitTalk"] = ("sitting-talking", 99, true), ["Wait"] = ("idle-shakeoff", 99, true), ["Wave"] = ("greeting", 99, true),
        ["Angry"] = ("insult", 2.7f, true), ["Recoil"] = ("reject", 2.4f, false), ["Roll"] = ("roll", .72f, true), ["Hit"] = ("hit-knockback", .85f, true), ["Stun"] = ("dizzy", 99, false), ["Down"] = ("tired-kneeling", 9999, true), ["Break"] = ("power-burst", .9f, true),
        ["Scan"] = ("interact", 1, false), ["Shoot"] = ("pistol-shoot", .6f, false), ["Throw"] = ("overhandthrow", .9f, false), ["Point"] = ("interact", 1.2f, false) };

    public override Transform Head => head; public override Transform Hand => hand;
    void Awake()
    {
        head = anim.GetBoneTransform(HumanBodyBones.Head); hand = anim.GetBoneTransform(HumanBodyBones.LeftHand); armL = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm); armR = anim.GetBoneTransform(HumanBodyBones.RightUpperArm); foreR = anim.GetBoneTransform(HumanBodyBones.RightLowerArm); handR = anim.GetBoneTransform(HumanBodyBones.RightHand); hips = anim.GetBoneTransform(HumanBodyBones.Hips); chest = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest); legL = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg); legR = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg); footL = anim.GetBoneTransform(HumanBodyBones.LeftFoot); footR = anim.GetBoneTransform(HumanBodyBones.RightFoot); yaw = transform.eulerAngles.y;
        shinL = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg); shinR = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg); toeL = anim.GetBoneTransform(HumanBodyBones.LeftToes); toeR = anim.GetBoneTransform(HumanBodyBones.RightToes); foreL = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm); knuckleL = anim.GetBoneTransform(HumanBodyBones.LeftMiddleProximal); knuckleR = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        foreach (var r in GetComponentsInChildren<Renderer>()) was[r] = r.sharedMaterials; anim.SetFloat("Offset", Random.value);
    }
    public override void Move(float speed)
    {
        v = Mathf.Lerp(v, speed, 1 - Mathf.Exp(-9 * Time.deltaTime)); float a = Mathf.Abs(v); if (a < .03f) a = v = 0;
        float walk = Mathf.Lerp(this.walk, .59f, gait);
        // Blend position: 0 stand, 1 walk, 2 run; the clip plays as fast as the feet really travel.
        float brisk = walk * 1.5f;   // up to here it stays a pure walk, only faster
        float slow = walk * .75f;   // from here it is a pure step: even a trace of the standing clip slows the feet and they slide
        float b = a < slow ? a / slow : a < brisk ? 1 : 1 + Mathf.Clamp01((a - brisk) / (jog * .85f - brisk)), clip = b < 1 ? walk : Mathf.Lerp(walk, jog, b - 1);
        gait = Mathf.MoveTowards(gait, limp ? 1 : 0, Time.deltaTime * 3); anim.SetFloat(Gait, gait); anim.SetFloat(Speed, b); anim.SetFloat(Rate, a == 0 ? 1 : Mathf.Sign(v) * Mathf.Clamp(a / clip, b < 1 ? .75f : .6f, 1.6f));
    }
    public override void Act(string what)
    {
        if (what == "") { if (now != "" && Acts[now].full) anim.CrossFadeInFixedTime("Move", .25f, 0); hold = 0; now = ""; return; }
        var a = Acts[what]; if (now != "" && Acts[now].full && !a.full) Act(""); now = what; hold = a.time; anim.CrossFadeInFixedTime(a.state, a.full && a.time > 90 ? .35f : .09f, a.full ? 0 : what == "Shoot" ? 3 : 1, 0);
    }
    public override void Freeze(bool on) { frozen = on; anim.speed = on ? 0 : 1; }
    public override bool Step()
    {
        if (Mathf.Abs(v) < .3f || frozen) return false; float p = Mathf.Repeat(anim.GetCurrentAnimatorStateInfo(0).normalizedTime * 2, 1); bool s = p < phase - .5f; phase = p; return s;
    }
    public override void Reveal(bool on)
    {
        shown = on; foreach (var (r, m) in was)
        {
            if (!r) continue; r.enabled = !on || !(m[0].name.Contains("eyebrow") || m[0].name.Contains("eyelash"));
            r.sharedMaterials = !on ? m : m.Select(x => { var p = x.name.Split('_'); return p.Length == 2 && p[0] == p[1] ? robot : x.name.Contains("high-poly") ? robotEye : x; }).ToArray();
        }
    }
    public override void Glow(bool on) { if (shown) return; foreach (var (r, m) in was) if (r && m[0].name.Contains("high-poly")) r.sharedMaterials = on ? new[] { robotEye } : m; }
    void Update()
    {
        if (now != "" && (hold -= Time.deltaTime) <= 0) Act(""); bool shoots = now == "Shoot"; upper = Mathf.MoveTowards(upper, now != "" && !Acts[now].full && !shoots ? 1 : 0, Time.deltaTime * 7); aim = Mathf.MoveTowards(aim, shoots ? 1 : 0, Time.deltaTime * 10); anim.SetLayerWeight(1, upper); anim.SetLayerWeight(3, aim); if (hero) anim.SetLayerWeight(2, fist = Mathf.MoveTowards(fist, grip || sit > .5f ? 1 : 0, Time.deltaTime * 6));
        float turn = Mathf.DeltaAngle(yaw, transform.eulerAngles.y) / Mathf.Max(.001f, Time.deltaTime); yaw = transform.eulerAngles.y; lean = Mathf.Lerp(lean, Mathf.Clamp(turn * Mathf.Abs(v) * .012f, -14, 14), 1 - Mathf.Exp(-7 * Time.deltaTime));
        if (!head || !Game.I) return; var h = Game.I.hero; bool want = false; Vector3 to = lookAt;
        if (hero && Game.I.phase == Phase.Title) { to = h.cam.transform.position; want = true; } else if (hero) { if (h.target) { to = h.target.body.Head.position; want = true; } } else if (!shown) { to = h.body.Head ? h.body.Head.position : h.transform.position; want = (to - head.position).sqrMagnitude < 12; }
        want &= Vector3.Dot((to - head.position).normalized, transform.forward) > .15f && twitch == 0; lookAt = Vector3.Lerp(lookAt, to, 1 - Mathf.Exp(-8 * Time.deltaTime)); look = Mathf.MoveTowards(look, want && !frozen ? 1 : 0, Time.deltaTime * 1.8f);
    }
    void OnAnimatorIK(int layer) { if (layer != 0) return; anim.SetLookAtWeight(look * .85f, .12f, .75f, 1, .6f); anim.SetLookAtPosition(lookAt); }
    /// Bends two bones so that the third one reaches a point; the joint turns towards the pole.
    static void Reach(Transform a, Transform b, Transform c, Vector3 to, Vector3 pole, float w)
    {
        Vector3 p = a.position, d = to - p; float l1 = Vector3.Distance(p, b.position), l2 = Vector3.Distance(b.position, c.position), L = Mathf.Clamp(d.magnitude, .05f, l1 + l2 - .004f); d.Normalize(); pole = Vector3.ProjectOnPlane(pole, d).normalized; float cos = Mathf.Clamp((l1 * l1 + L * L - l2 * l2) / (2 * l1 * L), -1, 1); var knee = p + d * (l1 * cos) + pole * (l1 * Mathf.Sqrt(1 - cos * cos));
        a.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(b.position - p, knee - p), w) * a.rotation; b.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(c.position - b.position, p + d * L - b.position), w) * b.rotation;
    }
    static void Aim(Transform bone, Transform tip, Vector3 dir, float w) => bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(tip.position - bone.position, dir), w) * bone.rotation;
    [System.NonSerialized] public int near = -1;
    /// On the horse. Getting on: a step to it, a boot in the near stirrup, a hand on the saddle, up on that leg, the other leg over the croup, down into the seat. Getting off is the same film backwards.
    void Saddle()
    {
        float T(float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, sit)); float step = T(0, .2f), boot = T(.12f, .34f), rise = T(.32f, .62f), over = T(.50f, .86f), down = T(.62f, 1), go = horse.rider ? horse.rider.go : 0, fast = Mathf.Clamp01((Mathf.Abs(go) - 4.5f) / 2.5f), trot = Mathf.Clamp01(1 - Mathf.Abs(horse.mix - 2) * 1.6f);
        Vector3 f = horse.transform.forward, r = horse.transform.right, u = Vector3.up, side = r * near; transform.localPosition = Vector3.zero; transform.localRotation = Quaternion.AngleAxis(-near * 62 * step * (1 - over), u); var bow = transform.right;   // facing the horse until the leg is over
        chest.rotation = Quaternion.AngleAxis((4 + 20 * fast) * down + 22 * rise * (1 - down), bow) * chest.rotation; head.rotation = Quaternion.AngleAxis(-15 * fast * down - 12 * rise * (1 - down), bow) * head.rotation;
        // the rider rises with one step of the trot and stands in the stirrups at the gallop
        float post = trot * (.5f - .5f * Mathf.Cos((horse.Phase - .05f) * 2 * Mathf.PI)) * .10f; var foot = horse.transform.position + side * .62f; foot.y = Mathf.Lerp(ground.y, horse.transform.position.y, .5f);
        var up = horse.transform.position + side * .40f + u * (.92f - .08f) - f * .05f; var seat = transform.position + horse.seat.position + (u + f * .35f) * (.09f * fast + post) - hips.position; transform.position = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(ground, foot, step), up, rise), seat, down) + u * (Mathf.Sin(down * Mathf.PI) * .10f);
        bool left = near < 0; Transform s1 = left ? horse.stirL : horse.stirR, s2 = left ? horse.stirR : horse.stirL; var far = left ? footR : footL; Vector3 from = far.position, top = horse.transform.position - f * .62f + u * 2.12f - side * .02f, to = s2.position, way = Vector3.Lerp(Vector3.Lerp(from, top, over), Vector3.Lerp(top, to, over), over); float two = Mathf.Max(over, T(.46f, .56f));
        void Leg(bool l, Vector3 at, float w, float foot_) { var o = l ? -r : r; Reach(l ? legL : legR, l ? shinL : shinR, l ? footL : footR, at, f + o * .45f, w); Aim(l ? footL : footR, l ? toeL : toeR, f + o * .25f - u * .12f, foot_); }
        Leg(left, s1.position, boot, boot); Leg(!left, way, two, down);
        var horn = horse.seat.position + f * .24f + u * .14f; Vector3 Hold(Vector3 rein, float o) => Vector3.Lerp(horn + r * o, rein, down);   // on the way up the hands hold the saddle
        Reach(armL, foreL, hand, Hold(horse.reinL.position, -.06f) - f * .07f + u * post * .3f, -u - f * .4f - r * .35f, boot); Reach(armR, foreR, handR, Hold(horse.reinR.position, .06f) - f * .07f + u * post * .3f, -u - f * .4f + r * .35f, boot); Aim(hand, knuckleL, f + r * .25f, boot); Aim(handR, knuckleR, f - r * .25f, boot);
    }
    void LateUpdate()
    {
        if (horse) { Saddle(); return; }
        if (Mathf.Abs(v) > 3 && Mathf.Abs(lean) > .1f && !frozen) hips.rotation = Quaternion.AngleAxis(-lean, transform.forward) * hips.rotation;
        bool upright = now == "" || !Acts[now].full; if (posture != 0 && upright && !frozen) { Quaternion keep = head.rotation, l = armL.rotation, r = armR.rotation; chest.rotation = Quaternion.AngleAxis(posture, transform.right) * chest.rotation; head.rotation = keep; armL.rotation = l; armR.rotation = r; }   // the recorded actor stoops: the chest opens, the eyes stay level and the arms keep hanging straight
        if (upright && !frozen)
        {   // the recorded actor was leaner than our people: their arms need room beside the body, and the chin goes down a little on the move
            float room = (1 - upper) * (hero ? 3 : 8); armL.rotation = Quaternion.AngleAxis(-room, transform.forward) * armL.rotation; armR.rotation = Quaternion.AngleAxis((hero ? room * 2 : room) * (1 - aim), transform.forward) * armR.rotation; head.rotation = Quaternion.AngleAxis(Mathf.Lerp(hero ? -19 : -6, hero ? 11 : 2, Mathf.Abs(v)) * (1 - look), transform.right) * head.rotation;
        }
        if (aim > 0 && palm)
        {   // one straight arm at shoulder height, whatever the legs do; the barrel jumps after the shot
            float since = Acts["Shoot"].time - hold - .12f, jump = since > 0 ? 17 * Mathf.Exp(-since * 11) : 0; var to = Quaternion.AngleAxis(-jump, transform.right) * transform.forward; void Turn(Transform b, Vector3 from, Vector3 dir) => b.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(from, dir), aim) * b.rotation;
            Turn(armR, foreR.position - armR.position, to * 1 - transform.up * .20f); Turn(foreR, handR.position - foreR.position, to - transform.right * .12f + transform.up * .05f); handR.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.LookRotation(to, transform.up) * Quaternion.Inverse(palm.rotation), aim) * handR.rotation;
        }
        if (stance != 0 && upright && !frozen) { float wide = stance * Mathf.Clamp01(Mathf.Abs(v)); Quaternion l = footL.rotation, r = footR.rotation; legL.rotation = Quaternion.AngleAxis(-wide, transform.forward) * legL.rotation; legR.rotation = Quaternion.AngleAxis(wide, transform.forward) * legR.rotation; footL.rotation = l; footR.rotation = r; }   // feet under the hips, not on one line
        if (toes != 0 && upright && !frozen) { footL.rotation = Quaternion.AngleAxis(toes, transform.up) * footL.rotation; footR.rotation = Quaternion.AngleAxis(-toes, transform.up) * footR.rotation; }
        if (twitch != 0) head.rotation = Quaternion.AngleAxis(twitch * 30, transform.up) * Quaternion.AngleAxis(twitch * 20, transform.forward) * head.rotation;
    }
}
