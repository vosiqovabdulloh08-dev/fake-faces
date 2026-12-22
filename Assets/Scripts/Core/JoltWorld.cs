using System.Collections.Generic; using Jolt; using Unity.Mathematics; using UnityEngine;

/// Jolt Physics for everything that rolls, falls and breaks: level colliders are static, characters push, JoltProps move.
[DefaultExecutionOrder(-50)]
public class JoltWorld : MonoBehaviour
{
    public static JoltWorld I; public MeshFilter[] solids; PhysicsSystem sys; JobSystem jobs; BodyInterface bodies; readonly List<JoltProp> props = new(); readonly List<(Transform t, BodyID id)> movers = new(); float bank; const float Dt = 1 / 60f;

    void Awake()
    {
        I = this; var pair = ObjectLayerPairFilterTable.Create(2); pair.EnableCollision(0, 1); pair.EnableCollision(1, 1); var broad = BroadPhaseLayerInterfaceTable.Create(2, 2); broad.MapObjectToBroadPhaseLayer(0, 0); broad.MapObjectToBroadPhaseLayer(1, 1);
        sys = new PhysicsSystem(new PhysicsSystemSettings { MaxBodies = 4096, MaxBodyPairs = 4096, MaxContactConstraints = 4096, ObjectLayerPairFilter = pair, BroadPhaseLayerInterface = broad, ObjectVsBroadPhaseLayerFilter = ObjectVsBroadPhaseLayerFilterTable.Create(broad, 2, pair, 2) });
        jobs = JobSystem.Create(new JobSystemThreadPoolConfig()); bodies = sys.GetBodyInterface(); sys.SetGravity(new float3(0, -13, 0));
        Add(BoxShapeSettings.Create(new float3(400, 1, 400)), new float3(0, -1, 0), quaternion.identity, MotionType.Static);
        foreach (var c in FindObjectsByType<BoxCollider>(FindObjectsSortMode.None)) if (!c.isTrigger && !c.GetComponentInParent<JoltProp>()) { var s = math.abs((float3)Vector3.Scale(c.size, c.transform.lossyScale)) / 2; s = math.max(s, .06f); Add(BoxShapeSettings.Create(s), (float3)c.transform.TransformPoint(c.center), c.transform.rotation, MotionType.Static); }
        foreach (var m in solids)
        {
            var mesh = m.sharedMesh; var v = mesh.vertices; var p = new float3[v.Length]; for (int i = 0; i < v.Length; i++) p[i] = m.transform.TransformPoint(v[i]); var t = mesh.triangles; var q = new IndexedTriangle[t.Length / 3]; for (int i = 0; i < q.Length; i++) q[i] = new IndexedTriangle((uint)t[i * 3], (uint)t[i * 3 + 1], (uint)t[i * 3 + 2], 0);
            Add(MeshShapeSettings.Create(p, q), float3.zero, quaternion.identity, MotionType.Static);
        }
    }
    void Start() { foreach (var f in Game.I.folk) Mover(f.transform, .34f); foreach (var h in Horse.All) if (h.agent) Mover(h.transform, .5f); /* wider than the hero's own capsule, so touching means pushing */ Mover(Game.I.hero.transform, .42f); sys.OptimizeBroadPhase(); Debug.Log($"JOLT bodies {sys.GetNumBodies()}"); }
    void Mover(Transform t, float r) => movers.Add((t, Add(CapsuleShapeSettings.Create(.88f - r, r), (float3)t.position + new float3(0, .9f, 0), quaternion.identity, MotionType.Kinematic)));
    BodyID Add(ShapeSettings s, float3 p, quaternion r, MotionType m) => bodies.CreateAndAddBody(BodyCreationSettings.Create(s, p, r, m, (ObjectLayer)(m == MotionType.Static ? 0 : 1)), m == MotionType.Static ? Activation.DontActivate : Activation.Activate);
    public void Add(JoltProp p, Vector3 v, Vector3 spin, bool awake)
    {
        var twigs = SphereShapeSettings.Create(p.half.x); twigs.SetDensity(12);   // a ball of twigs must not weigh like a barrel
        ShapeSettings s = p.weed ? twigs : p.round ? CylinderShapeSettings.Create(p.half.y, p.half.x, .03f) : BoxShapeSettings.Create(p.half, Mathf.Min(.02f, Mathf.Min(p.half.x, Mathf.Min(p.half.y, p.half.z)) * .5f));
        p.id = bodies.CreateAndAddBody(BodyCreationSettings.Create(s, (float3)p.transform.TransformPoint(p.centre), p.transform.rotation, MotionType.Dynamic, (ObjectLayer)1), awake ? Activation.Activate : Activation.DontActivate);
        bodies.SetFriction(p.id, .6f); bodies.SetRestitution(p.id, p.weed ? .55f : .22f); if (p.weed) bodies.SetGravityFactor(p.id, .45f); bodies.SetMotionQuality(p.id, MotionQuality.LinearCast); if (awake) bodies.SetLinearAndAngularVelocity(p.id, v, spin); p.from = p.to = p.transform.TransformPoint(p.centre); p.a = p.b = p.transform.rotation; props.Add(p);
    }
    public void Remove(JoltProp p) { if (!props.Remove(p)) return; bodies.RemoveAndDestroyBody(p.id); }
    public Vector3 Velocity(JoltProp p) => bodies.GetLinearVelocity(p.id);
    /// Pushes everything around a point, for crashes and stun shots.
    public void Blast(Vector3 at, float radius, float speed) { foreach (var p in props) { var d = p.to - at; if (d.magnitude < radius) { bodies.ActivateBody(p.id); bodies.AddLinearVelocity(p.id, (d.normalized + Vector3.up * .6f) * (speed * (1 - d.magnitude / radius))); } } }
    /// The first loose thing on the way of a bullet (its box is tested in its own axes).
    public JoltProp Ray(Vector3 from, Vector3 dir, float range, out Vector3 at)
    {
        JoltProp best = null; at = from + dir * range; foreach (var p in props)
        {
            if ((p.to - from).sqrMagnitude > (range + 2) * (range + 2)) continue; var q = Quaternion.Inverse(p.b); Vector3 o = q * (from - p.to), d = q * dir; float near = 0, far = range;
            for (int i = 0; i < 3 && near <= far; i++) { float h = p.half[i] + .04f; if (Mathf.Abs(d[i]) < 1e-5f) { if (Mathf.Abs(o[i]) > h) near = far + 1; continue; } float a = (-h - o[i]) / d[i], b = (h - o[i]) / d[i]; near = Mathf.Max(near, Mathf.Min(a, b)); far = Mathf.Min(far, Mathf.Max(a, b)); }
            if (near <= far && near < range) { range = near; best = p; at = from + dir * near; }
        }
        return best;
    }
    /// A bullet: the thing jumps away and spins.
    public void Knock(JoltProp p, Vector3 dir) { bodies.ActivateBody(p.id); bodies.AddLinearAndAngularVelocity(p.id, dir * 5.5f + Vector3.up * 3.2f, Vector3.Cross(Vector3.up, dir) * 7 + UnityEngine.Random.insideUnitSphere * 4); }
    /// The running robot throws everything in its way aside.
    public void Plough(Vector3 at, Vector3 go, float radius)
    {
        foreach (var p in props) { var d = p.to - at; d.y = 0; if (d.magnitude > radius || Mathf.Abs(p.to.y - at.y) > 1.4f || ((Vector3)bodies.GetLinearVelocity(p.id)).sqrMagnitude > 4) continue; var side = (d.normalized + go.normalized * .6f).normalized; bodies.ActivateBody(p.id); bodies.AddLinearAndAngularVelocity(p.id, side * 4.2f + Vector3.up * 3.4f, Vector3.Cross(Vector3.up, side) * 6); }
    }
    void Wind(JoltProp p)
    {
        var v = (Vector3)bodies.GetLinearVelocity(p.id); float gust = 1.4f + 2.2f * Mathf.PerlinNoise(Time.time * .13f, p.half.x * 40); bodies.ActivateBody(p.id); bodies.AddLinearVelocity(p.id, new Vector3((Mathf.PerlinNoise(Time.time * .2f, 7 + p.half.x * 90) - .5f) * 2.4f - v.x * .5f, 0, gust - v.z) * (Dt * 1.6f));
        if (p.to.y < .6f && v.z < gust * .5f && UnityEngine.Random.value < .012f) bodies.AddLinearVelocity(p.id, new float3(UnityEngine.Random.Range(-1.2f, 1.2f), 2.2f, .8f));   // hops over what stopped it
        if (p.to.z > 47 || Mathf.Abs(p.to.x) > 12) { var at = new Vector3(UnityEngine.Random.Range(-3.5f, 3.5f), 1.2f, -46); bodies.SetPosition(p.id, (float3)at, Activation.Activate); p.to = at; }   // out of town: the next one comes from the south
    }
    void Update()
    {
        bank = Mathf.Min(bank + Time.deltaTime, Dt * 4);
        while (bank >= Dt)
        {
            int left = Mathf.FloorToInt(bank / Dt); bank -= Dt; foreach (var (t, id) in movers) { var here = (float3)bodies.GetPosition(id); var to = (float3)t.position + new float3(0, .9f, 0); if (math.distance(here, to) < 2) to = here + (to - here) / Mathf.Max(1, left); if (math.distance(here, to) > 2) bodies.SetPosition(id, to, Activation.Activate); else bodies.MoveKinematic(id, to, quaternion.identity, Dt); }
            foreach (var p in props) if (p.weed) Wind(p); if (!sys.Update(Dt, 1, jobs, out var e)) Debug.LogError("Jolt " + e);
            foreach (var p in props) { var was = p.to; p.from = p.to; p.a = p.b; p.to = (float3)bodies.GetPosition(p.id); p.b = bodies.GetRotation(p.id); if ((p.to - was).sqrMagnitude > 4) { p.from = p.to; p.a = p.b; } }
        }
        float k = bank / Dt; foreach (var p in props) { var r = Quaternion.Slerp(p.a, p.b, k); p.transform.SetPositionAndRotation(Vector3.Lerp(p.from, p.to, k) - r * Vector3.Scale(p.centre, p.transform.lossyScale), r); }
    }
    void OnDestroy() { sys.Destroy(); jobs.Destroy(); I = null; }
}
