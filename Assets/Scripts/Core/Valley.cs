using System.Linq; using UnityEngine;

/// What there is to do behind the gate: a horse race past the flags, clay pots to shoot, hidden chests.
[DefaultExecutionOrder(-5)]
public class Valley : MonoBehaviour
{
    public static Valley I; public Transform[] flags, chests, places, fires; public string[] names; public JoltProp[] pots; public const float Gold = 75;
    [System.NonSerialized] public int next = -1; [System.NonSerialized] public float clock, best; bool[] open; Vector3[] stood; bool[] fell; Transform[] lids; bool away = true, won; float settle = 3;
    public int Found => open.Count(x => x); public int Broken => fell.Count(x => x); public bool Racing => next >= 0;
    public string Line => Racing ? $"Скачки: {clock:0.0} с, флаг {(next == 0 ? flags.Length : next)} из {flags.Length}" : $"Сундуки {Found}/{chests.Length}   Горшки {Broken}/{pots.Length}   Скачки {(best > 0 ? $"{best:0.0} с" : "нет")}";
    void Awake() { I = this; open = new bool[chests.Length]; fell = new bool[pots.Length]; lids = chests.Select(c => c.GetComponentsInChildren<Transform>().First(t => t.name == "Lid")).ToArray(); }
    void Start() { foreach (var f in fires) Show.I.Fire(f.position); }
    static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); }
    void Pay(Vector3 at, int coins, string text) { Game.I.coins += coins; Show.I.Prize(at); Show.I.Say(text); }
    public int Near(Vector3 p) { for (int i = 0; i < chests.Length; i++) if (!open[i] && Flat(p, chests[i].position) < 2) return i; return -1; }
    public bool Open(Vector3 p)
    {
        int i = Near(p); if (i < 0) return false; open[i] = true; StartCoroutine(Lift()); Pay(chests[i].position + Vector3.up * .5f, 250, $"Тайник найден: плюс 250 монет. Осталось: {chests.Length - Found}."); Show.I.Voice(Game.I.hero.transform, "Hero", "got", .6f); return true;
        System.Collections.IEnumerator Lift() { var rest = lids[i].rotation; for (float t = 0; t < 1; t += Time.deltaTime * 1.6f) { lids[i].rotation = Quaternion.AngleAxis(-105 * Mathf.SmoothStep(0, 1, t), chests[i].right) * rest; yield return null; } }
    }
    /// The pot nearest to the line of sight, so that the arrows are enough to aim.
    public JoltProp Pot(Vector3 from, float yaw)
    {
        JoltProp hit = null; float top = 9; for (int i = 0; i < pots.Length; i++) { if (fell[i]) continue; var v = pots[i].to - from; v.y = 0; float a = Vector3.Angle(Quaternion.Euler(0, yaw, 0) * Vector3.forward, v); if (v.magnitude < 24 && a < top) { top = a; hit = pots[i]; } } return hit;
    }
    void Update()
    {
        var g = Game.I; if (g.paused || g.phase is not (Phase.Watch or Phase.Chase)) return; var h = g.hero; var p = h.transform.position;
        if (settle > 0) { if ((settle -= Time.deltaTime) <= 0) stood = pots.Select(x => x.to).ToArray(); return; }
        for (int i = 0; i < pots.Length; i++) if (!fell[i] && Vector3.Distance(pots[i].to, stood[i]) > .3f) { fell[i] = true; bool all = Broken == pots.Length; Pay(pots[i].to, all ? 220 : 20, all ? "Все горшки сбиты! Плюс 220 монет." : $"Попал! Плюс 20 монет. Горшков осталось: {pots.Length - Broken}."); }
        if (!Racing) { float d = Flat(p, flags[0].position); if (d > 14) away = true; if (h.mount && away && d < 7) { away = false; next = 1; clock = 0; Show.I.Flag(p); Show.I.Say($"Скачки! Проскачи мимо всех флагов за {Gold:0} секунд."); } return; }
        clock += Time.deltaTime; if (!h.mount || clock > 240) { next = -1; Show.I.Say("Скачки прерваны. Начни снова у первого флага."); return; }
        if (Flat(p, flags[next].position) > 8) return; Show.I.Flag(p);
        if (next == 0) { next = -1; bool gold = clock <= Gold; if (best == 0 || clock < best) best = clock; int pay = gold && !won ? 400 : 50; won |= gold; Pay(p + Vector3.up * 2, pay, $"Финиш: {clock:0.0} с. {(gold ? "Отличный заезд!" : $"Нужно быстрее {Gold:0} с.")} Плюс {pay} монет."); } else next = (next + 1) % flags.Length;
    }
}
