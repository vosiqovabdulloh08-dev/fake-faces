using UnityEngine; using UnityEngine.InputSystem;

public struct Pad { public Vector2 move, look; public bool run, roll, act, scan, mark, ride; }

/// The hunter: movement, camera that follows by itself, scanner and revolver. One key (1) accuses, shoots or arrests, whichever fits the moment.
[DefaultExecutionOrder(-10)]   // reads the keys before Game, so the press that closes a poster is not also a shot
public class Hero : MonoBehaviour
{
    public CharacterController cc; public Body body; public Camera cam; public Transform muzzle, gun, hip, palm; public LayerMask solid = 1; const int Block = 1 | 1 << Props; public const int Props = 6;   // Props: loose things, solid for the hero and the camera
    [System.NonSerialized] public float stamina = 1, scanWait, shotWait, shake, yaw, pitch = 8, kick; [System.NonSerialized] public bool tired; [System.NonSerialized] public Folk target; [System.NonSerialized] public Pad pad;
    [System.NonSerialized] public Horse mount, beside, last; [System.NonSerialized] public float go; float climb, tilt, steer, lean; bool leaving, seated; public const float Gallop = 8;
    public const float ScanTime = 16, ShotTime = 1.3f, Near = 3.2f, Reach = 2.6f; public static float sens = 1; public bool Rolling => roll > 0; public Vector3 Velocity { get; private set; }
    float around, roll, stumble, face, gravity, dist = 2.7f, noise, rollAsk, actAsk, sideways = .51f, both, shotYaw, lift; Renderer[] looks; bool hidden; Vector3 rollDir, camPos, faceAt; bool drawn; float armed;

