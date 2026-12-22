using System.Collections; using System.Linq; using UnityEngine; using UnityEngine.AI;

/// A resident: daily errands, visible signs, and the chase when it turns out to be the robot.
public class Folk : MonoBehaviour
{
    public string title; public Body body; public NavMeshAgent agent;
    [System.NonSerialized] public Sign signs; [System.NonSerialized] public bool robot, fleeing, marked, caught; [System.NonSerialized] public float angry, stun; [System.NonSerialized] public int scans, armor;
    public bool Stunned => stun > 0; float Pace => pace * (body.limp ? .65f : 1);
    Spot spot; float flight, shield, stagger, spark, twitch, eyes, freeze, pace = 1.3f, throwAt, pick, talk, greet; bool frozen; Vector3 oilAt; Coroutine life;

    public void Begin() { agent.enabled = true; pace = Random.Range(1.0f, 1.25f); Restart(); }
    void Leave() { if (spot != null) spot.taken = null; spot = null; }
    void Restart() { if (life != null) StopCoroutine(life); Leave(); agent.isStopped = false; agent.updateRotation = true; agent.speed = Pace; agent.acceleration = 5; agent.angularSpeed = 260; life = StartCoroutine(Life()); }
    public void Reset(Sign s, bool isRobot, bool move = true)
    {
        CancelInvoke(); signs = s; robot = isRobot; fleeing = caught = marked = frozen = false; stun = angry = 0; scans = 0; body.Freeze(false); body.Glow(false); body.Reveal(false); body.Act(""); body.limp = s.HasFlag(Sign.Limp); body.twitch = 0;
        spark = Random.Range(1f, 4); twitch = Random.Range(1f, 4); eyes = Random.Range(1f, 4); freeze = Random.Range(3f, 7);
        if (move) { var o = Random.insideUnitCircle * 2; if (NavMesh.SamplePosition(Game.I.spots[Random.Range(0, Game.I.spots.Length)].pos + new Vector3(o.x, 0, o.y), out var h, 5, NavMesh.AllAreas)) agent.Warp(h.position); }
        Show.I.Mark(this); Restart();
    }
    IEnumerator Life()
    {
        yield return new WaitForSeconds(Random.Range(0, 1.5f));
        while (true)
        {
            bool fear = signs.HasFlag(Sign.Water); var free = Game.I.spots.Where(s => s.taken == null).ToArray(); var water = free.Where(s => s.water).ToArray();
            spot = water.Length > 0 && Random.value < (fear ? .5f : .2f) ? water[Random.Range(0, water.Length)] : free[Random.Range(0, free.Length)]; spot.taken = this;
            bool shy = fear && spot.water; var face = Quaternion.Euler(0, spot.face, 0); agent.SetDestination(spot.pos - (shy ? face * Vector3.forward * 2.2f : Vector3.zero));
            float until = Time.time + 60, idle = 0; yield return null; while (Time.time < until && idle < 2 && (agent.pathPending || agent.remainingDistance > .3f)) { idle = frozen || agent.velocity.magnitude > .15f ? 0 : idle + Time.deltaTime; yield return null; }   // blocked by a neighbour: this place will do
            agent.updateRotation = false; float stay = shy ? .5f : Random.Range(4f, 9f); bool acted = false;
            for (float t = 0; t < stay; t += Time.deltaTime) { transform.rotation = Quaternion.Slerp(transform.rotation, face, 1 - Mathf.Exp(-6 * Time.deltaTime)); if (!acted && t > .4f && !shy) { body.Act(spot.act); acted = true; talk = .3f; } if (acted && (talk -= Time.deltaTime) < 0) { if (spot.act == "Hammer") { talk = 1.02f; Show.I.Clang(transform.position + transform.forward * .6f + Vector3.up); } else { talk = 5.5f; if (spot.act is "Talk" or "Wave") Show.I.Voice(transform, name, spot.act == "Talk" ? "chat" : "hello"); } } yield return null; }
            if (shy) { body.Act("Recoil"); agent.speed = 1; agent.SetDestination(transform.position - transform.forward * 2.6f); yield return new WaitForSeconds(2.6f); agent.speed = Pace; } else { body.Act(""); yield return new WaitForSeconds(.3f); }
            agent.updateRotation = true; Leave();
        }
    }
    public void Offend()
    {
        angry = 6; StopCoroutine(life); Leave(); agent.ResetPath(); body.Freeze(frozen = false); agent.isStopped = false; var v = Game.I.hero.transform.position - transform.position; v.y = 0; transform.rotation = Quaternion.LookRotation(v); body.Act("Angry"); Invoke(nameof(Restart), 3);
    }
    public void Flee(float speed, int hits)
    {
        Leave(); StopCoroutine(life); CancelInvoke(); fleeing = true; body.Freeze(frozen = false); body.limp = false; body.twitch = 0; body.Act(""); body.Reveal(true); body.Act("Break");
        agent.ResetPath(); agent.updateRotation = true; agent.isStopped = false; agent.speed = flight = speed; agent.acceleration = 14; agent.angularSpeed = 540; throwAt = Time.time + 4; pick = .7f; armor = hits; shield = 2.5f; stagger = 0;
    }
    /// The first seconds and the first hits only slow the robot down, so there is always a chase. Returns what happened.
    public string Stun()
    {
        if (shield > 0) return "Щит ещё держится! Догоняй и стреляй снова."; if (stun > 0) return "Он уже оглушён: подбеги и нажми 1!"; stagger = .45f;
        if (--armor > 0) { body.Act("Recoil"); return armor == 1 ? "Попал! Броня треснула, ещё один выстрел." : $"Попал! Броня держит, ещё выстрелов: {armor}."; }
        stun = 6; body.Act("Stun"); return "Оглушён! Подбеги вплотную и нажми 1!";
    }
    public void Catch() { caught = true; fleeing = false; stun = 0; agent.ResetPath(); agent.velocity = Vector3.zero; agent.isStopped = true; body.Act("Down"); }
    /// The navigation mesh cuts over steps, so the feet are put on the real floor. A ball, not a ray: it does not fall between planks.
    void LateUpdate()
    {
        if (!agent.enabled) return; float nav = transform.position.y - agent.baseOffset; if (!Physics.SphereCast(transform.position + Vector3.up, .12f, Vector3.down, out var hit, 2, 1)) return;
        agent.baseOffset = Mathf.MoveTowards(agent.baseOffset, Mathf.Clamp(hit.point.y - nav, -.5f, .5f), Time.deltaTime * 2.4f);
    }
    void Update()
    {
        var g = Game.I; float dt = Time.deltaTime; if (caught) { body.Move(0); return; } angry -= dt;
        var go = agent.velocity; go.y = 0; float v = frozen ? 0 : go.magnitude * (Vector3.Dot(agent.velocity, transform.forward) < -.1f ? -1 : 1); body.Move(v); if (body.Step()) Show.I.Step(transform.position, v > 3, false);
        if (fleeing) { Run(g); return; } if ((greet -= dt) < 0 && angry <= 0 && g.phase == global::Phase.Watch && Vector3.Distance(transform.position, g.hero.transform.position) < 3.4f) { greet = 30; Show.I.Voice(transform, name, "hello"); }
        if (signs.HasFlag(Sign.Spark) && (spark -= dt) < 0) { spark = Random.Range(2.2f, 4.5f); Show.I.Spark(body.Hand.position); }
        if (signs.HasFlag(Sign.Twitch)) { twitch -= dt; if (twitch < 0) twitch = Random.Range(2.5f, 4.5f); body.twitch = twitch < .7f && !frozen ? Mathf.Sign(Mathf.Sin(twitch * 34)) : 0; }
        if (signs.HasFlag(Sign.Eyes) && (eyes -= dt) < 0) { eyes = Random.Range(2.5f, 4.5f); StartCoroutine(Glow()); }
        if (signs.HasFlag(Sign.Freeze) && (freeze -= dt) < 0)
        {
            if (frozen) { frozen = false; freeze = Random.Range(4f, 7); } else if (Mathf.Abs(v) > .5f) { frozen = true; freeze = 1.7f; agent.velocity = Vector3.zero; } body.Freeze(frozen); agent.isStopped = frozen;
        }
        if (signs.HasFlag(Sign.Oil) && Vector3.Distance(oilAt, transform.position) > 1.3f) { oilAt = transform.position; Show.I.Oil(oilAt); }
    }
    IEnumerator Glow() { body.Glow(true); Show.I.Eyes(body.Head); yield return new WaitForSeconds(.7f); body.Glow(false); }
    void Run(Game g)
    {
        if (g.phase != global::Phase.Chase) { agent.isStopped = true; return; }
        if (stun > 0) { stun -= Time.deltaTime; agent.speed = .7f; if (Random.value < Time.deltaTime * 6) Show.I.Spark(body.Head.position - Vector3.up * Random.value * .6f); if (stun <= 0) { body.Act(""); agent.speed = flight; } return; }
        if (JoltWorld.I && agent.velocity.sqrMagnitude > 4) JoltWorld.I.Plough(transform.position + Vector3.up * .6f, agent.velocity, 1.9f);
        shield -= Time.deltaTime; stagger -= Time.deltaTime; agent.speed = stagger > 0 ? 1.6f : flight; if (shield > 0 && Random.value < Time.deltaTime * 9) Show.I.Spark(body.Head.position - Vector3.up * Random.value);
        var me = transform.position; var h = g.hero.transform.position; float d = Vector3.Distance(me, h); pick -= Time.deltaTime;
        if (g.escape < 0) { if (pick < 0) { agent.SetDestination(g.gate.position); pick = 1; } }
        else if (pick < 0 || agent.hasPath && agent.remainingDistance < 1.5f)
        {   // the best hiding place: far from the hunter, and not through them
            pick = Random.Range(2.2f, 3.5f); var best = me; float top = float.MinValue;
            foreach (var s in g.spots) { var go = s.pos - me; float near = go.magnitude; if (near < 9) continue; float score = Vector3.Distance(s.pos, h) - near * .35f - 14 * Mathf.Max(0, Vector3.Dot(go / near, (h - me).normalized)) + Random.value * 8; if (score > top) { top = score; best = s.pos; } }
            agent.SetDestination(best);
        }
        if (Time.time > throwAt && d > 5 && d < 17 && g.hero.Sees(body.Head.position))
        {
            throwAt = Time.time + Random.Range(4.5f, 6.5f) - g.contract * .7f; body.Act("Throw"); var dir = h + g.hero.Velocity * .5f - me; dir.y = 0; dir.Normalize();
            var b = Instantiate(g.barrel, me + dir * 1.1f + Vector3.up * .8f, Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, 90)); b.GetComponent<Roller>().Throw(dir * 8.5f + Vector3.up * 1.5f, Vector3.Cross(Vector3.up, dir) * 14); Show.I.Throw(me);
        }
    }
}
