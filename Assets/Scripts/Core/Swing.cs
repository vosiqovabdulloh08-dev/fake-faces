using System.Collections.Generic; using System.Linq; using UnityEngine;

/// Physics of loose cloth and hair. Every sw_ bone is a pendulum: it lags behind the body, the air holds it back, legs and chest push it away.
[DefaultExecutionOrder(50)]
public class Swing : MonoBehaviour
{
    [System.Serializable] public class Link { public Transform bone; public Quaternion rest; public Vector3 tail; public float length, spring, air, limit; public float[] keep; public bool lifts; public Vector3 side; public Quaternion still; public float[] room; public int left = -1, right = -1; [System.NonSerialized] public Vector3 p, v, off; }
    [System.Serializable] public struct Capsule { public Transform a, b; }
    public List<Link> links = new(); public List<Capsule> solid = new(); public Transform pelvis; public Vector3 up; public Transform[] legs; readonly Vector3[] leg = new Vector3[16]; Vector3 last; bool live;

    /// Called once when the scene is built, while the body still stands in its rest pose.
    public void Bake(Animator an)
    {
        Transform B(HumanBodyBones b) => an.GetBoneTransform(b); var r = new List<float>(); void Add(HumanBodyBones a, HumanBodyBones b, float radius) { solid.Add(new Capsule { a = B(a), b = B(b) }); r.Add(radius); }
        Add(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, .15f); Add(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, .15f); Add(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, .17f); Add(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, .17f); Add(HumanBodyBones.Hips, HumanBodyBones.Neck, .22f); Add(HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, .15f); Add(HumanBodyBones.RightFoot, HumanBodyBones.RightToes, .15f);
        pelvis = B(HumanBodyBones.Hips); legs = new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes }.Select(B).ToArray(); up = pelvis.InverseTransformDirection(Vector3.up); Legs();
        foreach (var t in GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("sw_")))
        {
            var end = t.Cast<Transform>().FirstOrDefault(c => c.name.StartsWith("sw_")); if (!end) continue; var p = end.position; string n = t.name;
            var (spring, air, limit) = n.Contains("coat") ? (150f, .7f, 15f) : n.Contains("scarf") ? (130f, 1.2f, 45f) : n.Contains("skirt") ? (75f, .55f, 32f) : (75f, 1.1f, 50f);
            var down = (p - t.position).normalized; var wide = Vector3.Cross(down, Vector3.ProjectOnPlane(t.position - pelvis.position, Vector3.up)).normalized; var face = Vector3.Cross(wide, down);
            links.Add(new Link { still = Quaternion.Inverse(pelvis.rotation) * t.rotation, side = pelvis.InverseTransformDirection(wide), room = leg.Select((c, i) => Mathf.Clamp(-Vector3.Dot(c - t.position, face) - .005f, .05f, Thick[i % 8])).ToArray(), bone = t, rest = t.localRotation, tail = end.localPosition, length = Vector3.Distance(t.position, p), lifts = n.Contains("skirt"), spring = spring, air = air, limit = limit, keep = solid.Select((c, i) => Mathf.Min(r[i], Vector3.Distance(p, Near(c, p)) * .98f)).ToArray() });
        }
        for (int i = 0; i < links.Count; i++)
        {   // a skirt is one piece: every strip is sewn to the next one round the ring
            var part = links[i].bone.name.Split('_');
            if (part[1].StartsWith("coat"))
            {   // a jacket is open in front: its halves (0-3 and 4-7) are sewn only inside themselves
                int c = int.Parse(part[1].Substring(4)), low = c / 4 * 4; int At(int k) => links.FindIndex(l => l.bone.name == $"sw_coat{Mathf.Clamp(k, low, low + 3)}_{part[2]}"); links[i].left = At(c - 1); links[i].right = At(c + 1); continue;
            }
            if (!part[1].StartsWith("skirt")) continue; int n = int.Parse(part[1].Substring(5));
            links[i].left = links.FindIndex(l => l.bone.name == $"sw_skirt{(n + 11) % 12}_{part[2]}"); links[i].right = links.FindIndex(l => l.bone.name == $"sw_skirt{(n + 1) % 12}_{part[2]}");
        }
    }
    /// Points down each leg: thigh, knee, shin, ankle, heel, toes, tip of the boot, and how thick the leg is there.
    static readonly float[] Thick = { .11f, .11f, .12f, .11f, .10f, .09f, .08f, .07f };
    void Legs()
    {
        for (int s = 0; s < 2; s++) { Vector3 u = legs[s * 4].position, k = legs[s * 4 + 1].position, f = legs[s * 4 + 2].position, t = legs[s * 4 + 3].position; int i = s * 8; leg[i] = (u + k) / 2; leg[i + 1] = k; leg[i + 2] = Vector3.Lerp(k, f, .33f); leg[i + 3] = Vector3.Lerp(k, f, .67f); leg[i + 4] = f; leg[i + 5] = f + (f - t) * .4f; leg[i + 6] = t; leg[i + 7] = t + (t - f) * .6f; }
    }
    /// A leg is always inside the skirt: a strip that has a leg in front of it turns outwards until the leg is behind it.
    Vector3 Over(Link l, Vector3 root, Vector3 dir)
    {
        var wide = pelvis.TransformDirection(l.side); float turn = 0; var face = Vector3.Cross(wide, dir).normalized;
        for (int i = 0; i < leg.Length; i++)
        {
            var d = leg[i] - root; float r = l.room[i], along = Vector3.Dot(d, dir), near = 1 - Mathf.Clamp01((Mathf.Abs(Vector3.Dot(d, wide)) - .12f) / .26f), high = Vector3.Dot(d, face) + r;
            if (r > 0 && high > 0 && near > 0 && along > .04f && along < l.length + r) turn = Mathf.Max(turn, Mathf.Atan2(high, along) * Mathf.Rad2Deg * near);
        }
        // strips are about .2 m apart at the hem: the neighbours rise too, or the shin shows through a slit
        return turn > 0 ? Quaternion.AngleAxis(Mathf.Min(turn, 80), wide) * dir : dir;
    }
    /// Cloth that reaches the ground lies down on it, outwards.
    Vector3 Floor(Vector3 dir, Vector3 root, Link l)
    {
        float y = Mathf.Clamp((transform.position.y + .02f - root.y) / l.length, -1, 1); if (dir.y >= y) return dir;
        var flat = new Vector3(dir.x, 0, dir.z); if (flat.sqrMagnitude < .0001f) { flat = Vector3.Cross(pelvis.TransformDirection(l.side), Vector3.down); flat.y = 0; }
        return flat.normalized * Mathf.Sqrt(1 - y * y) + Vector3.up * y;
    }
    static Vector3 Near(Capsule c, Vector3 p) { Vector3 a = c.a.position, d = c.b.position - a; return a + d * Mathf.Clamp01(Vector3.Dot(p - a, d) / d.sqrMagnitude); }
    void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, .04f); if (dt <= 0) return; var at = transform.position; var go = (at - last) / Time.deltaTime; bool jump = !live || (at - last).sqrMagnitude > 1; last = at; live = true;
        float gust = Mathf.PerlinNoise(Time.time * .7f + at.x * .1f, at.z * .1f), flutter = Mathf.PerlinNoise(Time.time * 2.3f, at.x * .3f + 7) - .5f; var wind = new Vector3(1.6f * gust + flutter, 0, .9f * gust - flutter);
        if (legs.Length > 0) Legs();
        var hang = Quaternion.FromToRotation(pelvis.TransformDirection(up), Vector3.up) * pelvis.rotation;
        foreach (var l in links)
        {
            l.bone.localRotation = l.rest; var root = l.bone.position; var aim = l.bone.TransformPoint(l.tail); if (l.lifts) { l.bone.rotation = hang * l.still; aim = l.bone.TransformPoint(l.tail); }   // every piece of a skirt hangs down, however the pelvis leans and wherever the piece above it lies
            if (jump) { l.p = aim; l.v = go; continue; }
            var was = l.p; if (l.left >= 0 && l.right >= 0) l.v += ((links[l.left].off + links[l.right].off) * .5f - l.off) * (l.spring * 2 * dt); l.v += ((aim - l.p) * l.spring + (go - l.v) * 5 + (wind - l.v) * l.air) * dt; l.p += l.v * dt;
            l.p = root + Vector3.RotateTowards((aim - root).normalized, (l.p - root).normalized, l.limit * Mathf.Deg2Rad, 0) * l.length;   // the air moves cloth only so far, a leg may lift it higher
            if (!l.lifts) for (int i = 0; i < solid.Count; i++) { var q = Near(solid[i], l.p); var d = l.p - q; if (d.sqrMagnitude < l.keep[i] * l.keep[i]) l.p = q + d.normalized * l.keep[i]; }
            var dir = l.lifts ? Over(l, root, (l.p - root).normalized) : Vector3.RotateTowards((aim - root).normalized, (l.p - root).normalized, l.limit * Mathf.Deg2Rad, 0); if (l.lifts) dir = Floor(dir, root, l); l.p = root + dir * l.length; l.off = l.p - aim; l.v = Vector3.ClampMagnitude((l.p - was) / dt, 14);
            l.bone.rotation = Quaternion.FromToRotation(aim - root, dir) * l.bone.rotation;
        }
    }
}