    public void Place(Vector3 p, float y) { if (mount) Off(p); cc.enabled = false; transform.SetPositionAndRotation(p, Quaternion.Euler(0, y, 0)); cc.enabled = true; yaw = y; pitch = 6; stamina = 1; tired = false; scanWait = shotWait = around = roll = stumble = 0; Velocity = Vector3.zero; body.Act(""); Draw(false); }
    Pad Read()
    {
        var p = new Pad(); var k = Keyboard.current; var m = Mouse.current; if (k == null) return p;
        float Axis(bool a, bool b) => (a ? 1 : 0) - (b ? 1 : 0); p.move = new Vector2(Axis(k.rightArrowKey.isPressed || k.dKey.isPressed, k.leftArrowKey.isPressed || k.aKey.isPressed), Axis(k.upArrowKey.isPressed || k.wKey.isPressed, k.downArrowKey.isPressed || k.sKey.isPressed)); p.run = k.shiftKey.isPressed;
        p.roll = k.spaceKey.wasPressedThisFrame; p.act = k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame; p.scan = k.qKey.wasPressedThisFrame; p.mark = k.fKey.wasPressedThisFrame; p.ride = k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame || k.eKey.wasPressedThisFrame; if (m != null) p.look = m.delta.ReadValue() * (.075f * sens);
        if (!mount) p.look.x += p.move.x * (p.run ? 125 : 95) * Time.deltaTime; return p;   // the arrows steer the camera too, so the mouse is not needed
    }
    public bool Sees(Vector3 p) { var v = cam.WorldToViewportPoint(p); return v.z > 0 && v.x > -.05f && v.x < 1.05f && v.y > -.05f && v.y < 1.05f && !Physics.Linecast(cam.transform.position, p, solid, QueryTriggerInteraction.Ignore); }
    Folk Aim(float range, float angle, bool robotOnly)
    {
        Folk best = null; float top = 999; foreach (var f in Game.I.folk)
        {
            var v = f.transform.position - transform.position; float d = v.magnitude; if (robotOnly && !f.fleeing || d > range) continue; v.y = 0; float a = Vector3.Angle(Quaternion.Euler(0, yaw, 0) * Vector3.forward, v), score = a + d * 1.5f; if (a < (d < Near ? 100 : angle) && score < top && Sees(f.transform.position + Vector3.up * 1.2f)) { top = score; best = f; }
        }
        return best;
    }
    public void Stumble(float time = .85f) { if (mount) { go *= .3f; shake = 1; Show.I.Neigh(mount.mouth.position); return; } if (stumble > 0 || Rolling) return; stumble = time; stamina = Mathf.Max(0, stamina - .25f); body.Act("Hit"); shake = 1; }
    void Update()
    {
        var g = Game.I; bool live = !g.paused && g.phase is Phase.Watch or Phase.Chase or Phase.Caught; float dt = Time.deltaTime; if (g.paused || dt == 0) return; if (!Bot.On) pad = live ? Read() : default; if (!live) pad = default;
        yaw += pad.look.x; pitch = Mathf.Clamp(pitch - pad.look.y, -35, 60); scanWait -= dt; shotWait -= dt; if (mount) { Ride(dt); return; }
        beside = null; float close = 2.5f; if (live && roll <= 0 && stumble <= 0) foreach (var h in Horse.All) { float d = Vector3.Distance(h.transform.position, transform.position); if (d < close) { close = d; beside = h; } } if (pad.ride && beside && g.phase != Phase.Caught) { On(beside); return; }
        if (stumble > 0 && (stumble -= dt) <= 0) body.Act(""); roll -= dt; face -= dt; rollAsk -= dt; if (pad.roll) rollAsk = .2f; actAsk -= dt; if (pad.act) actAsk = .3f; pad.act = actAsk > 0 && roll <= 0 && stumble <= 0 && (shotWait < 0 || g.phase == Phase.Watch && target && Far(target) < Near || g.phase == Phase.Chase && g.robot.Stunned); if (pad.act) actAsk = 0;   // a press during a roll or reload is kept for a moment
        var dir = Vector3.ClampMagnitude(Quaternion.Euler(0, yaw, 0) * new Vector3(pad.move.x, 0, pad.move.y), 1); bool run = pad.run && !tired && dir.sqrMagnitude > .1f && stumble <= 0;
        stamina = Mathf.Clamp01(stamina + dt * (run ? -1 / 9f : 1 / 5f)); if (stamina <= 0) tired = true; if (stamina > .35f) tired = false;
        if (rollAsk > 0 && roll <= 0 && stumble <= 0 && stamina > .15f) { rollAsk = 0; roll = .72f; stamina -= .12f; rollDir = dir.sqrMagnitude > .1f ? dir.normalized : transform.forward; body.Act("Roll"); Show.I.Roll(transform.position); }
        // Starts and stops take time, so the body has weight; a roll is immediate.
        var want = roll > 0 ? rollDir * Mathf.Lerp(3.5f, 6.8f, roll / .72f) : dir * (stumble > 0 ? .5f : run ? 4.7f : 1.7f); if (face > 0 && roll <= 0 && Vector3.Dot(want, faceAt - transform.position) < want.magnitude * Vector3.Distance(faceAt, transform.position) * .5f) want = Vector3.ClampMagnitude(want, 1.2f); Velocity = Vector3.Lerp(Velocity, want, 1 - Mathf.Exp(-(roll > 0 ? 30 : want.sqrMagnitude > Velocity.sqrMagnitude ? 6 : 8) * dt));
        gravity = cc.isGrounded ? -2 : gravity - 20 * dt; cc.Move((Velocity + Vector3.up * gravity) * dt);
        var look = roll > 0 ? rollDir : face > 0 ? faceAt - transform.position : dir; look.y = 0; if (look.sqrMagnitude > .05f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 1 - Mathf.Exp(-(roll > 0 ? 25 : face > 0 ? 14 : 8.5f) * dt));
        var flat = cc.velocity; flat.y = 0; body.Move(flat.magnitude * (Vector3.Dot(flat, transform.forward) < -.3f ? -1 : 1)); if (roll <= 0 && body.Step()) Show.I.Step(transform.position, flat.magnitude > 3.5f, true);
        target = g.phase == Phase.Watch ? Aim(16, 32, false) : g.phase == Phase.Chase ? Aim(28, 45, true) : null; armed -= dt; if (drawn != (g.phase == Phase.Chase || armed > 0)) Draw(!drawn);
        if (g.phase == Phase.Watch)
        {
            if (pad.act && Valley.I && !(target && Far(target) < Near) && Valley.I.Open(transform.position)) { body.Act("Point"); } else if (pad.act && target && Far(target) < Near) { body.Act("Point"); Face(target.transform.position, 1); g.Accuse(target); } else if (pad.act && target) Show.I.Say("Подойди ближе и нажми 1."); else if (pad.act && shotWait < 0 && roll <= 0 && stumble <= 0) { armed = 1.6f; Draw(true); StartCoroutine(Shoot()); }   // nobody in front: a shot at barrels and bottles
            else if (pad.scan && scanWait < 0 && target) Scan(g);
            if (pad.mark && target) { target.marked = !target.marked; Show.I.Mark(target); }
        }
        else if (g.phase == Phase.Chase && roll <= 0 && stumble <= 0 && pad.act)
        {
            if (g.robot.Stunned && Far(g.robot) < Reach) { body.Act("Point"); Face(g.robot.transform.position, 1); g.robot.Catch(); g.Caught(); }
            else if (g.robot.Stunned) Show.I.Say("Он оглушён. Подбеги вплотную и нажми 1!"); else if (shotWait < 0) StartCoroutine(Shoot());
        }
    }
    /// The controller of the hero becomes the body of the horse: one thing moves, the horse stands under it.
    void Size(bool horse) { cc.height = horse ? 2.2f : 1.75f; cc.radius = horse ? .5f : .3f; cc.center = new(0, horse ? 1.14f : .9f, 0); cc.stepOffset = horse ? .25f : .42f; }
    void On(Horse h)
    {
        var b = (RealBody)body; b.ground = transform.position; b.horse = mount = last = h; h.Carry(this); beside = null; target = null; Draw(false); leaving = false; go = climb = gravity = 0; Velocity = Vector3.zero; tilt = steer = lean = 0; b.near = Vector3.Dot(b.ground - h.transform.position, h.transform.right) > 0 ? 1 : -1; body.Move(0); cc.enabled = false; transform.SetPositionAndRotation(h.transform.position, Quaternion.Euler(0, h.transform.eulerAngles.y, 0)); Size(true); cc.enabled = true; Show.I.Roll(b.ground);
    }
    void Off(Vector3 p) { var b = (RealBody)body; mount.Leave(); b.horse = mount = null; b.sit = climb = go = 0; seated = false; b.transform.localPosition = Vector3.zero; Velocity = Vector3.zero; leaving = false; body.Act(""); cc.enabled = false; transform.position = p; Size(false); cc.enabled = true; }
    /// Left and right turn the horse, up goes, down brakes and steps back; the camera comes round behind it.
    void Ride(float dt)
    {
        var b = (RealBody)body; stamina = Mathf.Clamp01(stamina + dt / 5); if (pad.ride && climb >= 1) leaving = true; bool ready = climb >= 1 && !leaving; float want = !ready ? 0 : pad.move.y > .1f ? pad.run ? Gallop : 1.8f : pad.move.y < -.1f ? -1 : 0;
        if (leaving && climb >= 1 && Mathf.Abs(go) < .4f)
        {   // down on the side where there is room
            var p = transform.position; b.ground = p - transform.forward * 2; b.near = -1; foreach (var v in new[] { -transform.right, transform.right }) { var q = p + v * .95f; if (Physics.CheckCapsule(q + Vector3.up * .5f, q + Vector3.up * 1.5f, .28f, Block, QueryTriggerInteraction.Ignore)) continue; b.ground = Physics.Raycast(q + Vector3.up * 1.2f, Vector3.down, out var floor, 3, 1) ? floor.point : q; b.near = v == transform.right ? 1 : -1; break; } go = 0; climb = .999f;
        }
        climb = Mathf.MoveTowards(climb, leaving && climb < 1 ? 0 : 1, dt / 1.35f); b.sit = climb; if (climb > .62f != seated) { seated = !seated; body.Act(seated ? "Sit" : ""); } if (leaving && climb <= 0) { Off(b.ground + Vector3.up * .05f); return; }
        if (go >= 0 && Physics.SphereCast(transform.position + Vector3.up * 1.2f, .35f, transform.forward, out var wall, 1.2f + go * .6f, Block, QueryTriggerInteraction.Ignore)) want = Mathf.Min(want, Mathf.Max(0, (wall.distance - .9f) * 2.5f));   // it does not run its head into a wall
        go = Mathf.MoveTowards(go, want, dt * (want > go ? 2.6f : want > .1f ? 2.4f : 5)); steer = Mathf.Lerp(steer, ready ? pad.move.x : 0, 1 - Mathf.Exp(-5 * dt)); mount.turn = steer; float rate = steer * Mathf.Lerp(70, 52, go / Gallop); lean = Mathf.Lerp(lean, Mathf.Atan(go * rate * Mathf.Deg2Rad / 9.8f) * Mathf.Rad2Deg * .45f, 1 - Mathf.Exp(-4 * dt));
        var front = transform.forward; transform.Rotate(0, rate * dt, 0); cc.Move((front - transform.forward) * .45f);   // a horse turns around its front feet
        Velocity = transform.forward * go; gravity = cc.isGrounded ? -3 : gravity - 20 * dt; cc.Move((Velocity + Vector3.up * gravity) * dt); var flat = cc.velocity; flat.y = 0; if (go > flat.magnitude + 1.5f) go = flat.magnitude + 1.5f;
        float Floor(float z) => Physics.Raycast(transform.position + transform.forward * z + Vector3.up * 1.2f, Vector3.down, out var hit, 3, 1) ? hit.point.y : transform.position.y; tilt = Mathf.Lerp(tilt, Mathf.Clamp(Mathf.Atan2(Floor(.8f) - Floor(-.8f), 1.6f) * Mathf.Rad2Deg, -20, 20), 1 - Mathf.Exp(-9 * dt)); mount.transform.SetPositionAndRotation(transform.position, Quaternion.Euler(-tilt, transform.eulerAngles.y, -lean));
        if (pad.look.x == 0 || go > 2) yaw = Mathf.LerpAngle(yaw, transform.eulerAngles.y, 1 - Mathf.Exp(-(Mathf.Abs(pad.look.x) > .01f ? .6f : 3) * dt)); if (go > 2.5f && JoltWorld.I) JoltWorld.I.Plough(transform.position + transform.forward + Vector3.up * .6f, Velocity, 1.3f);
        if (pad.act) Show.I.Say("С лошади не выйдет: сначала слезь, клавиша 2.");
    }
    float Far(Folk f) => Vector3.Distance(transform.position, f.transform.position);
    void Face(Vector3 p, float time) { faceAt = p; face = time; }
    /// The revolver hangs on the hip and is in the hand during a chase.
    void Draw(bool on) { drawn = on; body.grip = on; if (gun) { gun.SetParent(on ? palm : hip, false); gun.localPosition = Vector3.zero; gun.localRotation = Quaternion.identity; } }
    System.Collections.IEnumerator Shoot()
    {
        shotWait = ShotTime; var f = Game.I.phase == Phase.Chase ? target : null; var pot = !f && Valley.I ? Valley.I.Pot(transform.position, yaw) : null; Face(f ? f.transform.position : pot ? new Vector3(pot.to.x, transform.position.y, pot.to.z) : transform.position + Quaternion.Euler(0, yaw, 0) * Vector3.forward * 9, .7f); body.Act("Shoot"); yield return new WaitForSeconds(.12f);   // the arm comes up first
        if (Game.I.phase is not (Phase.Chase or Phase.Watch) || f && Game.I.phase != Phase.Chase) yield break; kick = 1; var from = transform.position + Vector3.up * 1.4f; var dir = (faceAt - transform.position).normalized; Vector3 end = f ? f.transform.position + Vector3.up * 1.2f : Physics.Raycast(from, dir, out var hit, 40, solid, QueryTriggerInteraction.Ignore) ? hit.point : from + dir * 40;
        JoltProp loose = null; if (pot) { loose = pot; end = pot.to; JoltWorld.I.Knock(pot, dir); } else if (!f && JoltWorld.I) { var low = (dir + Vector3.down * .12f).normalized; loose = JoltWorld.I.Ray(from, low, Vector3.Distance(from, end), out var at) ?? JoltWorld.I.Ray(from, (dir + Vector3.down * .05f).normalized, Vector3.Distance(from, end), out at); if (loose) { end = at; JoltWorld.I.Knock(loose, dir); } }
        Show.I.Shot(muzzle.position, end, f); foreach (var h in Horse.All) h.Fear(transform.position); if (f) Show.I.Say(f.Stun()); else if (Game.I.phase == Phase.Chase) Show.I.Say("Мимо. Повернись к роботу.");
    }
    void Scan(Game g)
    {
        scanWait = ScanTime; body.Act("Scan"); var f = target; Face(f.transform.position, 1); var have = System.Array.FindAll(g.wanted, s => f.signs.HasFlag(s)); bool found = have.Length > 0; Show.I.Scan(f, found);
        Show.I.Say(found ? $"Сканер, {f.title}: примета «{Game.Text[have[Random.Range(0, have.Length)]]}»" : $"Сканер, {f.title}: примет нет"); if (f.robot && ++f.scans >= 2) g.StartChase();
    }
    void LateUpdate()
    {
        var g = Game.I; if (g.phase == Phase.Title || g.paused) return; float dt = Time.unscaledDeltaTime; 
        // After an arrest the camera walks round to the hunter's face; a walk straight at the camera is left alone.
        var mate = g.phase == Phase.Caught && g.robot ? Vector3.ClampMagnitude((g.robot.transform.position - transform.position) * .5f, 1.1f) : Vector3.zero; mate.y = 0;
        if (g.phase == Phase.Caught && both == 0) { float line = Quaternion.LookRotation(mate.sqrMagnitude > .01f ? mate : transform.forward).eulerAngles.y, best = -1; foreach (var t in new[] { 118f, -118 }) { var back = Quaternion.Euler(0, line + t, 0) * Vector3.back; float open = Physics.SphereCast(transform.position + mate + Vector3.up * 1.3f, .25f, back, out var w, 4, Block, QueryTriggerInteraction.Ignore) ? w.distance : 4; if (open > best) { best = open; shotYaw = line + t; } } }   // both people in the picture, from the side with more room
        both = Mathf.MoveTowards(both, g.phase == Phase.Caught ? 1 : 0, dt * (g.phase == Phase.Caught ? 1.4f : 9)); around = Mathf.Lerp(around, g.phase == Phase.Caught ? Mathf.DeltaAngle(yaw, shotYaw) : 0, 1 - Mathf.Exp(-(g.phase == Phase.Caught ? 2.2f : 9) * dt)); var rot = Quaternion.Euler(Mathf.Lerp(pitch, 4, Mathf.Abs(around) / 90), yaw + around, 0); rot *= Quaternion.Euler(lift, 0, 0); var pivot = transform.position + mate * both + Vector3.up * (roll > 0 ? 1.2f : Mathf.Lerp(1.5f, 1.15f, both) + climb * .85f); camPos = (camPos - pivot).sqrMagnitude > 9 ? pivot : Vector3.Lerp(camPos, pivot, 1 - Mathf.Exp(-16 * dt));
        bool fast = Velocity.magnitude > 4; float far = Mathf.Lerp(fast ? 3.1f : 2.5f, 3.7f, both) + climb * 1.9f; var side = rot * new Vector3(Mathf.Lerp(.5f, .02f, both), .12f, 0); float room = Physics.SphereCast(camPos, .25f, side.normalized, out var wall, side.magnitude, Block, QueryTriggerInteraction.Ignore) ? wall.distance : side.magnitude; sideways = room < sideways ? Mathf.Lerp(sideways, room, 1 - Mathf.Exp(-22 * dt)) : Mathf.Lerp(sideways, room, 1 - Mathf.Exp(-4 * dt)); var from = camPos + side.normalized * Mathf.Min(sideways, room);
        // a wall or a well behind: the camera looks from above instead of coming too close
        float Room(Quaternion q) => Physics.SphereCast(from, .2f, q * Vector3.back, out var hit, far, Block, QueryTriggerInteraction.Ignore) ? hit.distance : far; float free = Room(rot);
        float ask = 0, top = 0; if (both == 0) foreach (var up in new[] { 0f, 14, 28, 42 }) { float w = Room(rot * Quaternion.Euler(up - lift, 0, 0)); if (w > top + .3f) { top = w; ask = up; } if (w > 1.5f) break; } lift = Mathf.Lerp(lift, ask, 1 - Mathf.Exp(-(ask > lift ? 16 : 5) * dt)); dist = free < dist ? free : Mathf.Lerp(dist, free, 1 - Mathf.Exp(-5 * dt)); cam.transform.position = from + rot * Vector3.back * dist;
        if (hidden != (dist < (hidden ? .95f : .75f))) { hidden = !hidden; looks ??= GetComponentsInChildren<Renderer>(true); foreach (var r in looks) if (r) r.shadowCastingMode = hidden ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On; }   // no room at all: never show the inside of the hunter
        shake = Mathf.Max(0, shake - dt * 1.6f); kick = Mathf.Max(0, kick - dt * 5); noise += dt * 28; float s = shake * shake * 2.2f; cam.transform.rotation = rot * Quaternion.Euler(Mathf.Sin(noise * 1.7f) * s - kick * 1.5f, Mathf.Sin(noise * 2.3f) * s, Mathf.Sin(noise * 1.1f) * s);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fast ? 66 : 58, 1 - Mathf.Exp(-5 * dt));
    }
}
