using System.Collections; using System.Collections.Generic; using System.Linq; using UnityEngine;

/// Effects, sound, slow motion and the title camera of the crafted version.
public class CraftedShow : Show
{
    public Hud hud; public AudioClip[] clips; public Material glow, dust, oil, beam; public GameObject plank, plate; public Light flash; public Transform titleAt;
    [System.NonSerialized] public float music = .5f, sound = .7f, shake = 1;
    ParticleSystem sparks, puffs, motes, gold; LineRenderer bolt; AudioSource songA, songB, wind; AudioSource[] pool; int turn, oilN; readonly Dictionary<string, AudioClip[]> bank = new(); readonly Transform[] spots = new Transform[48]; float boltT, flashT, duck = 1, turnT; float hush; double slowUntil; AudioSource crowd; readonly Dictionary<Transform, AudioSource> voices = new();
    static readonly Color Teal = new(.18f, .88f, .82f), Sand = new(.78f, .6f, .42f);

    protected override void Awake()
    {
        base.Awake(); foreach (var g in clips.OrderBy(c => c.name).GroupBy(c => System.Text.RegularExpressions.Regex.Replace(c.name, "_?\\d+$", ""))) bank[g.Key] = g.ToArray();
        sparks = Make(glow, 400, .5f, .035f, 1.1f, true); puffs = Make(dust, 200, .9f, .5f, -.02f, false); gold = Make(glow, 120, 1.1f, .06f, .7f, true); motes = Make(dust, 260, 9, .05f, 0, false);
        var e = motes.emission; e.rateOverTime = 26; var sh = motes.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(26, 5, 26); var m = motes.main; m.startColor = new Color(1, .8f, .55f, .5f); m.startSpeed = .12f; var n = motes.noise; n.enabled = true; n.strength = .25f; n.frequency = .25f; motes.Play();
        bolt = new GameObject("Bolt").AddComponent<LineRenderer>(); bolt.sharedMaterial = beam; bolt.widthMultiplier = .025f; bolt.enabled = false; flash.enabled = false;
        pool = Enumerable.Range(0, 18).Select(_ => Source(1)).ToArray(); songA = Source(0); songB = Source(0); wind = Source(0); wind.clip = bank["wind"][0]; wind.loop = true; wind.Play(); crowd = Source(1); crowd.transform.position = new Vector3(-11, 1.5f, 0); crowd.maxDistance = 26; crowd.clip = bank["crowd"][0]; crowd.loop = true; crowd.Play(); StartCoroutine(Town()); songA.loop = songB.loop = true;
    }
    AudioSource Source(float space) { var s = new GameObject("Sound").AddComponent<AudioSource>(); s.transform.SetParent(transform); s.spatialBlend = space; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 3; s.maxDistance = 38; s.dopplerLevel = 0; s.playOnAwake = false; return s; }
    ParticleSystem Make(Material mat, int max, float life, float size, float gravity, bool streak)
    {
        var p = new GameObject("Fx").AddComponent<ParticleSystem>(); p.Stop(); p.transform.SetParent(transform); var m = p.main; m.maxParticles = max; m.startLifetime = life; m.startSize = new ParticleSystem.MinMaxCurve(size * .6f, size * 1.4f); m.gravityModifier = gravity; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startSpeed = 0; var e = p.emission; e.rateOverTime = 0; var sh = p.shape; sh.enabled = false;
        var s = p.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1, streak ? AnimationCurve.Linear(0, 1, 1, 0) : AnimationCurve.EaseInOut(0, .4f, 1, 1.5f)); var c = p.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(streak ? 1 : 0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(0, 1) }); c.color = g;
        var r = p.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; if (streak) { r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .035f; r.lengthScale = 1; } return p;
    }
    void Burst(ParticleSystem p, Vector3 at, int n, float speed, Color c, float up = 0, float size = 0) { for (int i = 0; i < n; i++) { var e = new ParticleSystem.EmitParams { position = at + Random.insideUnitSphere * .05f, velocity = Random.insideUnitSphere * speed + Vector3.up * up, startColor = c, applyShapeToPosition = false }; if (size > 0) e.startSize = size * Random.Range(.7f, 1.3f); p.Emit(e, 1); } }
    public void Sound(string n, Vector3 at, float vol = 1, float pitch = 1, bool flat = false, float far = 38)
    {
        if (!bank.TryGetValue(n, out var c)) { Debug.LogError("No sound " + n); return; } var s = pool[turn++ % pool.Length]; s.transform.position = at; s.spatialBlend = flat ? 0 : 1; s.maxDistance = far; s.clip = c[Random.Range(0, c.Length)]; s.volume = vol * sound * Random.Range(.88f, 1f); s.pitch = pitch * Random.Range(.94f, 1.06f); s.Play();
    }
    public void Click() => Sound("click", Vector3.zero, .6f, 1, true);
    void Song(string n) { var c = bank[n][0]; if (songA.clip == c) return; (songA, songB) = (songB, songA); songA.clip = c; songA.volume = 0; songA.Play(); }
    void Slow(float time, float rate) { if (Game.I.paused || slowUntil > Time.realtimeSinceStartupAsDouble) return; slowUntil = System.Math.Max(slowUntil, Time.realtimeSinceStartupAsDouble + time); Time.timeScale = rate; }
    void Flash(Vector3 at, Color c, float power) { flash.transform.position = at; flash.color = c; flash.intensity = power; flash.enabled = true; flashT = 1; }

    public override void Phase(Phase p)
    {
        hud.Screen(p); switch (p) { case global::Phase.Title: case global::Phase.Poster: Song("western_streets"); if (p == global::Phase.Poster) Sound("bookFlip", Vector3.zero, .8f, 1, true); break; case global::Phase.Watch: Song("robo_western"); break; case global::Phase.Chase: Song("chase_pulse_faster"); break; case global::Phase.Won: Song("western_streets"); break; case global::Phase.Lost: Song("desert_of_lost_souls"); break; }
    }
    public override void Say(string s) => hud.Say(s);
    public override void Mark(Folk f) { hud.Mark(f); if (f.marked) Sound("click", Vector3.zero, .5f, 1.3f, true); }
    public override void Step(Vector3 p, bool run, bool hero) { bool wood = p.y > .2f && p.z < 56; Sound(wood ? "footstep_wood" : "footstep_carpet", p, hero ? run ? .5f : .3f : run ? .6f : .22f, run ? 1.05f : .95f); if (run) Burst(puffs, p + Vector3.up * .05f, 3, .5f, new Color(Sand.r, Sand.g, Sand.b, .28f), .3f, .45f); }
    public override void Spark(Vector3 p) { Burst(sparks, p, 22, 2.6f, new Color(1, .85f, .5f) * 1, 1); Burst(sparks, p, 8, 1.5f, Teal, .5f); Flash(p, new Color(1, .8f, .5f), 5); Sound("zap", p, .8f, 1.2f); }
    public override void Oil(Vector3 p)
    {
        int i = oilN++ % spots.Length; if (!spots[i]) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.GetComponent<Renderer>().sharedMaterial = oil; q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; spots[i] = q.transform; }
        spots[i].SetPositionAndRotation(p + Vector3.up * .025f, Quaternion.Euler(90, Random.value * 360, 0)); spots[i].localScale = Vector3.one * Random.Range(.22f, .4f); spots[i].gameObject.SetActive(true);
    }
    public override void Eyes(Transform head) { StartCoroutine(Run()); IEnumerator Run() { for (float t = 0; t < .7f; t += Time.deltaTime) { if (Random.value < .5f) Burst(sparks, head.position + head.root.forward * .13f + Vector3.up * .08f, 1, .1f, Teal, 0, .09f); yield return null; } } }
    public override void Scan(Folk f, bool found)
    {
        var h = Game.I.hero; Sound("computerNoise", h.transform.position, .5f, 1.3f); Sound(found ? "highUp" : "lowDown", Vector3.zero, .45f, 1, true); StartCoroutine(Run());
        IEnumerator Run() { for (float t = 0; t < .8f; t += Time.deltaTime) { float y = Mathf.PingPong(t * 4.5f, 1.8f); for (int i = 0; i < 3; i++) { float a = Random.value * 6.28f; Burst(sparks, f.transform.position + new Vector3(Mathf.Cos(a) * .42f, y, Mathf.Sin(a) * .42f), 1, .05f, found ? new Color(1, .7f, .3f) : Teal, .1f, .035f); } yield return null; } }
    }
    public override void Wrong(Folk f) { Sound("error", Vector3.zero, .6f, 1, true); Game.I.hero.shake = .45f * shake; }
    public override void Reveal(Folk f) { var p = f.body.Head.position; Burst(sparks, p, 70, 5, Teal, 2); Burst(puffs, p, 10, 1.2f, new Color(.6f, .6f, .65f, .4f), .6f, .6f); Flash(p + f.transform.forward * .4f, Teal, 30); Sound("servo", p, 1); Sound("impactMetal_heavy", p, .9f); Slow(.9f, .3f); Game.I.hero.shake = .7f * shake; }
    public override void Shot(Vector3 from, Vector3 to, bool hit)
    {
        var d = (to - from).normalized; bolt.enabled = true; boltT = .05f; bolt.positionCount = 2; bolt.SetPosition(0, from + d * .3f); bolt.SetPosition(1, to);
        Flash(from + d * .25f, new Color(1, .72f, .38f), 7); Burst(sparks, from, 16, 1.1f, new Color(1, .75f, .35f), .2f); for (int i = 0; i < 7; i++) Burst(puffs, from + d * (.1f + i * .07f), 1, .35f, new Color(.85f, .82f, .78f, .34f), .35f, .22f + i * .05f);
        Burst(sparks, to, hit ? 45 : 16, 4, hit ? Teal : new Color(1, .8f, .5f), 1); if (!hit) Burst(puffs, to, 6, 1, new Color(Sand.r, Sand.g, Sand.b, .4f), .5f, .4f);
        Sound("gunshot", from, 1, 1, false, 120); if (hit) { Sound("impactMetal_heavy", to, .9f, 1.2f); Sound("zap", to, .8f, .8f); } Game.I.hero.shake = Mathf.Max(Game.I.hero.shake, .38f * shake); if (hit) { Slow(.07f, .05f); for (int i = 0; i < 4; i++) Loose(plate, to + Random.insideUnitSphere * .15f, d * 2 + Random.insideUnitSphere * 3 + Vector3.up * 2.5f, 12); } JoltWorld.I.Blast(to, 1.6f, 4);
    }
    /// Every speaker has an own source that follows them; nobody talks over themselves.
    public override void Voice(Transform at, string who, string kind, float wait = 0) => StartCoroutine(Talk(at, who, kind, wait));
    IEnumerator Talk(Transform at, string who, string kind, float wait)
    {
        if (wait > 0) yield return new WaitForSeconds(wait); if (!bank.TryGetValue($"v_{who}_{kind}", out var c)) { Debug.LogError($"No voice {who} {kind}"); yield break; }
        if (!voices.TryGetValue(at, out var s)) { s = Source(who == "Hero" ? .35f : 1); s.transform.SetParent(at, false); s.transform.localPosition = Vector3.up * 1.6f; s.minDistance = 2.2f; voices[at] = s; }
        bool calm = kind is "chat" or "hello"; if (s.isPlaying && calm) yield break; s.Stop(); s.maxDistance = calm ? 17 : 45; AudioClip n; do n = c[Random.Range(0, c.Length)]; while (c.Length > 1 && n == s.clip); s.clip = n; s.volume = sound * (calm ? .85f : 1); s.Play(); if (!calm) hush = n.length;
    }
    public override void Clang(Vector3 p) { Sound("impactMetal_medium", p, .55f, 1.15f); Burst(sparks, p, 6, 1.6f, new Color(1, .7f, .35f), .8f); }
    public override void Hoof(Vector3 p, bool run) { Sound("footstep_carpet", p, run ? .8f : .5f, .62f); Sound("footstep_wood", p, run ? .35f : .2f, .7f); Burst(puffs, p, run ? 3 : 1, .4f, new Color(Sand.r, Sand.g, Sand.b, .26f), .25f, .4f); }
    public override void Neigh(Vector3 p) => Sound("neigh", p, .8f, 1, false, 55);
    IEnumerator Town() { while (true) { yield return new WaitForSeconds(Random.Range(14f, 34)); Sound("dog", new Vector3(Random.value < .5f ? -24 : 23, 1, Random.Range(-30, 34)), .5f, 1, false, 70); } }
    public override void Prize(Vector3 p) { Sound("handleCoins", Vector3.zero, .9f, 1, true); Burst(gold, p, 40, 2.4f, new Color(1, .78f, .35f), 2.6f); Sound("highUp", Vector3.zero, .4f, 1, true); }
    public override void Flag(Vector3 p) { Sound("confirmation", Vector3.zero, .7f, 1, true); Burst(gold, p + Vector3.up * 2, 24, 3, new Color(1, .78f, .35f), 2); }
    public override void Fire(Vector3 p)
    {
        var f = Make(glow, 90, .75f, .42f, -.06f, false); f.transform.position = p + Vector3.up * .25f; var m = f.main; m.startColor = new Color(1, .36f, .08f, .5f); m.startSpeed = .7f; var s = f.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 9; s.radius = .16f; s.rotation = new Vector3(-90, 0, 0); var e = f.emission; e.rateOverTime = 55; var z = f.sizeOverLifetime; z.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, .15f)); f.Play();
    }
    public override void Throw(Vector3 p) { Sound("impactPlank_medium", p, .7f, .8f); Sound("servo", p, .5f, 1.5f); }
    public override void Crash(Vector3 p, bool hero)
    {
        Sound("impactPlank_medium", p, 1, .9f); if (hero) { Sound("impactMetal_medium", p, .6f, .7f); Game.I.hero.shake = shake; Slow(.06f, .05f); } Burst(puffs, p, 14, 1.8f, new Color(Sand.r, Sand.g, Sand.b, .45f), .8f, .9f);
        JoltWorld.I.Blast(p, 2.2f, 4); for (int i = 0; i < 9; i++) Loose(plank, p + Random.insideUnitSphere * .3f + Vector3.up * .25f, Random.insideUnitSphere * 4 + Vector3.up * 3, 8);
    }
    void Loose(GameObject what, Vector3 at, Vector3 v, float life) { var o = Instantiate(what, at, Random.rotation); o.GetComponent<JoltProp>().Launch(v, Random.insideUnitSphere * 14); Destroy(o, life + Random.value * 3); }
    public override void Roll(Vector3 p) { Sound("cloth", p, .7f); Sound("footstep_carpet", p, .6f, .7f); Burst(puffs, p + Vector3.up * .1f, 9, 1, new Color(Sand.r, Sand.g, Sand.b, .35f), .4f, .7f); }
    public override void Captured(Folk f) { var p = f.transform.position + Vector3.up; Burst(sparks, p, 60, 4, Teal, 1); Burst(gold, p + Vector3.up, 50, 3, new Color(1, .78f, .35f), 3); Burst(puffs, f.transform.position, 14, 1.5f, new Color(Sand.r, Sand.g, Sand.b, .4f), .4f, .9f); Sound("handleCoins", Vector3.zero, .9f, 1, true); Sound("cowboy_sting", Vector3.zero, .6f, 1, true); Sound("impactBell_heavy", p, .6f); Slow(1.1f, .3f); duck = .15f; Game.I.hero.shake = .6f * shake; }
    public override void Faces() { Sound("forceField", Vector3.zero, .6f, .8f, true); Sound("lowThreeTone", Vector3.zero, .6f, 1, true); }
    public override void End(bool won) { Sound(won ? "cowboy_sting" : "lowThreeTone", Vector3.zero, .7f, 1, true); }
    void Update()
    {
        float dt = Time.unscaledDeltaTime; var g = Game.I; if (slowUntil > 0 && Time.realtimeSinceStartupAsDouble >= slowUntil) { slowUntil = 0; if (!g.paused) Time.timeScale = 1; }
        duck = Mathf.MoveTowards(duck, 1, dt * .22f); hush -= dt; float loud = music * .55f * duck * (hush > 0 ? .45f : 1); songA.volume = Mathf.MoveTowards(songA.volume, loud, dt * .5f); songB.volume = Mathf.MoveTowards(songB.volume, 0, dt * .5f); if (songB.volume == 0 && songB.isPlaying) songB.Stop(); wind.volume = .3f * sound; crowd.volume = .28f * sound;
        if (bolt.enabled && (boltT -= dt) < 0) bolt.enabled = false; if (flash.enabled) { flashT -= dt * 6; flash.intensity *= Mathf.Exp(-9 * dt); if (flashT < -1) flash.enabled = false; }
        motes.transform.position = g.hero.cam.transform.position + g.hero.cam.transform.forward * 9 + Vector3.up;
    }
    void LateUpdate()
    {
        var g = Game.I; if (g.phase != global::Phase.Title) return; turnT += Time.deltaTime; var c = g.hero.cam.transform; c.position = titleAt.position + titleAt.right * Mathf.Sin(turnT * .12f) * .3f + Vector3.up * Mathf.Sin(turnT * .2f) * .12f; c.rotation = titleAt.rotation * Quaternion.Euler(0, -Mathf.Sin(turnT * .12f) * 2, 0);
    }

}
