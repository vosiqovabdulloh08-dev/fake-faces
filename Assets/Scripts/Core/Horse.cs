using System.Collections; using System.Collections.Generic; using UnityEngine; using UnityEngine.AI;

/// A horse: tied to a rail, walking by itself, or under the hero. Legs follow the real speed; a shot scares it.
[DefaultExecutionOrder(60)]   // the reins are drawn after the hands of the rider have moved
public class Horse : MonoBehaviour
{
    public static readonly List<Horse> All = new(); public Animator anim; public NavMeshAgent agent; public Transform mouth, rail; public Transform[] hooves; public LineRenderer rope, reins; public NavMeshObstacle hole; public Transform seat, stirL, stirR, reinL, reinR; [System.NonSerialized] public Hero rider; public Vector3[] route; [System.NonSerialized] public float turn, mix; int gait; public Transform[] neck; static readonly float[] Up = { .12f, 2.4f, 4.4f, 6.5f }, Stride = { 1.8f, 1.8f, 2.5f, 3.1f, 3.9f };
    /// Where in the stride the horse is, 0 to 1: zero is the landing of the left hind hoof.
    public float Phase => Mathf.Repeat(anim.GetCurrentAnimatorStateInfo(0).normalizedTime, 1);
    static readonly int Speed = Animator.StringToHash("Speed"), Rate = Animator.StringToHash("Rate"), Offset = Animator.StringToHash("Offset"); float v, neigh, scared, bend; readonly bool[] down = new bool[4];
    void OnEnable() => All.Add(this); void OnDisable() => All.Remove(this);
    IEnumerator Start()
    {
        anim.SetFloat(Offset, Random.value); neigh = Random.Range(6f, 30); if (!agent) { hole.enabled = !rider; yield break; } agent.enabled = true;   // a standing horse is an obstacle on the walking map
        while (true)
        {
            agent.SetDestination(route[Random.Range(0, route.Length)]); float until = Time.time + 90; yield return null; while (Time.time < until && (agent.pathPending || agent.remainingDistance > .8f)) yield return null;
            float rest = Random.Range(4f, 12); while ((rest -= Time.deltaTime) > 0 && scared <= 0) yield return null;
        }
    }
    public void Carry(Hero h)
    {
        rider = h; anim.SetFloat(Offset, 0); StopAllCoroutines(); if (agent) { agent.enabled = false; Destroy(agent); agent = null; } if (rope) rope.enabled = false; rope = null; foreach (var c in GetComponents<Collider>()) c.enabled = false; hole.enabled = false;
    }
    /// The horse waits where the rider left it.
    public void Leave() { rider = null; turn = 0; foreach (var c in GetComponents<Collider>()) c.enabled = true; hole.enabled = true; }
    public void Fear(Vector3 from) { if (Vector3.Distance(from, transform.position) > 22 || scared > 0) return; scared = 7; Show.I.Neigh(mouth.position); neigh = Random.Range(15f, 40); if (!agent) return; var best = route[0]; foreach (var p in route) if (Vector3.Distance(p, from) > Vector3.Distance(best, from)) best = p; agent.SetDestination(best); }
    void Update()
    {
        float dt = Time.deltaTime; scared -= dt; if ((neigh -= dt) < 0) { neigh = Random.Range(22f, 55); Show.I.Neigh(mouth.position); }
        if (agent) { agent.speed = scared > 0 ? 5.2f : 1.55f; agent.acceleration = scared > 0 ? 5 : 1.5f; agent.angularSpeed = scared > 0 ? 150 : 70; v = Mathf.Lerp(v, agent.velocity.magnitude, 1 - Mathf.Exp(-5 * dt)); } else v = Mathf.Lerp(v, rider ? rider.go : 0, 1 - Mathf.Exp(-12 * dt));
        // four gaits, as a real horse: each has its own footfall and length of stride, the pace inside a gait follows the speed
        float a = Mathf.Max(Mathf.Abs(v), Mathf.Abs(turn) * .9f); if (gait < 4 && a > Up[gait]) gait++; else if (gait > 0 && a < Up[gait - 1] - (gait == 1 ? .06f : .4f)) gait--;
        mix = Mathf.MoveTowards(mix, gait, dt * (gait == 0 || mix < 1 ? 3.5f : 2.4f)); int g = Mathf.Min(3, (int)mix); float stride = Mathf.Lerp(Stride[g], Stride[g + 1], mix - g); anim.SetFloat(Speed, mix); anim.SetFloat(Rate, mix < .05f ? 1 : (v < -.1f ? -1 : 1) * Mathf.Clamp(a * 2 / stride, .5f, 5));   // every clip is one stride in 2 seconds
    }
    void LateUpdate()
    {
        bend = Mathf.Lerp(bend, turn, 1 - Mathf.Exp(-4 * Time.deltaTime)); if (Mathf.Abs(bend) > .01f) foreach (var n in neck) n.rotation = Quaternion.AngleAxis(bend * 11, Vector3.up) * n.rotation;   // it looks where it turns
        if (reins)
        {   // bit, hand, hand, bit: the leather sags between them
            var r = transform.right; Vector3 l1 = mouth.position - r * .1f, r1 = mouth.position + r * .1f, low = rider ? Vector3.zero : Vector3.down * .13f, l2 = reinL.position + low, r2 = reinR.position + low; int n = (reins.positionCount - 1) / 2; for (int i = 0; i < n; i++) { float k = i / (n - 1f); var sag = Vector3.down * (Mathf.Sin(k * Mathf.PI) * .12f); reins.SetPosition(i, Vector3.Lerp(l1, l2, k) + sag); reins.SetPosition(reins.positionCount - 1 - i, Vector3.Lerp(r1, r2, k) + sag); } reins.SetPosition(n, (l2 + r2) / 2);
        }
        if (rope) for (int i = 0; i < rope.positionCount; i++) { float k = i / (rope.positionCount - 1f); rope.SetPosition(i, Vector3.Lerp(mouth.position, rail.position, k) + Vector3.down * Mathf.Sin(k * Mathf.PI) * .22f); }
        if (Mathf.Abs(v) > .2f) for (int i = 0; i < hooves.Length; i++) { float h = hooves[i].position.y - transform.position.y; if (down[i] ? h > .29f : h < .235f) { down[i] = !down[i]; if (down[i]) Show.I.Hoof(hooves[i].position, v > 3); } }   // the bone sits .2 above the ground
    }
}
