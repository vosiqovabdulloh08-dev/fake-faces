using System; using System.Collections.Generic; using System.Linq; using UnityEngine; using UnityEngine.SceneManagement; using UnityEngine.InputSystem;

public enum Phase { Title, Poster, Watch, Chase, Caught, Won, Lost }
[Flags] public enum Sign { None = 0, Limp = 1, Spark = 2, Twitch = 4, Eyes = 8, Water = 16, Freeze = 32, Oil = 64 }

/// The rules: contracts, money, mistakes, who is the robot. Both versions of the game share this file.
public class Game : MonoBehaviour
{
    public static Game I; static bool skipTitle;
    public Hero hero; public Folk[] folk; public Spot[] spots; public Transform gate, cage, start; public GameObject barrel;
    [NonSerialized] public Phase phase = Phase.Title; [NonSerialized] public bool paused;
    [NonSerialized] public int contract, coins, mistakes, faces; [NonSerialized] public float escape, played; [NonSerialized] public Sign[] wanted = new Sign[0]; [NonSerialized] public Folk robot;
    public const int Mistakes = 3;
    public static readonly int[] Reward = { 500, 800, 1500 };
    static readonly float[] Speed = { 3.95f, 4.15f, 4.35f }, Time2Run = { 95, 90, 90 };
    static readonly int[] Hits = { 3, 4, 5 };
    public static readonly string[] Alias = { "Жестянщик", "Кукольник", "Тысяча Лиц" };
    public static readonly Dictionary<Sign, string> Text = new() { [Sign.Limp] = "Хромает", [Sign.Spark] = "Искрит рука", [Sign.Twitch] = "Дёргается голова", [Sign.Eyes] = "Вспыхивают глаза", [Sign.Water] = "Пятится от колодца", [Sign.Freeze] = "Замирает на ходу", [Sign.Oil] = "Капает маслом" };
    public string Goal => phase switch { Phase.Watch => "Найди жителя со всеми тремя приметами, подойди и нажми 1", Phase.Chase => robot && robot.Stunned ? "Он оглушён! Подбеги вплотную и нажми 1" : robot && robot.armor > 1 ? $"Догоняй и стреляй: 1. Осталось попаданий: {robot.armor}" : "Ещё одно попадание: 1", Phase.Caught => "Беглец пойман живым", _ => "" };
    bool chased; float timer, posted, hidden;

