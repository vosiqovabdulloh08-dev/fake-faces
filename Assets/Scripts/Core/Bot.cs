using System.Linq;
using System.Collections; using UnityEngine; using UnityEngine.AI; using UnityEngine.SceneManagement; using UnityEngine.Rendering.Universal;

/// Opens the town. With "-bot folder" it plays the whole game itself and takes pictures.
public class Bot : MonoBehaviour
{
    public static bool On; static string dir, tag; float shot, stuck; NavMeshPath path; Vector3 last; int frames, n; float time, worst;
    static string Arg(string a) { var x = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(x, a); return i < 0 ? null : i + 1 < x.Length ? x[i + 1] : ""; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Boot()
    {
        tag = "crafted"; dir = Arg("-bot");
        if (dir != null) { On = true; Application.logMessageReceived += (m, s, t) => { if (t is LogType.Exception or LogType.Error) System.Console.WriteLine("BOT ERROR " + m); }; var o = new GameObject("Bot"); DontDestroyOnLoad(o); o.AddComponent<Bot>(); if (Arg("-seed") is string q) Random.InitState(int.Parse(q)); }
        if (SceneManager.GetActiveScene().name == "Boot") SceneManager.LoadScene("Crafted");
    }
    void Snap(string name) { if (Arg("-nosnap") == null) ScreenCapture.CaptureScreenshot($"{dir}/{tag}_{n++:00}_{name}.png"); }
    IEnumerator Start()
    {
        path = new NavMeshPath(); QualitySettings.vSyncCount = 0; while (!Game.I) yield return null; yield return new WaitForSeconds(2.5f); var g = Game.I;
        if (Arg("-dots") != null) { yield return Dots(); yield break; } if (Arg("-bench") != null) { yield return Bench(); yield break; } if (Arg("-ride") != null) { yield return Ride(); yield break; } if (Arg("-tour") != null) { yield return Tour(); yield break; } if (Arg("-watch") != null) { yield return Guard(); yield break; } if (Arg("-acts") != null) { yield return Poses(); yield break; } if (Arg("-moves") != null) { yield return Moves(); yield break; }
        if (Arg("-sound") != null) FindAnyObjectByType<AudioListener>().gameObject.AddComponent<Tape>().Open(dir + "/sound.raw");
        Snap("title"); yield return new WaitForSeconds(.5f); g.Next(); yield return new WaitForSeconds(1); Snap("poster"); yield return new WaitForSeconds(.5f); g.Next();
        bool slow = Arg("-slow") != null, rest = !slow; if (slow) { g.NewContract(2); yield return new WaitForSeconds(1); g.Next(); Time.timeScale = 3; }   // a slow hunter: the boss must change faces, then escape, and the game is lost
        float limit = Time.time + 900, chase = 0, until = 0; bool accused = false, scanned = false; var was = g.phase; shot = Time.time + 3;
        while (g.phase is not (Phase.Won or Phase.Lost) && Time.time < limit)
        {
            yield return null; var h = g.hero; h.pad = default; frames++; time += Time.unscaledDeltaTime; if (frames > 60) worst = Mathf.Max(worst, Time.unscaledDeltaTime); if (Time.unscaledDeltaTime > .034f) Debug.Log($"BOT HITCH {Time.unscaledDeltaTime * 1000:0}ms at {Time.time:0.0} {g.phase}");
            if (g.phase != was)
            {
                Debug.Log($"BOT {Time.time:0} {was} -> {g.phase} contract {g.contract} coins {g.coins} mistakes {g.mistakes} robot {g.robot.title} signs {g.robot.signs} faces {g.faces}"); was = g.phase; until = Time.time + .35f;
                if (was == Phase.Poster) { yield return new WaitForSeconds(1.2f); Snap("poster"); yield return new WaitForSeconds(.4f); g.Next(); continue; }
            }
            if (!rest && g.phase == Phase.Chase && g.escape < 80) { rest = true; g.Pause(true); yield return new WaitForSecondsRealtime(1); Snap("pause"); yield return new WaitForSecondsRealtime(.5f); g.Pause(false); Time.timeScale = 3; }
            if (until > 0 && Time.time > until) { until = 0; Snap(was.ToString()); } if (Time.time > shot) { shot = Time.time + (g.phase == Phase.Chase ? 2.5f : 6); Snap("play"); }
            if (g.phase == Phase.Watch)
            {
                var f = accused ? g.robot : System.Array.Find(g.folk, x => !x.robot); float d = Go(f.transform.position, 2, false); if (d < 9) LookAt(f.transform.position + Vector3.up * 1.3f);
                if (!scanned && d < 9 && h.target == f) { h.pad.scan = scanned = true; until = Time.time + .25f; } else if (d < 2.6f && h.target == f) { h.pad.act = true; if (!accused) until = Time.time + .4f; accused = true; }
            }
            else if (g.phase == Phase.Chase && !slow)
            {
                var f = g.robot; chase += Time.deltaTime; float d = Go(f.transform.position, 1.6f, true);
                if (d < 20 && h.Sees(f.transform.position + Vector3.up * 1.2f))
                {
                    LookAt(f.transform.position + Vector3.up * 1.2f); if (f.Stunned) { if (d < Hero.Reach - .2f) h.pad.act = true; } else if (d < 16 && h.shotWait < -.6f && h.target == f) { until = Time.time + .16f; h.pad.act = true; }
                }
                foreach (var r in FindObjectsByType<Roller>(FindObjectsSortMode.None)) if (Vector3.Distance(r.transform.position, h.transform.position) < 2.8f) h.pad.roll = true;
            }
            if ((h.transform.position - last).magnitude > .5f) { last = h.transform.position; stuck = Time.time; } else if (Time.time - stuck > 6 && g.phase is Phase.Chase or Phase.Watch) { Debug.Log($"BOT STUCK {h.transform.position} robot {g.robot.transform.position}"); stuck = Time.time; }
        }
        yield return new WaitForSeconds(1.5f); Snap("end"); Debug.Log($"BOT RESULT {tag} {g.phase} coins {g.coins} mistakes {g.mistakes} time {g.played:0} chase {chase:0} fps {frames / time:0} worst {worst * 1000:0}ms"); yield return new WaitForSeconds(1); Application.Quit();
    }
    float Go(Vector3 to, float stop, bool run)
    {
        var h = Game.I.hero; float d = Vector3.Distance(h.transform.position, to); if (d < stop || !NavMesh.SamplePosition(to, out var hit, 4, NavMesh.AllAreas) || !NavMesh.SamplePosition(h.transform.position, out var me, 3, NavMesh.AllAreas) || !NavMesh.CalculatePath(me.position, hit.position, NavMesh.AllAreas, path) || path.corners.Length < 2) return d;
        var v = path.corners[1] - h.transform.position; v.y = 0; if (v.magnitude < .3f && path.corners.Length > 2) { v = path.corners[2] - h.transform.position; v.y = 0; }
        LookAt(h.transform.position + v.normalized * 8 + Vector3.up * 1.2f); v = Quaternion.Euler(0, -h.yaw, 0) * v.normalized; h.pad.move = new Vector2(v.x, v.z); h.pad.run = run || d > 12; return d;
    }
    void LookAt(Vector3 p) { var h = Game.I.hero; var v = p - h.cam.transform.position; h.pad.look = new Vector2(Mathf.DeltaAngle(h.yaw, Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg), Mathf.DeltaAngle(-Mathf.Atan2(v.y, new Vector2(v.x, v.z).magnitude) * Mathf.Rad2Deg, h.pitch)) * Mathf.Min(1, Time.deltaTime * 9); }
    Camera Own()
    {
        var g = Game.I; var c = new GameObject("TourCam").AddComponent<Camera>(); c.CopyFrom(g.hero.cam); var d = c.gameObject.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing = tag == "crafted"; if (tag == "crafted") d.SetRenderer(1); g.hero.cam.enabled = false; return c;
    }
    /// Milliseconds per frame at three views, with one thing switched off at a time.
    IEnumerator Bench()
    {
        var g = Game.I; g.NewContract(0); yield return new WaitForSeconds(1); g.Next(); g.hero.enabled = false; var c = Own(); var a = (UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline; var d = c.GetComponent<UniversalAdditionalCameraData>(); d.antialiasing = g.hero.cam.GetComponent<UniversalAdditionalCameraData>().antialiasing;
        var all = FindObjectsByType<Renderer>(FindObjectsSortMode.None); void Some(System.Func<Renderer, bool> f, bool on) { foreach (var r in all) if (r && f(r)) r.enabled = on; } bool Named(Renderer r, string n) { for (var t = r.transform; t; t = t.parent) if (t.name.StartsWith(n)) return true; return false; }
        bool Plant(Renderer r) => Named(r, "wild_") || Named(r, "quiver") || Named(r, "dead_"); bool Rock(Renderer r) => Named(r, "namaqua"); bool Man(Renderer r) => r.GetComponentInParent<RealBody>(); bool Ride(Renderer r) => r.GetComponentInParent<Horse>(); var lamps = FindObjectsByType<Light>(FindObjectsSortMode.None);
        var cases = new (string, System.Action, System.Action)[] { ("all", () => { }, () => { }), ("msaa1", () => a.msaaSampleCount = 1, () => a.msaaSampleCount = 4), ("msaa2", () => a.msaaSampleCount = 2, () => a.msaaSampleCount = 4), ("smaa off", () => d.antialiasing = AntialiasingMode.None, () => d.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing), ("post off", () => d.renderPostProcessing = false, () => d.renderPostProcessing = true), ("ssao off", () => d.SetRenderer(0), () => d.SetRenderer(1)), ("shadow 2048", () => a.mainLightShadowmapResolution = 2048, () => a.mainLightShadowmapResolution = 4096), ("shadow 45m 2casc", () => { a.shadowDistance = 45; a.shadowCascadeCount = 2; }, () => { a.shadowDistance = 70; a.shadowCascadeCount = 4; }), ("shadows off", () => a.shadowDistance = 0, () => a.shadowDistance = 70), ("opaque tex off", () => a.supportsCameraOpaqueTexture = false, () => a.supportsCameraOpaqueTexture = true), ("scale .8", () => a.renderScale = .8f, () => a.renderScale = 1), ("plants off", () => Some(Plant, false), () => Some(Plant, true)), ("rocks off", () => Some(Rock, false), () => Some(Rock, true)), ("people off", () => Some(Man, false), () => Some(Man, true)), ("horses off", () => Some(Ride, false), () => Some(Ride, true)), ("lamps off", () => { foreach (var l in lamps) if (l.type == LightType.Point) l.enabled = false; }, () => { foreach (var l in lamps) if (l.type == LightType.Point) l.enabled = true; }) };
        foreach (var (view, p, to) in new[] { ("street", new Vector3(0, 1.8f, -34), new Vector3(0, 2.2f, 10)), ("title", new Vector3(2.2f, 1.75f, -33.2f), new Vector3(-.9f, 2.1f, 10)), ("middle", new Vector3(3, 1.8f, 12), new Vector3(-6, 2, -10)) })
        {
            c.transform.position = p; c.transform.LookAt(to); c.fieldOfView = 58; var line = $"BOT BENCH {view}:"; foreach (var (name, on, off) in cases) { on(); for (int i = 0; i < 25; i++) yield return null; float t = Time.realtimeSinceStartup; for (int i = 0; i < 70; i++) yield return null; line += $" | {name} {(Time.realtimeSinceStartup - t) / 70 * 1000:0.0}"; off(); } Debug.Log(line);
        }
        long tris = 0; var by = new System.Collections.Generic.Dictionary<string, long>(); foreach (var r in all) { if (!r) continue; var m = r is SkinnedMeshRenderer k ? k.sharedMesh : r.GetComponent<MeshFilter>() ? r.GetComponent<MeshFilter>().sharedMesh : null; if (!m) continue; long q = 0; for (int i = 0; i < m.subMeshCount; i++) q += m.GetIndexCount(i) / 3; tris += q; by[m.name] = (by.TryGetValue(m.name, out var w) ? w : 0) + q; }
        Debug.Log($"BOT TRIS {tris / 1000}k of {all.Length}: " + string.Join(", ", System.Linq.Enumerable.Select(System.Linq.Enumerable.Take(System.Linq.Enumerable.OrderByDescending(by, x => x.Value), 22), x => $"{x.Key} {x.Value / 1000}k"))); Application.Quit();
    }
    /// One wall with one effect switched off at a time, to find which of them draws a flaw.
    IEnumerator Dots()
    {
        var g = Game.I; g.NewContract(0); yield return new WaitForSeconds(1); g.Next(); g.hero.enabled = false; var c = Own(); var a = (UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline; var d = c.GetComponent<UniversalAdditionalCameraData>(); d.antialiasing = g.hero.cam.GetComponent<UniversalAdditionalCameraData>().antialiasing;
        c.fieldOfView = 58; c.transform.position = new Vector3(2, 1.7f, 4); c.transform.LookAt(new Vector3(-8, 2.4f, 1));
        foreach (var (name, on, off) in new (string, System.Action, System.Action)[] { ("all", () => { }, () => { }), ("ssao", () => d.SetRenderer(0), () => d.SetRenderer(1)), ("msaa", () => a.msaaSampleCount = 1, () => a.msaaSampleCount = 4), ("smaa", () => d.antialiasing = AntialiasingMode.None, () => d.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing), ("post", () => d.renderPostProcessing = false, () => d.renderPostProcessing = true), ("shadow", () => a.shadowDistance = 0, () => a.shadowDistance = 50) })
        { on(); for (int i = 0; i < 20; i++) yield return null; Snap("dots_" + name); for (int i = 0; i < 5; i++) yield return null; off(); }
        Application.Quit();
    }
    /// On horseback through the gate, the whole race, then pots and chests on foot: with the same keys as a player.
    IEnumerator Ride()
    {
        var g = Game.I; g.NewContract(0); yield return new WaitForSeconds(1); g.Next(); yield return new WaitForSeconds(.5f); var h = g.hero; var v = Valley.I; float next = 0, low = 0, top = 0; int f = 0; float tf = 0;
        IEnumerator Wait(float t, Pad p = default, string film = null, float gap = .14f, float ahead = .3f) { float w = 0; for (; t > 0; t -= Time.deltaTime) { h.pad = p; p.ride = p.act = false; if (film != null && (w -= Time.deltaTime) <= 0) { w = gap; Film(ahead); Snap(film); } else if (film != null) Film(ahead); yield return null; } }
        Camera side = null; void Film(float ahead) { var t = h.mount ? h.mount.transform : h.transform; side.transform.position = t.position - t.right * 4.6f + t.forward * ahead + Vector3.up * 1.7f; side.transform.LookAt(t.position + Vector3.up * 1.35f); } void Cut(bool on) { if (!side) { side = Own(); side.fieldOfView = 40; } side.enabled = on; h.cam.enabled = !on; }
        var horse = Horse.All.OrderBy(x => Vector3.Distance(x.transform.position, new Vector3(3.3f, 0, -28))).First(); var q = horse.transform; h.Place(q.position - q.right * 1.5f + Vector3.up * .05f, q.eulerAngles.y); yield return Wait(.6f); Snap("hint"); yield return null; Debug.Log($"BOT BESIDE {(h.beside ? h.beside.name : "none")}");
        Cut(true); yield return Wait(1.6f, new Pad { ride = true }, "mount", .12f); yield return Wait(.5f, default, "sit", .25f, 2.5f); Cut(false); Debug.Log($"BOT MOUNTED {(bool)h.mount} seat {h.body.transform.position}");
        IEnumerator To(Vector3 p, float r, bool run, string film = null) { float end = Time.time + 60, w = 0; while (true) { var d = p - h.transform.position; d.y = 0; if (d.magnitude < r || Time.time > end) { if (Time.time > end) Debug.Log($"BOT RIDE STUCK at {h.transform.position} for {p}"); break; } float a = Vector3.SignedAngle(h.transform.forward, d, Vector3.up); h.pad = new Pad { move = new Vector2(Mathf.Clamp(a / 12, -1, 1), Mathf.Abs(a) > 100 ? 0 : 1), run = run && Mathf.Abs(a) < 45 }; top = Mathf.Max(top, h.go); f++; tf += Time.unscaledDeltaTime; low = Mathf.Max(low, f > 20 ? Time.unscaledDeltaTime : 0); if (Time.time > next) { next = Time.time + 2.2f; Snap("game"); } if (film != null) { Film(.2f); if ((w -= Time.deltaTime) <= 0) { w = .1f; Snap(film); } } yield return null; } }
        foreach (var p in new[] { new Vector3(1, 0, -22) }) yield return To(p, 2, false); Cut(true); yield return To(new Vector3(1.5f, 0, -12), 1.5f, false, "walkhorse"); Cut(false); foreach (var p in new[] { new Vector3(2.6f, 0, 2), new(2.9f, 0, 9), new(0, 0, 22), new(0, 0, 46), new(0, 0, 76) }) yield return To(p, 2, true);
        if (Arg("-nosnap") == null)
        {   // every gait from the side, 1/60 s a frame; planted hooves must not slide
            Time.captureFramerate = 60; Cut(true); foreach (var (name, speed, run) in new[] { ("walk", 1.8f, false), ("trot", 3.6f, true), ("canter", 5.4f, true), ("gallop", 8f, true) })
            {
                h.Place(new Vector3(-30, .3f, 92), 90); q.SetPositionAndRotation(h.transform.position + Vector3.forward * .5f, Quaternion.Euler(0, 90, 0)); yield return null; yield return null; if (!h.mount) { h.pad = new Pad { ride = true }; yield return null; h.pad = default; for (float w = 0; w < 1.6f; w += Time.deltaTime) yield return null; }
                float slide = 0, w2 = 0; int k = 0, shots = 0; var old = new Vector3[4]; for (float t = 0; t < 2.6f; t += Time.deltaTime)
                {
                    h.pad = new Pad { move = new Vector2(0, 1), run = run }; h.go = speed; Film(.1f); if (t > 1.4f && (w2 -= Time.deltaTime) <= 0 && shots < 8) { w2 = .075f * (speed < 2 ? 1.9f : 1); shots++; Snap("gait_" + name); } yield return new WaitForEndOfFrame();
                    for (int i = 0; i < 4; i++) { var o = h.mount.hooves[i].position; float up = o.y - h.transform.position.y; if (t > 1.4f && up < .207f && old[i] != default) { slide += new Vector2(o.x - old[i].x, o.z - old[i].z).magnitude / Time.deltaTime; k++; } old[i] = up < .207f ? o : default; }
                }
                Debug.Log($"BOT GAIT {name} speed {speed} mix {h.mount.mix:0.0} hoof slide {(k > 0 ? slide / k : -1):0.00} m/s in {k}");
            }
            Time.captureFramerate = 0; Cut(false); yield return To(new Vector3(0, 0, 80), 4, true);
        }
        for (int lap = 0; lap < 1; lap++) { yield return To(v.flags[0].position, 5, true); for (int i = 1; i < 9; i++) { if (i == 2) { Cut(true); yield return To(Vector3.Lerp(v.flags[1].position, v.flags[2].position, .3f), 3, true, "gallop"); Cut(false); } yield return To(v.flags[i % 8].position, 5, true); } }
        Debug.Log($"BOT RACE best {v.best:0.0} top speed {top:0.0} coins {g.coins} fps {f / tf:0} worst {low * 1000:0}ms"); yield return Wait(.6f); Snap("finish"); yield return Wait(1.5f);
        Cut(true); yield return Wait(1.8f, new Pad { ride = true }, "off", .2f); Cut(false); Debug.Log($"BOT OFF {!h.mount} at {h.transform.position} ground {Height(h.transform.position)}"); yield return Wait(.5f); Snap("foot");
        h.Place(new Vector3(-28, .1f, 132), 0); yield return Wait(1); for (int i = 0; i < 16 && v.Broken < v.pots.Length; i++) { var t = v.pots.Where(x => x && Vector3.Distance(x.to, h.transform.position) < 24).OrderBy(x => x.to.y < .5f ? 99 : Vector3.Distance(x.to, h.transform.position)).First(); for (float w = 0; w < .5f; w += Time.deltaTime) { LookAt(t.to); yield return null; } h.pad = new Pad { act = true }; yield return null; h.pad = default; yield return Wait(.16f); Snap("pot"); yield return Wait(1.1f); } Debug.Log($"BOT POTS {v.Broken} of {v.pots.Length}");
        foreach (var c in v.chests) { h.Place(c.position + c.forward * 1.4f + Vector3.up * .3f, c.eulerAngles.y + 180); yield return Wait(.8f); Snap("chest"); yield return null; h.pad = new Pad { act = true }; yield return null; yield return Wait(1.2f); Snap("open"); yield return Wait(.3f); } Debug.Log($"BOT CHESTS {v.Found} coins {g.coins}");
        Cut(true); side.fieldOfView = 58; foreach (var (name, a, b) in new (string, Vector3, Vector3)[] { ("gorge", new(0, 1.8f, 50), new(0, 4, 100)), ("entry", new(0, 2, 78), new(0, 5, 170)), ("over", new(-60, 40, 80), new(10, 0, 190)), ("race", new(3, 1.8f, 82), new(-6, 2, 100)), ("range", new(-28, 1.8f, 128), new(-28, 1, 145)), ("ranch", new(12, 2.2f, 136), new(32, 2, 150)), ("camp", new(-23, 1.8f, 198), new(-23, 1, 207)), ("oasis", new(16, 2, 198), new(23, 1.5f, 209)), ("back", new(0, 3, 120), new(0, 5, 60)), ("west", new(-40, 3, 170), new(-100, 8, 190)), ("town", new(0, 1.8f, 20), new(0, 3, 60)), ("skyc0", new(0, 2, 0), new(0, 4.5f, 10)), ("skyc1", new(0, 2, 0), new(10, 4.5f, 0)), ("skyc2", new(0, 2, 0), new(0, 4.5f, -10)), ("skyc3", new(0, 2, 0), new(-10, 4.5f, 0)), ("skyg0", new(0, 2, 58), new(0, 4.5f, 68)), ("skyg1", new(0, 2, 58), new(10, 4.5f, 58)), ("skyg2", new(0, 2, 58), new(0, 4.5f, 48)), ("skyg3", new(0, 2, 58), new(-10, 4.5f, 58)), ("skye0", new(0, 2, 84), new(0, 4.5f, 94)), ("skye1", new(0, 2, 84), new(10, 4.5f, 84)), ("skye2", new(0, 2, 84), new(0, 4.5f, 74)), ("skye3", new(0, 2, 84), new(-10, 4.5f, 84)), ("skys0", new(0, 2, -35), new(0, 4.5f, -25)), ("skys1", new(0, 2, -35), new(10, 4.5f, -35)), ("skys2", new(0, 2, -35), new(0, 4.5f, -45)), ("skys3", new(0, 2, -35), new(-10, 4.5f, -35)) }) { side.transform.position = a + Vector3.up * Height(a); side.transform.LookAt(b); yield return new WaitForSeconds(.4f); Snap("place_" + name); yield return null; yield return null; }
        yield return new WaitForSeconds(1); Application.Quit(); float Height(Vector3 p) => Terrain.activeTerrain.SampleHeight(p);
    }
    /// Pictures of places, residents and the hero.
    IEnumerator Tour()
    {
        var g = Game.I; g.NewContract(0); yield return new WaitForSeconds(1); g.Next(); yield return new WaitForSeconds(6); g.hero.enabled = false; g.hero.target = null; var c = Own();
        (string, Vector3, Vector3)[] v = { ("street_s", new(0, 1.8f, -34), new(0, 2.2f, 10)), ("street_n", new(1, 1.8f, 34), new(0, 2.2f, -10)), ("top", new(30, 26, -50), new(0, 0, 4)), ("saloon", new(4, 1.7f, -5), new(-8, 2.6f, 1)), ("well", new(5, 2, 1), new(0, .8f, 7)), ("board", new(0, 1.7f, -26), new(-5, 1.4f, -24)), ("lane", new(-24, 2, -36), new(-20, 1.5f, 6)), ("gate", new(0, 1.8f, 28), new(0, 3, 50)), ("cage", new(0, 1.8f, -34), new(-6, 1, -39)), ("smith", new(1, 1.8f, -20), new(9, 2, -14)) };
        c.fieldOfView = 58; foreach (var (name, a, b) in v) { c.transform.position = a; c.transform.LookAt(b); yield return new WaitForSeconds(.4f); Snap(name); yield return null; yield return null; }
        c.fieldOfView = 32; foreach (var f in g.folk) { var t = f.transform; f.StopAllCoroutines(); f.agent.isStopped = true; f.enabled = false; c.transform.position = t.position + t.forward * 2.1f + t.right * .5f + Vector3.up * 1.6f; c.transform.LookAt(t.position + Vector3.up * 1.38f); yield return new WaitForSeconds(.2f); Snap("who_" + f.name); yield return null; yield return null; }
        var ht = g.hero.transform; c.transform.position = ht.position + ht.forward * 1.3f + ht.right * .3f + Vector3.up * 1.65f; c.transform.LookAt(ht.position + Vector3.up * 1.53f); yield return new WaitForSeconds(.2f); Snap("hero"); yield return new WaitForSeconds(.3f); c.transform.position = ht.position + ht.forward * 3.4f + ht.right * 1 + Vector3.up * 1.3f; c.transform.LookAt(ht.position + Vector3.up * .92f); yield return new WaitForSeconds(.2f); Snap("hero_full"); yield return new WaitForSeconds(1);
        Debug.Log($"BOT TOUR fps {1 / Time.smoothDeltaTime:0}"); Application.Quit();
    }
    /// Watches all residents for 4 minutes of life and reports anybody who squats for no reason, floats, is stuck or stands in another.
    IEnumerator Guard()
    {
        var g = Game.I; g.NewContract(2); yield return new WaitForSeconds(1); g.Next(); g.hero.Place(new Vector3(0, .1f, -39), 0); var c = Own(); c.fieldOfView = 40; Time.timeScale = 2; var said = new System.Collections.Generic.Dictionary<string, float>(); var at = new Vector3[g.folk.Length]; var still = new float[g.folk.Length]; var bad = new float[g.folk.Length];
        bool Tell(string key, string text) { if (said.TryGetValue(key, out var t) && Time.time - t < 25) return false; said[key] = Time.time; Debug.Log("BOT SEES " + text); return true; }
        for (float end = Time.time + 240; Time.time < end;)
        {
            yield return null; for (int i = 0; i < g.folk.Length; i++)
            {
                var f = g.folk[i]; var b = (RealBody)f.body; var p = f.transform.position; string what = null; float hip = b.anim.GetBoneTransform(HumanBodyBones.Hips).position.y - p.y, foot = Mathf.Min(b.anim.GetBoneTransform(HumanBodyBones.LeftFoot).position.y, b.anim.GetBoneTransform(HumanBodyBones.RightFoot).position.y) - p.y;
                if (hip < .78f && b.now != "Fix") what = $"low hips {hip:0.00}"; if (foot is > .2f or < -.03f) what = $"foot at {foot:0.00}"; if (Physics.SphereCast(p + Vector3.up, .12f, Vector3.down, out var hit, 3, 1) && Mathf.Abs(hit.point.y - p.y) > .09f) what = $"{p.y - hit.point.y:0.00} above ground";
                if ((p - at[i]).sqrMagnitude > .04f) { at[i] = p; still[i] = Time.time; } else if (Time.time - still[i] > 22) what = "stuck"; for (int j = 0; j < i; j++) if (Vector3.Distance(p, g.folk[j].transform.position) < .42f) what = "inside " + g.folk[j].name;
                bad[i] = what == null ? 0 : bad[i] + Time.deltaTime; if (bad[i] > .4f && Tell(f.name + (what.Contains("above") ? "above" : what.Split(' ')[0]), $"{f.name} {what} act '{b.now}' clip {string.Join("+", System.Linq.Enumerable.Select(b.anim.GetCurrentAnimatorClipInfo(0), x => x.clip.name))} speed {f.agent.velocity.magnitude:0.0} at {p}"))
                { c.transform.position = p + f.transform.right * 2.4f + f.transform.forward * 1.6f + Vector3.up * 1.4f; c.transform.LookAt(p + Vector3.up * .9f); yield return new WaitForEndOfFrame(); Snap("see_" + f.name + "_" + (what.Contains("above") ? "above" : what.Split(' ')[0])); yield return null; }
            }
        }
        Application.Quit();
    }
    /// Every pose of one resident, then the robot without its mask.
    IEnumerator Poses()
    {
        var g = Game.I; g.NewContract(0); yield return new WaitForSeconds(1); g.Next(); var c = Own(); c.fieldOfView = 34; foreach (var u in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None)) u.rootVisualElement.style.display = UnityEngine.UIElements.DisplayStyle.None;
        foreach (var x in g.folk) { x.StopAllCoroutines(); x.enabled = false; x.agent.enabled = false; x.transform.position = new Vector3(60, 0, 0); } var f = g.folk[1]; f.transform.SetPositionAndRotation(new Vector3(0, 0, -20), Quaternion.Euler(0, 200, 0)); c.transform.position = new Vector3(.8f, 1.3f, -24); c.transform.LookAt(new Vector3(0, .95f, -20));
        f.body.Freeze(false); f.body.limp = false; foreach (var a in RealBody.Acts.Keys) { f.body.Act(""); yield return new WaitForSeconds(.5f); f.body.Act(a); yield return new WaitForSeconds(Mathf.Min(1.2f, RealBody.Acts[a].time * .5f)); Snap("act_" + a); yield return null; if (RealBody.Acts[a].time > 90) for (int i = 2; i < 5; i++) { yield return new WaitForSeconds(1.7f); Snap($"act_{a}{i}"); yield return null; } }
        f.body.Act(""); f.body.Reveal(true); c.fieldOfView = 12; c.transform.LookAt(new Vector3(0, 1.6f, -20)); yield return new WaitForSeconds(.8f); Snap("act_zrobot"); yield return new WaitForSeconds(.5f); Application.Quit();
    }
    /// Frame strips of the hero and one resident moving, to judge the animation; prints how far planted feet slide.
    IEnumerator Moves()
    {
        var g = Game.I; g.NewContract(0); yield return new WaitForSeconds(1); g.Next(); foreach (var x in g.folk) { x.StopAllCoroutines(); x.enabled = false; x.agent.enabled = false; x.transform.position = new Vector3(60, 0, 0); } yield return null; var h = g.hero; var c = Own(); c.fieldOfView = 34; var an = h.body.GetComponentInChildren<Animator>(); Time.captureFramerate = 60; /* the same film on a slow computer: 1/60 s a frame whatever it costs */ string view = ""; foreach (var u in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None)) u.rootVisualElement.style.display = UnityEngine.UIElements.DisplayStyle.None;
        foreach (var (name, move, run, act, secs) in new (string, float, bool, string, float)[] { ("walk", 1, false, "", 2f), ("front", 1, false, "", 2f), ("run", 1, true, "", 2f), ("roll", 1, true, "Roll", .9f), ("shoot", 1, false, "Shoot", .6f), ("scan", 0, false, "Scan", .9f), ("hit", 0, false, "Hit", .85f), ("stop", 0, false, "", 1f), ("limp", 1, false, "", 2f) })
        {
            view = name; h.body.limp = name == "limp"; h.Place(new Vector3(1, .1f, -22), 0); h.pad = default; h.stamina = 1; for (float t = 0; t < 1.2f; t += Time.deltaTime) { h.pad = new Pad { move = new Vector2(0, move), run = run }; Film(); yield return null; }
            if (act == "Roll") h.pad.roll = true; else if (act != "") h.body.Act(act); float slide = 0; var ahead = new System.Collections.Generic.List<float>(); int k = 0, s = 0; float next = 0; Vector3 lf = default, rf = default; float low = 9;
            for (float t = 0; t < secs; t += Time.deltaTime)
            {
                Film(); if (t >= next && s < 8) { next += .13f; s++; Snap($"{name}{s}"); } yield return null; h.pad = new Pad { move = new Vector2(0, move), run = run };
                foreach (var (b, left) in new[] { (HumanBodyBones.LeftToes, true), (HumanBodyBones.RightToes, false) }) { var p = an.GetBoneTransform(b).position; var o = left ? lf : rf; float up = p.y - h.transform.position.y; low = Mathf.Min(low, up); if (o != default && up < low + .015f && t > .3f) { slide += new Vector2(p.x - o.x, p.z - o.z).magnitude / Time.deltaTime; ahead.Add(Vector3.Dot(p - o, h.transform.forward) / Time.deltaTime); k++; } if (left) lf = p; else rf = p; }
            }
            float Knee(HumanBodyBones u, HumanBodyBones l, HumanBodyBones f) => 180 - Vector3.Angle(an.GetBoneTransform(u).position - an.GetBoneTransform(l).position, an.GetBoneTransform(f).position - an.GetBoneTransform(l).position);
            Debug.Log($"BOT KNEES {name} left bent {Knee(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot):0} right {Knee(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot):0} hips {an.GetBoneTransform(HumanBodyBones.Hips).position.y - h.transform.position.y:0.000} scale {an.humanScale:0.000}");
            Debug.Log($"BOT MOVE {name} speed {h.Velocity.magnitude:0.0} foot slide {(k > 0 ? slide / k : 0):0.00} m/s, forward {(k > 0 ? ahead.OrderBy(a => a).ElementAt(k / 2) : 0):0.00} in {k} samples");
        }
        foreach (var who in new[] { "Vera", "Anna", "Boris" }) foreach (var speed in new[] { 1.1f, 4.2f })
        {   // the same for residents: their clothes move only in the running game
            var f = g.folk.First(x => x.name == who); f.enabled = false; f.agent.enabled = false; f.body.limp = false; f.body.Act(""); h.Place(new Vector3(40, .1f, 0), 0); f.transform.SetPositionAndRotation(new Vector3(1, 0, -24), Quaternion.identity); float next = 1, t = 0; int s = 0;
            while (s < 6) { t += Time.deltaTime; f.body.Move(speed); f.transform.position += Vector3.forward * speed * Time.deltaTime; if (f.transform.position.z > 20) f.transform.position = new Vector3(1, 0, -24); var p = f.transform.position; c.transform.position = p + new Vector3(-2.8f, 1.1f, s < 3 ? -2.8f : 1.2f); c.transform.LookAt(p + Vector3.up * .85f); if (t > next) { next += .17f; s++; Snap($"folk_{who}_{(speed > 2 ? "run" : "go")}{s}"); } yield return null; }
            f.body.Move(0); if (speed > 2)
            {   // caught: on hands and knees, the hardest pose for a skirt
                f.transform.position = new Vector3(1, 0, -20); f.body.Act("Down"); for (t = 0; t < 2; t += Time.deltaTime) { f.body.Move(0); yield return null; }
                for (s = 0; s < 3; s++) { var p = f.transform.position; c.transform.position = p + Quaternion.Euler(0, s * 120 - 70, 0) * new Vector3(0, 1.4f, 3.2f); c.transform.LookAt(p + Vector3.up * .5f); yield return null; Snap($"folk_{who}_down{s}"); yield return null; }
                f.body.Act("");
            }
            f.transform.position = new Vector3(60, 0, 0);
        }
        Application.Quit(); void Film() { var p = h.transform.position; c.transform.position = p + (view == "front" ? new Vector3(.4f, 1.2f, 3.9f) : new Vector3(-3.9f, 1.1f, .5f)); c.transform.LookAt(p + Vector3.up * .85f); }
    }
}
