using System.Collections.Generic; using System.Linq; using UnityEngine; using UnityEngine.UIElements;

/// Screens and the in-game interface of the crafted version (UI Toolkit, Assets/UI).
public class Hud : MonoBehaviour
{
    public UIDocument doc; public CraftedShow show; VisualElement root, hud, title, poster, pause, end, fade, say, tags, robotTag; readonly Dictionary<Folk, VisualElement> marks = new(); float sayT, fadeA = 1, shownCoins; Camera cam; VisualElement[] places; VisualElement mine, flag;
    T Q<T>(string n) where T : VisualElement => root.Q<T>(n); static void Vis(VisualElement e, bool on) => e.EnableInClassList("hidden", !on);
    void OnEnable()
    {
        root = doc.rootVisualElement; hud = Q<VisualElement>("hud"); title = Q<VisualElement>("title"); poster = Q<VisualElement>("poster"); pause = Q<VisualElement>("pause"); end = Q<VisualElement>("end"); fade = Q<VisualElement>("fade"); say = Q<VisualElement>("say"); tags = Q<VisualElement>("tags"); robotTag = Tag(""); Vis(robotTag, false); mine = Tag(""); flag = Tag(""); flag.AddToClassList("mine"); Vis(mine, false); Vis(flag, false);
        void Click(string n, System.Action a) => Q<Button>(n).clicked += () => { show.Click(); a(); };
        Click("play", () => Game.I.Next()); Click("quit0", Application.Quit); Click("quit1", Application.Quit); Click("resume", () => Game.I.Pause(false)); Click("again0", () => Game.I.Restart()); Click("again1", () => Game.I.Restart()); Click("toTitle", () => Game.I.Restart(true));
        void Bind(string n, string key, float def, System.Action<float> set) { var s = Q<Slider>(n); s.value = PlayerPrefs.GetFloat(key, def); set(s.value); s.RegisterValueChangedCallback(e => { PlayerPrefs.SetFloat(key, e.newValue); set(e.newValue); }); }
        Bind("music", "music", .7f, v => show.music = v * v); Bind("sound", "sound", .85f, v => show.sound = v * v); Bind("mouse", "mouse", 1, v => Hero.sens = v); Bind("shake", "shake", 1, v => show.shake = v);
    }
    VisualElement Tag(string text) { var t = new VisualElement { pickingMode = PickingMode.Ignore }; t.AddToClassList("tag"); var d = new VisualElement(); d.AddToClassList("diamond"); t.Add(d); var l = new Label(text); l.AddToClassList("shadow"); t.Add(l); tags.Add(t); return t; }
    public void Mark(Folk f) { if (marks.Remove(f, out var e)) e.RemoveFromHierarchy(); if (!f.marked) return; e = Tag(f.title); e.AddToClassList("mine"); marks[f] = e; }
    public void Say(string s) { Q<Label>("sayText").text = s; sayT = 4; }
    public void Screen(Phase p)
    {
        var g = Game.I; Vis(title, p == Phase.Title); Vis(poster, p == Phase.Poster); Vis(pause, g.paused); Vis(end, p is Phase.Won or Phase.Lost); Vis(hud, p is Phase.Watch or Phase.Chase or Phase.Caught);
        if (p == Phase.Poster)
        {
            fadeA = 1; Q<Label>("alias").text = $"«{Game.Alias[g.contract]}»"; Q<Label>("reward").text = $"{Game.Reward[g.contract]} монет"; Q<Label>("cardHead").text = $"Контракт {g.contract + 1} из 3"; for (int i = 0; i < 3; i++) { Q<Label>("p" + i).text = Game.Text[g.wanted[i]]; Q<Label>("s" + i).text = "•  " + Game.Text[g.wanted[i]]; }
        }
        if (p is Phase.Won or Phase.Lost) { Q<Label>("endHead").text = p == Phase.Won ? "Город чист" : "Значок отобрали"; Q<Label>("stats").text = (p == Phase.Won ? "Все трое пойманы живыми.\n" : "Город больше тебе не верит.\n") + $"Монеты: {g.coins}  •  Ошибки: {g.mistakes}  •  Время: {(int)g.played / 60}:{(int)g.played % 60:00}"; Q<Button>("again1").Focus(); }
        if (p == Phase.Title) Q<Button>("play").Focus(); if (g.paused) Q<Button>("resume").Focus();
    }
    void Place(VisualElement e, Vector3 p, bool clamp)
    {
        var v = cam.WorldToViewportPoint(p); if (v.z < 0) { v.x = 1 - v.x; v.y = v.x > .5f ? .5f : .5f; v.x = v.x > .5f ? 1 : 0; if (!clamp) { Vis(e, false); return; } } if (clamp) { v.x = Mathf.Clamp(v.x, .05f, .95f); v.y = Mathf.Clamp(v.y, .16f, .84f); }
        Vis(e, true); e.style.left = Length.Percent(v.x * 100); e.style.top = Length.Percent((1 - v.y) * 100);
    }
    static void Tool(VisualElement t, float wait, float full) { t.EnableInClassList("ready", wait <= 0); t.Q(className: "fill").style.width = Length.Percent(100 * (1 - Mathf.Clamp01(wait / full))); }
    void LateUpdate()
    {
        var g = Game.I; var h = g.hero; cam = h.cam; float dt = Time.unscaledDeltaTime; fadeA = Mathf.MoveTowards(fadeA, 0, dt * 2.2f); fade.style.opacity = fadeA; sayT -= dt; say.EnableInClassList("off", sayT <= 0);
        float a = .75f + .25f * Mathf.Sin(Time.unscaledTime * 3.9f); Q<Label>("posterGo").style.opacity = a;
        bool play = g.phase is Phase.Watch or Phase.Chase or Phase.Caught && !g.paused; Vis(tags, play); if (!play) return;
        shownCoins = Mathf.MoveTowards(shownCoins, g.coins, dt * 900); Q<Label>("coins").text = $"{Mathf.RoundToInt(shownCoins)} монет"; for (int i = 0; i < 3; i++) Q<VisualElement>("b" + i).EnableInClassList("lost", 3 - i <= g.mistakes);
        Q<Label>("goal").text = g.Goal; bool chase = g.phase == Phase.Chase; Vis(Q<VisualElement>("escape"), chase);
        if (chase) { var bar = Q<VisualElement>("escapeBar"); bar.style.width = Length.Percent(Mathf.Clamp01(g.escape / 95) * 100); bar.EnableInClassList("hurry", g.escape < 25); Q<Label>("escapeText").text = g.escape > 0 ? $"Уйдёт к воротам через {Mathf.CeilToInt(g.escape)} с" : "Бежит к воротам!"; }
        Vis(robotTag, chase); if (chase) { robotTag.Q<Label>().text = $"{Vector3.Distance(h.transform.position, g.robot.transform.position):0} м"; Place(robotTag, g.robot.transform.position + Vector3.up * 2.15f, true); } foreach (var (f, e) in marks) Place(e, f.transform.position + Vector3.up * 2.15f, false);
        var s = Q<VisualElement>("staminaBar"); s.style.width = Length.Percent(h.stamina * 100); s.EnableInClassList("tired", h.tired); var cross = Q<VisualElement>("cross"); cross.EnableInClassList("on", h.target); if (h.target) Place(cross, h.target.transform.position + Vector3.up * 1.25f, false); else Vis(cross, false); Vis(Q<VisualElement>("who"), h.target);
        if (h.target) { float d = Vector3.Distance(h.transform.position, h.target.transform.position); Q<Label>("whoName").text = g.phase == Phase.Watch ? $"{h.target.title}, {d:0} м" : h.target.Stunned ? "Оглушён!" : ""; Vis(Q<VisualElement>("whoKeys"), g.phase == Phase.Watch); Q<Label>("whoAccuse").text = d < 3.2f ? "1  обвинить" : "1  подойди ближе"; }
        var y = Valley.I; var at = h.transform.position; bool out_ = at.z > 40; places ??= y.names.Select(Tag).ToArray(); Vis(Q<Label>("valley"), out_ || y.Racing); Q<Label>("valley").text = y.Line;
        for (int i = 0; i < places.Length; i++) { float d = Vector3.Distance(at, y.places[i].position); if (!out_ || y.Racing || d < 16) { Vis(places[i], false); continue; } places[i].Q<Label>().text = $"{y.names[i]}, {d:0} м"; Place(places[i], y.places[i].position + Vector3.up * (3.2f + d * .035f * (i % 3)), false); }
        if (y.Racing) { flag.Q<Label>().text = $"{Vector3.Distance(at, y.flags[y.next].position):0} м"; Place(flag, y.flags[y.next].position + Vector3.up * 3.5f, true); } else Vis(flag, false);
        if (!h.mount && h.last && Vector3.Distance(at, h.last.transform.position) > 7) { mine.Q<Label>().text = $"Лошадь, {Vector3.Distance(at, h.last.transform.position):0} м"; Place(mine, h.last.transform.position + Vector3.up * 2.6f, out_); } else Vis(mine, false);
        string hint = h.mount ? h.go < .4f ? "2  слезть     Вверх  шаг     Shift + Вверх  рысь и галоп" : "" : h.beside ? "2  сесть на лошадь" : y.Near(at) >= 0 ? "1  открыть сундук" : ""; Q<Label>("hint").text = hint; Vis(Q<Label>("hint"), hint != "" && !h.target);
        Vis(Q<VisualElement>("tScan"), !chase); bool near = h.target && Vector3.Distance(h.transform.position, h.target.transform.position) < Hero.Near; Q<Label>("actText").text = !chase ? "Обвинить" : g.robot.Stunned ? "Арест" : "Выстрел"; Tool(Q<VisualElement>("tScan"), h.scanWait, Hero.ScanTime); Tool(Q<VisualElement>("tAct"), chase ? h.shotWait : near ? 0 : 1, chase ? Hero.ShotTime : 1);
    }
}