    void Awake() { I = this; Time.timeScale = 1; AudioListener.pause = false; AudioListener.volume = .6f; }   // the sum of shot, hit and music measured +3 dB, over the ceiling
    void Start() { foreach (var f in folk) f.Begin(); if (skipTitle) NewContract(0); skipTitle = false; Pointer(); }
    void Pointer() { bool free = phase is Phase.Title or Phase.Won or Phase.Lost || paused; Cursor.lockState = free || Bot.On ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = free; }
    void Update()
    {
        var k = Keyboard.current;
        if (k != null && !Bot.On)
        {
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.digit1Key.wasPressedThisFrame || k.eKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) Next();
            if (k.escapeKey.wasPressedThisFrame) Pause(!paused);
            if (k.rKey.wasPressedThisFrame && (phase is Phase.Won or Phase.Lost || paused)) Restart();
        }
        if (phase is Phase.Watch or Phase.Chase) played += Time.deltaTime;
        if (phase == Phase.Chase && !robot.Stunned)
        {
            float was = escape; escape -= Time.deltaTime; if (was > 0 && escape <= 0) Show.I.Say("Он рвётся к воротам! Останови его!");
            if (escape < 0 && Vector3.Distance(robot.transform.position, gate.position) < 3) { Escaped(); return; }
        }
        if (phase == Phase.Chase && contract == 2 && faces < 2) Faces();
        if (phase == Phase.Caught && (timer -= Time.deltaTime) < 0) { if (contract == 2) End(true); else NewContract(contract + 1); }
    }
    public void Next()
    {
        if (paused) return; if (phase == Phase.Title) NewContract(0);
        else if (phase == Phase.Poster && Time.unscaledTime - posted > .4f) { Set(Phase.Watch); Show.I.Say(contract == 0 ? "Наблюдай: у робота все три приметы. Не спеши: за воротами скачки, тир и сундуки." : "Наблюдай. Одной приметы мало: у робота все три."); }
    }
    void Set(Phase p) { phase = p; Pointer(); Show.I.Phase(p); }
    public void Pause(bool on) { if (phase is Phase.Title or Phase.Won or Phase.Lost) return; paused = on; Time.timeScale = on ? 0 : 1; AudioListener.pause = on; Pointer(); Show.I.Phase(phase); }
    public void Restart(bool toTitle = false) { skipTitle = !toTitle; Time.timeScale = 1; SceneManager.LoadScene(SceneManager.GetActiveScene().name); }
    public void NewContract(int n) { contract = n; faces = 0; chased = false; posted = Time.unscaledTime; hero.Place(start.position, start.eulerAngles.y); Deal(robot); Set(Phase.Poster); }
    /// Shuffles signs: the robot has all three, people have at most two of them.
    void Deal(Folk last)
    {
        wanted = Enum.GetValues(typeof(Sign)).Cast<Sign>().Where(s => s != Sign.None).OrderBy(_ => UnityEngine.Random.value).Take(3).ToArray();
        var mix = folk.OrderBy(_ => UnityEngine.Random.value).ToList(); robot = mix.First(f => f != last); mix.Remove(robot); robot.Reset(wanted[0] | wanted[1] | wanted[2], true);
        int twos = contract == 0 ? 0 : 2 + contract;
        for (int i = 0; i < mix.Count; i++) { var w = wanted.OrderBy(_ => UnityEngine.Random.value).ToArray(); mix[i].Reset(i < twos ? w[0] | w[1] : i < 6 ? w[0] : Sign.None, false); }
    }
    public void Accuse(Folk f)
    {
        if (phase != Phase.Watch || f.angry > 0) return; if (f.robot) { StartChase(); return; }
        mistakes++; coins = Mathf.Max(0, coins - 200); f.Offend(); Show.I.Wrong(f); Show.I.Voice(f.transform, f.name, "angry"); Show.I.Voice(hero.transform, "Hero", "sorry", 2.6f); Show.I.Say($"{f.title}: живой человек! Минус 200 монет."); if (mistakes >= Mistakes) End(false);
    }
    public void StartChase()
    {
        if (phase != Phase.Watch) return; if (!chased) escape = Time2Run[contract]; chased = true; robot.Flee(Speed[contract], Mathf.Max(1, Hits[contract] - faces)); hero.stamina = 1; if (Vector3.Distance(hero.transform.position, robot.transform.position) < 4) hero.Stumble(.3f);   // the burst throws the hunter back
        Set(Phase.Chase); Show.I.Reveal(robot); Show.I.Say("Маска сброшена! Он бежит!"); Show.I.Voice(robot.transform, "Robot", "reveal", .5f); Show.I.Voice(hero.transform, "Hero", "shout", 2.6f); Nearest(robot.transform.position, 25, "scared", 1.2f);
    }
    public void Caught()
    {
        coins += Reward[contract]; timer = 5; Set(Phase.Caught); Show.I.Captured(robot); Show.I.Voice(hero.transform, "Hero", "got"); Nearest(robot.transform.position, 14, "thanks", 2.4f); Show.I.Say($"«{Alias[contract]}» пойман. Плюс {Reward[contract]} монет.");
        var b = Instantiate(robot.body, cage.position + new Vector3(0, 0, contract * .9f - .9f), cage.rotation); b.name = "В клетке"; b.limp = false; b.twitch = 0; b.Reveal(true); b.Act("");
    }
    /// The closest resident says something about what just happened.
    void Nearest(Vector3 p, float range, string kind, float wait) { var f = folk.Where(x => x != robot && Vector3.Distance(x.transform.position, p) < range).OrderBy(x => Vector3.Distance(x.transform.position, p)).FirstOrDefault(); if (f) Show.I.Voice(f.transform, f.name, kind, wait); }
    void Escaped()
    {
        mistakes++; coins = Mathf.Max(0, coins - 300); Show.I.Say("Беглец ушёл через ворота. Минус 300 монет."); if (mistakes >= Mistakes) End(false); else NewContract(contract);
    }
    /// The last robot takes another face when nobody sees it.
    void Faces()
    {
        bool seen = hero.Sees(robot.body.Head.position) || Vector3.Distance(hero.transform.position, robot.transform.position) < 9; hidden = seen || robot.Stunned ? 0 : hidden + Time.deltaTime; if (hidden < 2.5f) return; hidden = 0;
        var next = folk.Where(f => f != robot && !hero.Sees(f.body.Head.position)).OrderBy(f => Vector3.Distance(f.transform.position, robot.transform.position)).FirstOrDefault(); if (!next) return;
        faces++; var s = robot.signs; robot.Reset(wanted[UnityEngine.Random.Range(0, 3)], false); robot = next; robot.Reset(s, true, false); Set(Phase.Watch); Show.I.Faces(); Show.I.Say("Он сменил лицо! Ищи снова: приметы те же.");
    }
    void End(bool won) { Set(won ? Phase.Won : Phase.Lost); Show.I.End(won); }
}

/// A place where residents do something.
[Serializable] public class Spot { public Vector3 pos; public float face; public string act; public bool water; [NonSerialized] public Folk taken; }

/// Everything the player sees and hears about an event. Each version draws it in its own way.
public abstract class Show : MonoBehaviour
{
    public static Show I; protected virtual void Awake() => I = this;
    public virtual void Phase(Phase p) { } public virtual void Say(string s) { } public virtual void Step(Vector3 p, bool run, bool hero) { } public virtual void Spark(Vector3 p) { } public virtual void Oil(Vector3 p) { } public virtual void Eyes(Transform head) { }
    public virtual void Scan(Folk f, bool found) { } public virtual void Wrong(Folk f) { } public virtual void Reveal(Folk f) { } public virtual void Shot(Vector3 from, Vector3 to, bool hit) { } public virtual void Voice(Transform at, string who, string kind, float wait = 0) { } public virtual void Clang(Vector3 p) { } public virtual void Hoof(Vector3 p, bool run) { } public virtual void Neigh(Vector3 p) { }
    public virtual void Throw(Vector3 p) { } public virtual void Prize(Vector3 p) { } public virtual void Flag(Vector3 p) { } public virtual void Fire(Vector3 p) { } public virtual void Crash(Vector3 p, bool hero) { } public virtual void Roll(Vector3 p) { } public virtual void Captured(Folk f) { } public virtual void Faces() { } public virtual void End(bool won) { } public virtual void Mark(Folk f) { }
}
