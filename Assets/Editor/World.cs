using System.Collections.Generic; using System.IO; using System.Linq; using Unity.AI.Navigation; using UnityEditor; using UnityEditor.Animations; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.AI; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal; using UnityEngine.UIElements;

/// Builds the town scene: models, light, effects.
public static class World
{
    // name, x side (-1 west, 1 east), z, width, depth, height, sign
    static readonly (string n, int side, float z, float w, float d, float h, string sign)[] Houses = {
        ("Sheriff", -1, -30, 9, 8, 4, "ШЕРИФ"), ("Store", -1, -17, 11, 9, 4.2f, "ЛАВКА"), ("Saloon", -1, 0, 15, 11, 7.1f, "САЛУН"), ("Hotel", -1, 17, 11, 10, 7, "ОТЕЛЬ"), ("Stable", -1, 33, 12, 10, 4.6f, "КОНЮШНЯ"),
        ("Bank", 1, -30, 10, 9, 5, "БАНК"), ("Smith", 1, -16, 10, 8, 3.8f, "КУЗНИЦА"), ("HouseA", 1, -2, 8, 8, 4, "ПОЧТА"), ("Pharmacy", 1, 10, 8, 7, 4, "АПТЕКА"), ("HouseB", 1, 22, 9, 8, 4, "БРАДОБРЕЙ") };
    const float Edge = 8; static readonly Vector3 WellAt = new(0, 0, 7), GateAt = new(0, 0, 46), CageAt = new(-5.5f, 0, -39);
    static readonly (string n, string title)[] People = { ("Karim", "Карим, фермер"), ("Jack", "Джек, извозчик"), ("Samuel", "Сэмюэл, банкир"), ("Boris", "Борис, аптекарь"), ("Timur", "Тимур, кузнец"), ("Anna", "Анна, почтальон"), ("Leila", "Лейла, хозяйка лавки"), ("Grace", "Грейс, повар"), ("Vera", "Вера, учитель") };
    static T Load<T>(string p) where T : Object { var a = AssetDatabase.LoadAssetAtPath<T>(p); if (!a) Debug.Log("NOTE missing " + p); return a; }
    static Transform art; static readonly System.Random rnd = new(7); static float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

    public static void All() { Setup.Pipeline(); Art.Build(); Controllers(); HorseController(); Gait.Strides(); Crafted(); Boot(); }
    public static void JustCrafted() { Setup.Pipeline(); Art.Build(); Controllers(); HorseController(); Gait.Strides(); Crafted(); }

    // ---------- shared plan ----------
    static List<Spot> Spots()
    {
        var s = new List<Spot>(); void A(float x, float z, float face, string act, bool water = false, float y = 0) => s.Add(new Spot { pos = new(x, y, z), face = face, act = act, water = water });
        for (int i = 0; i < 4; i++) { float a = i * 90 + 45; var p = WellAt + Quaternion.Euler(0, a, 0) * Vector3.back * 1.75f; A(p.x, p.z, a, "Drink", true); }
        foreach (var h in Houses.Where(h => h.n != "Stable")) { float f = h.side < 0 ? 90 : -90, x = h.side * (Edge - 1.1f); A(x, h.z + h.w * .3f, f, "Arms", false, .35f); if (h.n is not "Saloon") A(h.side * (Edge - .75f), h.z, -f, "Knock", false, .35f); }
        A(-2.2f, -24.9f, -60, "Listen"); foreach (var (x, z) in new[] { (2.6f, -22f), (-2.4f, -8), (2.8f, 3f), (-2.6f, 24), (2.2f, 31) }) { A(x, z - .6f, 0, "Talk"); A(x + .1f, z + .6f, 180, "Listen"); }
        A(4.6f, -13, 110, "Hammer"); A(-6.4f, 30.5f, -90, "Fix"); A(5.6f, 35, 90, "Wait"); A(3.5f, 40, 200, "Wait"); A(-2, -34, 40, "Wave");
        foreach (var (x, z) in new[] { (-22f, -35f), (-21.5f, -8f), (-22f, 12f), (-21.5f, 28f), (20.5f, -34f), (19.5f, -8f), (19.5f, 14f), (20f, 30f) }) A(x, z, x < 0 ? 90 : -90, "Wait"); return s;
    }
    static (Game, Hero) Logic(GameObject heroObj, IEnumerable<Folk> folk, GameObject barrel)
    {
        var g = new GameObject("Game").AddComponent<Game>(); g.spots = Spots().ToArray(); Transform T(string n, Vector3 p, float y) { var t = new GameObject(n).transform; t.SetPositionAndRotation(p, Quaternion.Euler(0, y, 0)); return t; }
        g.gate = T("GateGoal", GateAt, 0); g.cage = T("CageGoal", CageAt + Vector3.up * .12f, 90); g.start = T("Start", new(0, .05f, -37), 0); g.folk = folk.ToArray(); g.barrel = barrel; var h = heroObj.GetComponent<Hero>(); g.hero = h;
        var cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>(); cam.gameObject.AddComponent<AudioListener>(); cam.nearClipPlane = .08f; cam.farClipPlane = 700; h.cam = cam; return (g, h);
    }
    static GameObject HeroObject()
    {
        var o = new GameObject("Hero") { layer = 2 }; o.transform.position = new(0, .05f, -37); var c = o.AddComponent<CharacterController>(); c.height = 1.75f; c.radius = .3f; c.center = new(0, .9f, 0); c.stepOffset = .42f; c.skinWidth = .03f; var h = o.AddComponent<Hero>(); h.cc = c; var ob = o.AddComponent<NavMeshObstacle>(); ob.shape = NavMeshObstacleShape.Capsule; ob.center = c.center; ob.radius = .38f; ob.height = 1; ob.carving = false;   // residents walk around the hunter
        var m = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>("Assets/Art/Hero/Hero.fbx"), o.transform); Layer(m, 2); var b = Real(m, "Hero"); b.hero = true; b.posture = -8; b.stance = 3.5f; h.body = b; Revolver(h, m); b.palm = h.palm;
        var l = new GameObject("FaceLight").AddComponent<Light>(); l.transform.SetParent(o.transform, false); l.transform.localPosition = new(.3f, 1.78f, .8f); l.type = LightType.Point; l.range = 1.7f; l.intensity = .32f; l.color = new(1, .93f, .86f);   // the face stays readable with the sun behind it
        return o;
    }
    /// The palm is found in the aiming pose: there the barrel must point forward. The holster place is on the right thigh.
    static void Revolver(Hero h, GameObject m)
    {
        var t = Object.Instantiate(m); t.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); var a = t.GetComponent<Animator>(); Transform Mark(string n, HumanBodyBones bone, Vector3 p, Quaternion r) { var from = a.GetBoneTransform(bone); var o = new GameObject(n).transform; o.SetParent(m.GetComponent<Animator>().GetBoneTransform(bone), false); o.localPosition = from.InverseTransformPoint(p); o.localRotation = Quaternion.Inverse(from.rotation) * r; return o; }
        h.hip = Mark("Hip", HumanBodyBones.RightUpperLeg, a.GetBoneTransform(HumanBodyBones.RightUpperLeg).position + new Vector3(.108f, .0f, -.088f), Quaternion.LookRotation(new Vector3(.03f, -1, -.10f), Vector3.forward)); Holster(h.hip);
        AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Motion/Human.fbx").OfType<AnimationClip>().First(c => c.name == "pistol-idle-aim").SampleAnimation(t, .1f); Transform B(HumanBodyBones b) => a.GetBoneTransform(b); var hand = B(HumanBodyBones.RightHand).position; var mid = B(HumanBodyBones.RightMiddleProximal).position; var fwd = (mid - hand).normalized;
        Debug.Log($"NOTE aim hand {hand} knuckle {mid} elbow {B(HumanBodyBones.RightLowerArm).position}"); h.palm = Mark("Palm", HumanBodyBones.RightHand, Vector3.Lerp(hand, mid, .8f) + new Vector3(-.03f, 0, 0), Quaternion.LookRotation(Vector3.forward, Vector3.up)); Object.DestroyImmediate(t);
        var g = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>("Assets/Art/Props/Revolver.fbx"), h.hip); Layer(g, 2); h.gun = g.transform; h.gun.localPosition = Vector3.zero; h.gun.localRotation = Quaternion.identity; h.muzzle = new GameObject("Muzzle").transform; h.muzzle.SetParent(h.gun, false); h.muzzle.position = h.gun.TransformPoint(new Vector3(0, .052f, .2f) / h.gun.lossyScale.x);
    }
    /// A leather pocket around the barrel and a strap up to the belt, in the axes of the gun: z along the barrel, y to its top.
    static void Holster(Transform hip)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); const int C = 20; var rows = new (float z, float w, float y0, float y1)[] { (.012f, .024f, -.012f, .078f), (.02f, .029f, -.018f, .084f), (.09f, .027f, .004f, .084f), (.17f, .022f, .022f, .080f), (.235f, .018f, .032f, .074f), (.243f, .001f, .050f, .056f) };
        foreach (var r in rows) for (int i = 0; i <= C; i++) { float a = i * 2 * Mathf.PI / C, c = Mathf.Cos(a), s = Mathf.Sin(a); v.Add(new(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), .7f) * r.w, (r.y0 + r.y1) / 2 + Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), .7f) * (r.y1 - r.y0) / 2, r.z)); uv.Add(new(i / (float)C * .6f, r.z * 3)); }
        for (int r = 0; r < rows.Length - 1; r++) for (int i = 0; i < C; i++) { int a = r * (C + 1) + i, b = a + C + 1; t.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); }
        int n = v.Count; foreach (var z in new[] { -.085f, .06f }) foreach (var y in new[] { .0f, .068f }) foreach (var x in new[] { -.036f, -.029f }) { v.Add(new(x, y, z)); uv.Add(new(y * 5, z * 5)); } foreach (var q in new[] { 0, 2, 6, 4, 1, 5, 7, 3, 0, 4, 5, 1, 2, 3, 7, 6, 0, 1, 3, 2, 4, 6, 7, 5 }.Select((x, i) => (x, i)).GroupBy(p => p.i / 4)) { var c = q.Select(p => n + p.x).ToArray(); t.AddRange(new[] { c[0], c[1], c[2], c[0], c[2], c[3] }); }
        var m = new Mesh { name = "Holster" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds(); AssetDatabase.DeleteAsset("Assets/Art/Props/Holster.asset"); AssetDatabase.CreateAsset(m, "Assets/Art/Props/Holster.asset"); var mat = Art.Mat("HolsterTan", new(.36f, .17f, .075f), .3f); mat.SetFloat("_Cull", 0);   // red-brown leather: never one blot with the dark glove
        var o = new GameObject("Holster") { layer = 2 }; o.transform.SetParent(hip, false); o.AddComponent<MeshFilter>().sharedMesh = m; o.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }
    static void Layer(GameObject o, int l) { foreach (var t in o.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = l; }
    static RealBody Real(GameObject m, string who)
    {
        var b = m.AddComponent<RealBody>(); var a = m.GetComponent<Animator>(); if (!a) a = m.AddComponent<Animator>(); b.anim = a; a.runtimeAnimatorController = Load<RuntimeAnimatorController>($"Assets/Art/Motion/{who}.overrideController"); a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        var clip = Walks[who].clip; b.walk = Gait.Pace[(who, clip)]; b.jog = Gait.Pace[(who, "real-jog")]; b.robot = Load<Material>("Assets/Art/Mat/Robot.mat"); b.robotEye = Load<Material>("Assets/Art/Mat/RobotEye.mat"); foreach (var r in m.GetComponentsInChildren<SkinnedMeshRenderer>()) { r.updateWhenOffscreen = false; r.localBounds = new Bounds(r.localBounds.center, r.localBounds.size + Vector3.one * .8f); } if (m.GetComponentsInChildren<Transform>().Any(t => t.name.StartsWith("sw_"))) m.AddComponent<Swing>().Bake(a); return b;
    }
    static Folk Person(string n, string title) { var o = new GameObject(n) { layer = 2 }; var c = o.AddComponent<CapsuleCollider>(); c.height = 1.75f; c.center = new(0, .88f, 0); c.radius = .28f; var a = o.AddComponent<NavMeshAgent>(); a.radius = .32f; a.height = 1.75f; a.speed = 1.1f; a.stoppingDistance = .1f; a.autoBraking = true; a.enabled = false; var f = o.AddComponent<Folk>(); f.agent = a; f.title = title; return f; }
    static void Nav()
    {
        var s = new GameObject("NavMesh").AddComponent<NavMeshSurface>(); s.collectObjects = CollectObjects.Volume; s.center = new(0, .2f, 2); s.size = new(58, 2.2f, 104); /* stops at 1.3 m: walls still block, roofs are out */ s.layerMask = 1; s.useGeometry = NavMeshCollectGeometry.PhysicsColliders; s.minRegionArea = 8;
        var no = new List<GameObject>(); void No(Vector3 at, Vector3 size) { var m = new GameObject("No").AddComponent<NavMeshModifierVolume>(); m.center = at; m.size = size; m.area = 1; no.Add(m.gameObject); }   // nobody lives inside walls or in the well
        foreach (var h in Houses) No(new(h.side * (Edge + h.d / 2), 1, h.z), new(h.d - .2f, 6, h.w - .2f)); No(WellAt + Vector3.up, new(2.2f, 6, 2.2f)); No(new(0, 4.6f, 2), new(60, 6.8f, 106));   // balconies at 3.3 m: the hero cannot climb there; the box must reach into the baked volume (1.3 m) or it is ignored
        s.BuildNavMesh(); no.ForEach(Object.DestroyImmediate); var p = $"Assets/Scenes/{EditorSceneManager.GetActiveScene().name}Nav.asset"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(s.navMeshData, p);
        var path = new NavMeshPath(); foreach (var q in Spots()) { bool ok = NavMesh.SamplePosition(q.pos, out var h, 1.2f, -1) && NavMesh.SamplePosition(new(0, 0, -30), out var a, 3, -1) && NavMesh.CalculatePath(a.position, h.position, -1, path) && path.status == NavMeshPathStatus.PathComplete; if (!ok) Debug.Log($"NOTE unreachable spot {q.act} {q.pos}"); }
    }
    static void Open(string n) { var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); if (!Directory.Exists("Assets/Scenes")) Directory.CreateDirectory("Assets/Scenes"); EditorSceneManager.SaveScene(s, $"Assets/Scenes/{n}.unity"); }
    static void Save() { EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()); }
    static void Boot() { Open("Boot"); Save(); EditorBuildSettings.scenes = new[] { "Boot", "Crafted" }.Select(n => new EditorBuildSettingsScene($"Assets/Scenes/{n}.unity", true)).ToArray(); }

    // ---------- animation ----------
    static readonly Dictionary<string, (string clip, string idle)> Walks = new() { ["Hero"] = ("real-b", "real-still"), ["Karim"] = ("real-a", "real-still"), ["Jack"] = ("real-man", "real-still2"), ["Samuel"] = ("real-slow", "real-still3"), ["Boris"] = ("real-c", "real-still2"), ["Timur"] = ("real-b", "real-still"), ["Anna"] = ("real-slow", "real-still2"), ["Leila"] = ("real-c", "real-still"), ["Grace"] = ("real-a", "real-still3"), ["Vera"] = ("real-slow", "real-still") };
    static void Controllers()
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Motion/Human.fbx").OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToDictionary(c => c.name); Debug.Log("NOTE clips " + string.Join(" ", clips.Values.Select(c => $"{c.name}:{c.length:0.00}{(c.isLooping ? "L" : "")}")));
        const string P = "Assets/Art/Motion/People.controller"; AssetDatabase.DeleteAsset(P); var ac = AnimatorController.CreateAnimatorControllerAtPath(P); foreach (var n in new[] { "Speed", "Rate", "Gait", "Offset" }) ac.AddParameter(n, AnimatorControllerParameterType.Float);
        BlendTree Tree(string n, string by) { var t = new BlendTree { name = n, blendParameter = by, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(t, P); return t; }
        var well = Tree("Healthy", "Speed"); var ill = Tree("Limping", "Speed"); var both = Tree("Move", "Gait"); int i = 0; foreach (var c in new[] { "idle-a", "walk-relaxed", "jog" }) { well.AddChild(clips[c], i); ill.AddChild(clips[c == "walk-relaxed" ? "walk-injured" : c], i++); } both.AddChild(well, 0); both.AddChild(ill, 1);
        var ls = ac.layers; ls[0].iKPass = true; ac.layers = ls; var sm = ac.layers[0].stateMachine; var move = sm.AddState("Move"); move.motion = both; move.speedParameterActive = true; move.speedParameter = "Rate"; move.cycleOffsetParameterActive = true; move.cycleOffsetParameter = "Offset"; move.iKOnFeet = false; sm.defaultState = move;
        var fast = new Dictionary<string, float> { ["roll"] = 2.45f, ["power-burst"] = 2.2f, ["insult"] = 1.05f, ["overhandthrow"] = 1.4f, ["interact"] = 1.5f };
        var mask = new AvatarMask { name = "Upper" }; for (var p = AvatarMaskBodyPart.Root; p < AvatarMaskBodyPart.LastBodyPart; p++) mask.SetHumanoidBodyPartActive(p, p is AvatarMaskBodyPart.Body or AvatarMaskBodyPart.Head or AvatarMaskBodyPart.LeftArm or AvatarMaskBodyPart.RightArm or AvatarMaskBodyPart.LeftFingers or AvatarMaskBodyPart.RightFingers); AssetDatabase.AddObjectToAsset(mask, P);
        var up = new AnimatorStateMachine { name = "Upper", hideFlags = HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(up, P); ac.AddLayer(new AnimatorControllerLayer { name = "Upper", stateMachine = up, avatarMask = mask, defaultWeight = 0 }); up.defaultState = up.AddState("None");
        var fingers = new AvatarMask { name = "Fist" }; for (var p = AvatarMaskBodyPart.Root; p < AvatarMaskBodyPart.LastBodyPart; p++) fingers.SetHumanoidBodyPartActive(p, p == AvatarMaskBodyPart.RightFingers); AssetDatabase.AddObjectToAsset(fingers, P); var fs = new AnimatorStateMachine { name = "Fist", hideFlags = HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(fs, P); ac.AddLayer(new AnimatorControllerLayer { name = "Fist", stateMachine = fs, avatarMask = fingers, defaultWeight = 0 }); fs.defaultState = fs.AddState("Hold"); fs.defaultState.motion = clips["pistol-idle-aim"];
        var one = new AvatarMask { name = "RightArm" }; for (var p = AvatarMaskBodyPart.Root; p < AvatarMaskBodyPart.LastBodyPart; p++) one.SetHumanoidBodyPartActive(p, p == AvatarMaskBodyPart.RightArm); AssetDatabase.AddObjectToAsset(one, P); var gs = new AnimatorStateMachine { name = "RightArm", hideFlags = HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(gs, P); ac.AddLayer(new AnimatorControllerLayer { name = "RightArm", stateMachine = gs, avatarMask = one, defaultWeight = 0 }); gs.defaultState = gs.AddState("None"); gs.AddState("pistol-shoot").motion = clips["pistol-shoot"];
        foreach (var c in clips.Values) foreach (var m in new[] { sm, up }) { var s = m.AddState(c.name); s.motion = c; s.speed = fast.TryGetValue(c.name, out var f) ? f : 1; s.iKOnFeet = false; }
        foreach (var (who, w) in Walks) { var o = new AnimatorOverrideController(ac); o["idle-a"] = clips[w.idle]; o["walk-relaxed"] = clips[w.clip]; o["jog"] = clips["real-jog"]; var p = $"Assets/Art/Motion/{who}.overrideController"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(o, p); } AssetDatabase.SaveAssets();
    }

    // ---------- horses ----------
    static void HorseController()
    {
        const string F = "Assets/Art/Animals/Horse.fbx", P = "Assets/Art/Animals/Horse.controller"; var clips = AssetDatabase.LoadAllAssetsAtPath(F).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToDictionary(c => c.name); AssetDatabase.DeleteAsset(P); var ac = AnimatorController.CreateAnimatorControllerAtPath(P); foreach (var n in new[] { "Speed", "Rate", "Offset" }) ac.AddParameter(n, AnimatorControllerParameterType.Float);
        var t = new BlendTree { name = "Move", blendParameter = "Speed", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(t, P); int i = 0; foreach (var n in new[] { "Idle", "Walk", "Trot", "Canter", "Gallop" }) t.AddChild(clips[n], i++); var s = ac.layers[0].stateMachine.AddState("Move"); s.motion = t; s.speedParameterActive = s.cycleOffsetParameterActive = true; s.speedParameter = "Rate"; s.cycleOffsetParameter = "Offset";
    }
    static Transform[] Hooves(GameObject o) => new[] { "fpaw_L", "fpaw_R", "hpaw_L", "hpaw_R" }.Select(n => o.GetComponentsInChildren<Transform>().First(t => t.name == n)).ToArray();
    static Horse Steed(Vector3 p, float yaw, string coat, Color tint)
    {
        var o = new GameObject("Horse") { layer = 2 }; var m = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>("Assets/Art/Animals/Horse.fbx"), o.transform); Layer(m, 2); var h = o.AddComponent<Horse>(); h.anim = m.GetComponent<Animator>(); if (!h.anim) h.anim = m.AddComponent<Animator>(); h.anim.runtimeAnimatorController = Load<RuntimeAnimatorController>("Assets/Art/Animals/Horse.controller"); h.anim.applyRootMotion = false; h.anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms; h.hooves = Hooves(m); h.neck = new[] { "neck1", "neck2", "head" }.Select(n => m.GetComponentsInChildren<Transform>().First(t => t.name == n)).ToArray();
        h.mouth = new GameObject("Mouth").transform; h.mouth.position = new(0, 1.82f, 1.08f); h.mouth.SetParent(m.GetComponentsInChildren<Transform>().First(t => t.name == "head"), true); var skin = m.GetComponentsInChildren<Renderer>().First(r => r.name == "body"); var c = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Art/Mat/Coat{coat}.mat"); if (!c) { c = new Material(skin.sharedMaterial); AssetDatabase.CreateAsset(c, $"Assets/Art/Mat/Coat{coat}.mat"); } c.CopyPropertiesFromMaterial(skin.sharedMaterial); c.SetColor("_BaseColor", tint); EditorUtility.SetDirty(c); skin.sharedMaterial = c;
        foreach (var r in m.GetComponentsInChildren<SkinnedMeshRenderer>()) r.localBounds = new Bounds(r.localBounds.center, r.localBounds.size + Vector3.one); var back = m.GetComponentsInChildren<Transform>().First(t => t.name == "spine2"); Transform At(string n, float x, float y, float z) { var t = new GameObject(n).transform; t.position = new(x, y, z); t.SetParent(back, true); return t; } h.seat = At("Seat", 0, 1.77f, -.22f); h.stirL = At("StirrupL", -.36f, .97f, -.06f); h.stirR = At("StirrupR", .36f, .97f, -.06f); h.reinL = At("ReinL", -.08f, 2.02f, .24f); h.reinR = At("ReinR", .08f, 2.02f, .24f);
        h.reins = new GameObject("Reins") { layer = 2 }.AddComponent<LineRenderer>(); h.reins.transform.SetParent(o.transform, false); h.reins.sharedMaterial = Art.Mat("Reins", new(.11f, .06f, .035f), .35f); h.reins.widthMultiplier = .016f; h.reins.positionCount = 17; h.hole = o.AddComponent<NavMeshObstacle>(); h.hole.shape = NavMeshObstacleShape.Box; h.hole.center = new(0, 1, 0); h.hole.size = new(.8f, 2, 2.3f); h.hole.carving = true; h.hole.enabled = false;
        o.transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0)); return h;
    }
    /// Tied horses stand before the navigation mesh is made, so people walk around them.
    static void Tied()
    {
        var wood = Load<Material>("Assets/Art/Mat/T_Raw.mat"); void Pole(Vector3 p, Vector3 s, Quaternion r) { var o = GameObject.CreatePrimitive(PrimitiveType.Cylinder); o.name = "Rail"; o.transform.SetParent(art); o.transform.SetPositionAndRotation(p, r); o.transform.localScale = s; o.GetComponent<Renderer>().sharedMaterial = wood; Object.DestroyImmediate(o.GetComponent<Collider>()); o.AddComponent<BoxCollider>(); }
        var rope = Art.Mat("Rope", new(.55f, .43f, .27f), .05f); foreach (var (side, z, n) in new[] { (-1, -3.9f, 2), (1, -28.3f, 1), (-1, 14.2f, 1) })
        {
            float x = side * 4.95f; float len = n * 1.5f + .6f; foreach (var e in new[] { -1, 1 }) Pole(new(x, .55f, z + e * len / 2), new(.12f, .58f, .12f), Quaternion.identity); Pole(new(x, 1.02f, z), new(.09f, len / 2 + .16f, .09f), Quaternion.Euler(90, 0, 0));
            for (int i = 0; i < n; i++) { float hz = z + (i - (n - 1) / 2f) * 1.55f; var coats = new[] { ("Bay", Color.white), ("Dark", new Color(.40f, .34f, .33f)), ("Sand", new Color(1f, .92f, .72f)) }; var (c, t) = coats[side > 0 ? 0 : n == 2 ? i : 2]; var h = Steed(new(side * 3.35f, 0, hz), side * 90 + R(-5, 5), c, t); var b = h.gameObject.AddComponent<BoxCollider>(); h.gameObject.layer = 0; b.center = new(0, .95f, 0); b.size = new(.75f, 1.9f, 2.2f); h.rail = new GameObject("Knot").transform; h.rail.SetParent(art); h.rail.position = new(x, 1.07f, hz + .2f); h.rope = h.gameObject.AddComponent<LineRenderer>(); h.rope.sharedMaterial = rope; h.rope.widthMultiplier = .022f; h.rope.positionCount = 10; }
        }
    }
    /// Barrels and crates stop the hero and the camera; small things are only for Jolt. The collider follows what Jolt moves.
    static void Firm(JoltProp j) { var c = j.GetComponent<BoxCollider>(); if (j.half.y * j.half.x < .05f) { Object.DestroyImmediate(c); return; } if (j.round) c.size = Vector3.Scale(c.size, new(.8f, 1, .8f)); j.gameObject.layer = Hero.Props; var r = j.gameObject.AddComponent<Rigidbody>(); r.isKinematic = true; r.useGravity = false; }
    /// Things only Jolt knows about: no holes in the walking map, so people and the robot run right through them.
    static void Toys()
    {
        void P(string n, Vector3 p, float yaw, float scale, int kind) => Firm(Put(n, p, yaw, scale, kind).GetComponent<JoltProp>());
        foreach (var (x, z) in new[] { (3.9f, -17f), (-4.1f, 19.5f), (3.8f, 12.5f) })
        {   // pyramids of barrels: three, two, one
            float h = Box(Load<GameObject>("Assets/Art/Props/wine_barrel_01.fbx")).size.y * .8f, w = .62f; for (int r = 0; r < 3; r++) for (int i = 0; i < 3 - r; i++) P("wine_barrel_01", new(x, r * (h + .004f), z + (i - (2 - r) / 2f) * w), R(0, 360), .8f, 4);
        }
        foreach (var (x, z) in new[] { (-3.9f, -19.5f), (-4f, 6.2f), (4.1f, 21.5f) }) { for (int i = 0; i < 2; i++) P("wooden_crate_01", new(x, 0, z + i * .95f), R(-6, 6), 1, 3); for (int i = 0; i < 4; i++) P("wooden_bucket_01", new(x + R(-.1f, .1f), Box(Load<GameObject>("Assets/Art/Props/wooden_crate_01.fbx")).size.y + .01f, z + new[] { -.15f, .15f, .8f, 1.1f }[i]), R(0, 360), .8f, 4); }
        for (int i = 0; i < 5; i++) { var o = Put("Tumbleweed", new(R(-3, 3), .1f, -40 + i * 17), R(0, 360), R(.8f, 1.15f)); var j = o.AddComponent<JoltProp>(); j.weed = true; j.half = Vector3.one * Box(o).extents.y * .92f; }
    }
    static void Loose()
    {
        var route = new Vector3[] { new(-22, 0, -30), new(-22, 0, 2), new(-21.5f, 0, 25), new(20.5f, 0, -30), new(19.5f, 0, -2), new(19.5f, 0, 18), new(0, 0, -18), new(.5f, 0, 24), new(0, 0, 38) }; foreach (var (p, c, t) in new[] { (new Vector3(-22, 0, -14), "Bay", Color.white), (new Vector3(19.5f, 0, 8), "Dark", new Color(.40f, .34f, .33f)) })
        { var h = Steed(p, 0, c, t); h.route = route; var a = h.gameObject.AddComponent<NavMeshAgent>(); a.radius = .7f; a.height = 1.9f; a.stoppingDistance = .5f; a.avoidancePriority = 30; a.enabled = false; h.agent = a; var b = h.gameObject.AddComponent<CapsuleCollider>(); b.direction = 2; b.radius = .38f; b.height = 2.3f; b.center = new(0, 1.1f, 0); }
    }

    // ---------- crafted version ----------
    static Bounds Box(GameObject o) { var r = o.GetComponentsInChildren<Renderer>(); var b = r[0].bounds; foreach (var x in r) b.Encapsulate(x.bounds); return b; }
    /// Puts a model on the ground. kind: 0 decoration, 1 solid box, 2 exact mesh collider, 3 loose thing for Jolt, 4 loose cylinder.
    static GameObject Put(string n, Vector3 p, float yaw = 0, float scale = 1, int kind = 0, Transform under = null)
    {
        var f = Load<GameObject>($"Assets/Art/{(File.Exists($"Assets/Art/Town/{n}.fbx") ? "Town" : "Props")}/{n}.fbx"); var o = (GameObject)PrefabUtility.InstantiatePrefab(f, under ? under : art); o.transform.localScale *= scale; o.transform.position = Vector3.zero; var b = Box(o);
        if (kind >= 3) { var j = o.AddComponent<JoltProp>(); j.round = kind == 4; j.half = b.extents * .97f; if (j.round) j.half.x = j.half.z = Mathf.Min(b.extents.x, b.extents.z); var s = o.transform.lossyScale; j.centre = new(b.center.x / s.x, b.center.y / s.y, b.center.z / s.z); }
        o.transform.SetPositionAndRotation(new Vector3(p.x, p.y - (f.name is "Sheriff" ? 0 : b.min.y), p.z), Quaternion.Euler(0, yaw, 0)); if (kind is 1 or 3 or 4) { var c = o.AddComponent<BoxCollider>(); var s = o.transform.lossyScale; c.center = new(b.center.x / s.x, b.center.y / s.y, b.center.z / s.z); c.size = new(b.size.x / s.x, b.size.y / s.y, b.size.z / s.z); }
        if (kind == 2) foreach (var m in o.GetComponentsInChildren<MeshFilter>()) m.gameObject.AddComponent<MeshCollider>(); return o;
    }
    static Light Lamp(Vector3 p, float power, float range) { var l = new GameObject("Lamp").AddComponent<Light>(); l.transform.SetParent(art); l.transform.position = p; l.type = LightType.Point; l.color = new(1, .66f, .34f); l.intensity = power; l.range = range; return l; }
    static void Crafted()
    {
        Open("Crafted"); art = new GameObject("Town").transform; Ground(); var solid = new List<MeshFilter>();
        foreach (var h in Houses) { var o = Put(h.n, new(h.side * Edge, 0, h.z), h.side < 0 ? 90 : -90, 1, 2); o.transform.position = new(h.side * Edge, 0, h.z); solid.AddRange(o.GetComponentsInChildren<MeshFilter>()); }
        Debug.Log($"NOTE well size {Put("Well", WellAt, 20, 1, 1).GetComponentInChildren<Renderer>().bounds}"); Put("Gate", GateAt, 180, 1, 2); Put("Board", new(-4.2f, 0, -24), 60, 1, 1); Put("Cage", CageAt, 90, 1, 2); Put("WaterTower", new(19, 0, 36), 0, 1, 2);
        float E = Edge - 1; Props(E); Canyon(); Street(); Tied(); var fun = Dale();
        Nav(); foreach (var j in Object.FindObjectsByType<JoltProp>(FindObjectsSortMode.None)) Firm(j);
        foreach (var n in new[] { "Gate", "Cage", "WaterTower" }) solid.AddRange(GameObject.Find(n).GetComponentsInChildren<MeshFilter>());
        Loose(); Light(); var barrel = Put("wine_barrel_01", Vector3.zero, 0, 1, 4); Object.DestroyImmediate(barrel.GetComponent<BoxCollider>()); barrel.GetComponent<JoltProp>().thrown = true; barrel.AddComponent<Roller>(); var bp = PrefabUtility.SaveAsPrefabAsset(barrel, "Assets/Art/Barrel.prefab"); Object.DestroyImmediate(barrel);
        var pl = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(pl.GetComponent<Collider>()); pl.transform.localScale = new(.1f, .03f, .62f); pl.GetComponent<Renderer>().sharedMaterial = Load<Material>("Assets/Art/Mat/wine_barrel_01.mat") ?? Art.Mat("PlankPiece", new(.3f, .19f, .12f)); var jp = pl.AddComponent<JoltProp>(); jp.half = new(.05f, .015f, .31f); jp.thrown = true; var pp = PrefabUtility.SaveAsPrefabAsset(pl, "Assets/Art/Plank.prefab"); Object.DestroyImmediate(pl);
        var mt = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(mt.GetComponent<Collider>()); mt.transform.localScale = new(.11f, .012f, .15f); mt.GetComponent<Renderer>().sharedMaterial = Load<Material>("Assets/Art/Mat/T_Iron.mat"); var jm = mt.AddComponent<JoltProp>(); jm.half = new(.055f, .006f, .075f); jm.thrown = true; PrefabUtility.SaveAsPrefabAsset(mt, "Assets/Art/Plate.prefab"); Object.DestroyImmediate(mt); Toys();
        int q = 0; var folk = new List<Folk>(); foreach (var (n, title) in People) { var f = Person(n, title); var m = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>($"Assets/Art/People/{n}.fbx"), f.transform); Layer(m, 2); var rb = Real(m, n); rb.posture = -5; f.body = rb; f.transform.position = new(-3 + q++ * .7f, 0, -10); folk.Add(f); }
        var (g, hero) = Logic(HeroObject(), folk, bp); var cd = hero.cam.gameObject.AddComponent<UniversalAdditionalCameraData>(); cd.renderPostProcessing = true; cd.SetRenderer(1); cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; cd.dithering = true; cd.requiresDepthTexture = true;
        fun.transform.SetAsLastSibling(); new GameObject("Jolt").AddComponent<JoltWorld>().solids = solid.ToArray(); Interface(hero); Save();
    }
    static void Props(float E)
    {
        foreach (var h in Houses)
        {
            float f = h.side < 0 ? 90 : -90; if (h.n == "Stable") continue; float x = h.side * (Edge - .55f);
            // a bench or table on the porch, a lantern, barrels and crates by the steps
            if (h.n is "Sheriff" or "HouseA" or "HouseB" or "Hotel") Put("painted_wooden_bench", new(x, .35f, h.z - h.w * .3f), f, 1, 1); if (h.n is "Pharmacy" or "Store") { Put("wicker_basket_01", new(x - h.side * .1f, .35f, h.z - h.w * .2f), 70, 1, 1); }
            Put("wooden_lantern_01", new(h.side * (Edge - 2.12f), 1.42f, h.z - h.w / 2 + .14f), R(0, 90), .7f); Lamp(new(h.side * (Edge - 1.7f), 2.1f, h.z - h.w / 2 + .6f), 3.2f, 6.5f);
            float bx = h.side * (Edge - 2.9f); Put("wine_barrel_01", new(bx, 0, h.z + h.w / 2 - .5f), R(0, 180), 1, 4); if (h.n is "Saloon" or "Store" or "Smith") { Put("wine_barrel_01", new(bx - h.side * .1f, 0, h.z + h.w / 2 - 1.4f), R(0, 180), .95f, 4); Put("wooden_crate_02", new(bx, 0, h.z - h.w / 2 + 1.1f), R(-12, 12), 1, 3); } if (h.n is "Bank" or "Store" or "HouseB") Put("wooden_crate_01", new(bx + h.side * .1f, 0, h.z - h.w / 2 + (h.n == "Store" ? 2.4f : .6f)), f + R(-20, 20), 1, 3);
        }
        foreach (var (x, z, a) in new[] { (-6.9f, -5.2f, 0f), (-6.9f, 5.1f, 40) }) { Put("round_wooden_table_01", new(x, .35f, z), a, .8f, 1); Put("wine_bottles_01", new(x, .35f + .8f, z), a, 1); foreach (var s in new[] { -1, 1 }) Put("painted_wooden_chair_01", new(x - .1f, .35f, z + s * .95f), s > 0 ? 180 + a * .4f : a * .4f, 1, 1); }
        // things to knock over: stacks in the street and the lanes
        foreach (var (x, z) in new[] { (5f, -8.6f), (-4.6f, 9.6f), (-4.8f, -10.4f), (4.6f, 27.6f), (-20f, -22f), (19f, 3f), (-19.5f, 20f) }) { float a = R(0, 40); for (int i = 0; i < 2; i++) Put("wooden_crate_02", new(x, 0, z + i * 1.3f), a * .15f, 1, 3); var c = Box(Put("wooden_crate_01", new(x + R(.8f, 1), 0, z + .4f), a + R(0, 60), 1, 3)); Put("wine_barrel_01", new(x - .9f, 0, z + .2f), 0, 1, 4); Put("wooden_bucket_01", new(x + R(-.5f, .5f), 0, z - .8f), 0, 1, 4); }
        Put("wooden_bucket_01", WellAt + new Vector3(1.15f, 0, .5f), 0, 1, 4); Put("wooden_ladder", new(17.9f, 0, 34.3f), 0, 1.6f); Put("wooden_lantern_01", new(-3.4f, 0, -36.4f), 0, 1, 4); Lamp(new(-3.6f, .9f, -36.8f), 4, 7); Lamp(new(-11, 1.9f, 0), 5, 6); Lamp(new(5.4f, 1.6f, -16), 6, 7).color = new(1, .45f, .18f);
        for (int i = 0; i < 5; i++) { Put("Fence", new(12.5f, 0, 29.5f + i * 0), 0, 1, 1); break; }
        for (float z = 31; z < 42; z += 3.2f) Put("Fence", new(8.2f, 0, z), 90, 1, 1);
    }
    static void Canyon()
    {
        int i = 0; void C(float x, float z, float yaw, float s, bool hit = true) { bool big = i % 3 == 1; if (big && hit) { if (Mathf.Abs(x) > 24 && Mathf.Abs(z) < 55) x += Mathf.Sign(x) * 5; }   /* the big scan has torn edges: they stay behind the others */ var o = Put(i++ % 3 == 1 && z < 40 ? "namaqualand_cliff_01" : "namaqualand_cliff_02", new(x, -1.2f, z), yaw, s * (i % 3 == 2 && z < 40 ? 2.1f : 1), 0);   /* near the gate only the clean scan: it is seen from behind */ if (z > 55 && Mathf.Abs(x) < 24) { var w = Box(o); o.transform.position += Vector3.right * (x > 0 ? 8 - w.min.x : -8 - w.max.x); } if (hit) { var b = Box(o); var c = new GameObject("Wall") { layer = 0 }.AddComponent<BoxCollider>(); c.transform.SetParent(art); c.transform.position = b.center; c.size = new(Mathf.Min(b.size.x, Mathf.Abs(x) > 24 ? 13 : 99), b.size.y, Mathf.Min(b.size.z, Mathf.Abs(x) > 24 ? 99 : 8)); } }
        for (float z = -50; z < 62; z += 17) { C(-34 - R(0, 2), z, 90 + R(-9, 9), R(1.45f, 1.9f)); C(33 + R(0, 2), z + 6, -90 + R(-9, 9), R(1.45f, 1.9f)); } foreach (var x in new[] { -26f, -9, 8, 25 }) C(x, -56 - R(0, 2), R(-9, 9), R(1.4f, 1.8f)); foreach (var x in new[] { -27f, -15.5f, 15.5f, 27 }) C(x, 60 + R(0, 2), 180 + R(-12, 12), R(1.2f, 1.5f));
        for (int k = 0; k < 16; k++) { float a = k * 22.5f + R(-6, 6); if (a is > 345 or < 15) continue; var p = Quaternion.Euler(0, a, 0) * Vector3.forward * R(88, 112); if (p.z > 40) continue; C(p.x, p.z, a + 180, R(3.4f, 5.2f), false); }
    }
    // ---------- the valley behind the gate ----------
    static readonly Vector2 Mid = new(0, 172), Wide = new(100, 112), Track = new(62, 74);
    static readonly (string sign, string name, float x, float z, float flat)[] Places = { ("SignRace", "Скачки", -7, 90, 12), ("SignRange", "Тир", -28, 143, 18), ("SignRanch", "Ранчо", 27, 148, 20), ("SignCamp", "Лагерь", -23, 203, 12), ("SignWell", "Оазис", 23, 206, 11) };
    static readonly Vector2[] Hidden = { new(-84, 208), new(85, 128), new(9, 270) };
    /// 1 on the border of an oval, less inside.
    static float Oval(float x, float z, Vector2 r) => new Vector2((x - Mid.x) / r.x, (z - Mid.y) / r.y).magnitude;
    static float Height(float x, float z)
    {
        float town = Mathf.Max(Mathf.Abs(x) - 29, Mathf.Abs(z) - 54), gorge = z is > 0 and < 90 ? Mathf.Abs(x) - 9 : 99, o = Oval(x, z, Wide), e = Mathf.Min(town, Mathf.Min(gorge, (o - 1) * 100)), k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(e / 22)), h = k * (1.2f + 3.5f * Mathf.PerlinNoise(x * .04f + 9, z * .04f + 4));
        if (o > 1) return h; float m = Mathf.SmoothStep(0, 1, (1 - o) * 7) * Mathf.SmoothStep(0, 1, (z - 88) / 20); foreach (var p in Places) m *= Mathf.SmoothStep(0, 1, (Vector2.Distance(new(x, z), new(p.x, p.z)) - p.flat) / 14); foreach (var p in Hidden) m *= Mathf.SmoothStep(0, 1, (Vector2.Distance(new(x, z), p) - 3) / 9);
        return h + m * 4.2f * Mathf.Clamp01(Mathf.PerlinNoise(x * .024f + 31, z * .024f + 17) * 1.5f - .3f);
    }
    static Valley Dale()
    {
        Vector3 On(float x, float z, float up = 0) => new(x, Height(x, z) + up, z); var v = new GameObject("Valley").AddComponent<Valley>(); var pots = new List<JoltProp>();
        Vector3 Rim(float a, float k) => new(Mid.x + Mathf.Sin(a * Mathf.Deg2Rad) * Wide.x * k, 0, Mid.y + Mathf.Cos(a * Mathf.Deg2Rad) * Wide.y * k); float Out(float a) { var t = Rim(a + 1, 1) - Rim(a - 1, 1); return Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg - 90; }
        void Rock(Vector3 p, float yaw, float s) { if (p.z < 60 + s * 10 && Mathf.Abs(p.x) < 40 + s * 10) return; Put("namaqualand_cliff_02", p + Vector3.down * s, yaw, s); }   // the town lies inside the southern end of the ring: no rock there
        void Wall(Vector3 at, float yaw, Vector3 size) { var c = new GameObject("Wall").AddComponent<BoxCollider>(); c.transform.SetParent(art); c.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); c.size = size; }
        for (float a = 18; a < 343; a += 13) Rock(Rim(a + R(-2, 2), 1.06f), Out(a) + 180 + R(-8, 8), R(1.9f, 2.6f)); for (float a = 30; a < 331; a += 22) Rock(Rim(a + R(-4, 4), 1.36f), Out(a) + 180, R(4, 5.4f));
        foreach (int s in new[] { -1, 1 }) { var side = Put("namaqualand_cliff_02", new(s * 13, -1.3f, 61), s * -90, .95f); var q = Box(side); side.transform.position += new Vector3(s > 0 ? 7.6f - q.min.x : -7.6f - q.max.x, 0, 61 - q.center.z); Put("namaqualand_cliff_02", new(s * 47, -1.4f, 76), s * -14, 1.7f); var o = Put("namaqualand_cliff_02", new(s * 22, -1.4f, 68), R(-6, 6), 1.35f); var b = Box(o); o.transform.position += Vector3.right * (s > 0 ? 9 - b.min.x : -9 - b.max.x); Wall(new(s * 20, 5, 64), 0, new(23, 12, 13)); }
        for (int k = 0; k < 48; k++) { float a = k * 7.5f; var p = Rim(a, 1); if (p.z < 80 && Mathf.Abs(p.x) < 12) continue; Wall(p + Vector3.up * 6, Out(a), new(2, 16, 15.5f)); }
        v.places = Places.Select(p => { var o = Put(p.sign, On(p.x, p.z), 180); var c = o.AddComponent<CapsuleCollider>(); c.radius = .1f / o.transform.lossyScale.x; c.height = 5 / o.transform.lossyScale.x; return o.transform; }).ToArray(); v.names = Places.Select(p => p.name).ToArray();
        // the race: eight flags around the valley
        v.flags = Enumerable.Range(0, 8).Select(k => { float a = (180 + k * 45) * Mathf.Deg2Rad, x = Mid.x + Mathf.Sin(a) * Track.x, z = Mid.y + Mathf.Cos(a) * Track.y; return Put("Flag", On(x, z), R(60, 120)).transform; }).ToArray();
        // the range: pots on crates, a rail to stand at
        float crate = Box(Load<GameObject>("Assets/Art/Props/wooden_crate_01.fbx")).size.y; int n = 0; foreach (var (x, z, high) in new[] { (-34f, 141f, 1), (-30f, 141f, 1), (-26f, 141f, 1), (-22f, 141f, 1), (-33f, 146f, 2), (-28f, 146f, 1), (-23f, 146f, 2), (-31f, 151f, 2), (-25f, 151f, 2) })
        { for (int q = 0; q < high; q++) Put("wooden_crate_01", new(x, q * crate, z), R(-12, 12), 1, 1); pots.Add(Put("ceramic_vase_01", new(x, high * crate + .005f, z), R(0, 360), n++ % 2 == 0 ? 1 : .8f, 4).GetComponent<JoltProp>()); }
        for (float x = -36; x < -21; x += 2.2f) if (Mathf.Abs(x + 28) > 1.6f) Put("Fence", new(x, 0, 133), 0, 1, 1); Put("wooden_crate_02", new(-37, 0, 130.5f), 10, 1, 3); Put("wine_barrel_01", new(-19.5f, 0, 130.5f), 0, 1, 4); v.pots = pots.ToArray();
        // the ranch: a stable, a tank, a paddock with two horses
        Put("Stable", new(38, 0, 148), -90, 1, 2); Put("WaterTower", new(39, 0, 161.5f), 0, 1, 2).name = "Tank"; for (float x = 17; x < 31; x += 2.2f) { Put("Fence", new(x, 0, 159), 0, 1, 1); Put("Fence", new(x, 0, 139), 0, 1, 1); } for (float z = 139; z < 158; z += 2.2f) Put("Fence", new(16, 0, z + 1.1f), 90, 1, 1);
        foreach (var (x, z, yaw, coat, tint) in new[] { (22f, 145f, 35f, "Sand", new Color(1f, .92f, .72f)), (25f, 153f, 200f, "Bay", Color.white) }) { var h = Steed(new(x, 0, z), yaw, coat, tint); h.gameObject.layer = 0; var b = h.gameObject.AddComponent<BoxCollider>(); b.center = new(0, .95f, 0); b.size = new(.75f, 1.9f, 2.2f); }
        for (int k = 0; k < 3; k++) Put("wine_barrel_01", new(33.5f, 0, 140.5f + k * .8f), R(0, 180), 1, 4); Put("wooden_crate_01", new(34, 0, 156.5f), 12, 1, 3);
        // the camp and the oasis
        Put("Tent", new(-28, 0, 207), 150, 1, 1); Put("Tent", new(-18.5f, 0, 208), 205, 1, 1); var fire = Put("Campfire", new(-23, 0, 204.5f + 2), 0, 1, 1); v.fires = new[] { fire.transform }; Lamp(new(-23, 1, 206.5f), 9, 11).color = new(1, .5f, .2f); foreach (var (x, z, a) in new[] { (-25.2f, 205.4f, 60f), (-20.8f, 205.4f, -50f) }) Put("wooden_crate_02", new(x, 0, z), a, 1, 3); Put("wooden_bucket_01", new(-21.5f, 0, 208), 0, 1, 4); Put("wicker_basket_01", new(-26, 0, 208.6f), 0);
        Put("Well", new(23, 0, 209), 20, 1, 1); for (int k = 0; k < 7; k++) { float a = k * 51 + R(-9, 9); var p = new Vector3(23, 0, 209) + Quaternion.Euler(0, a, 0) * Vector3.forward * R(5.5f, 8.5f); if (p.z < 205 && Mathf.Abs(p.x - 23) < 3) continue; Put("quiver_tree_02", On(p.x, p.z), R(0, 360), R(2.4f, 3.6f)); } for (int k = 0; k < 14; k++) { var p = new Vector3(23, 0, 209) + Quaternion.Euler(0, R(0, 360), 0) * Vector3.forward * R(2.6f, 8); Put("wild_rooibos_bush", On(p.x, p.z, -.03f), R(0, 360), R(.9f, 1.8f)); }
        // three chests behind rocks, away from the track
        v.chests = Hidden.Select(p => { var c = Put("Chest", On(p.x, p.y), Mathf.Atan2(Mid.x - p.x, Mid.y - p.y) * Mathf.Rad2Deg, 1, 1); var d = (p - Mid).normalized; foreach (var (a, b, s) in new[] { (-4.2f, 1.2f, 1.5f), (-4.4f, -2.2f, 1.2f), (-3.9f, 4.2f, 1.1f) }) { var q = p + d * a + new Vector2(-d.y, d.x) * b; Put("namaqualand_boulder_02", On(q.x, q.y, -.2f), R(0, 360), s, 1); } return c.transform; }).ToArray();
        // plants and stones, never on the track or on a place
        int got = 0; for (int k = 0; k < 3000 && got < 300; k++)
        {
            float x = R(-97, 97), z = R(76, 282), o = Oval(x, z, Wide), t = R(0, 1); if (o > .95f || Mathf.Abs(Oval(x, z, Track) - 1) < .10f || Mathf.Abs(x) < 8 && z < 100 || Places.Any(p => Vector2.Distance(new(x, z), new(p.x, p.z)) < p.flat + 1) || Hidden.Any(p => Vector2.Distance(new(x, z), p) < 6)) continue; got++; bool edge = o > .82f;
            if (t < .5f) Put("wild_rooibos_bush", On(x, z, -.05f), R(0, 360), R(1.1f, 2.1f)); else if (t < .66f) Put("namaqualand_boulders_01", On(x, z, -.08f), R(0, 360), R(.6f, 1.6f)); else if (t < .80f) Put("quiver_tree_02", On(x, z, -.03f), R(0, 360), R(2, 3.4f)); else if (t < .88f) Put(edge ? "namaqualand_boulder_05" : "namaqualand_boulder_02", On(x, z, -.25f), R(0, 360), R(1, edge ? 2.6f : 1.5f), 1); else Put("namaqualand_stones_01", On(x, z, -.03f), R(0, 360), R(.8f, 1.6f));
        }
        return v;
    }
    static void Street()
    {
        bool Free(float x, float z) => Mathf.Abs(x) > 5.2f && !(Mathf.Abs(x) < 20 && z > -37 && z < 41) && Mathf.Abs(x) < 29 && !Spots().Any(s => Vector2.Distance(new(s.pos.x, s.pos.z), new(x, z)) < 2.2f) && Vector2.Distance(new(x, z), new(CageAt.x, CageAt.z)) > 4;
        int n = 0; for (int k = 0; k < 900 && n < 120; k++) { float x = R(-29, 29), z = R(-50, 54); if (!Free(x, z)) continue; n++; float t = R(0, 1); bool edge = Mathf.Abs(x) > 25 || z < -46 || z > 49; if (t < .5f) Put("wild_rooibos_bush", new(x, -.03f, z), R(0, 360), R(1.1f, 1.9f)); else if (t < .68f) Put("namaqualand_boulders_01", new(x, -.05f, z), R(0, 360), R(.6f, 1.5f)); else if (t < .8f && edge) Put("namaqualand_boulder_02", new(x, -.15f, z), R(0, 360), R(.8f, 1.5f), 1); else if (t < .9f && edge) Put("quiver_tree_02", new(x, 0, z), R(0, 360), R(2, 3.2f), 0); else Put("namaqualand_stones_01", new(x, -.02f, z), R(0, 360), R(.8f, 1.5f)); }
        foreach (var h in Houses) for (int k = 0; k < 5; k++) { float z = h.z + R(-.5f, .5f) * h.w; Put(k % 2 == 0 ? "wild_rooibos_bush" : "namaqualand_stones_01", new(h.side * (Edge - 2.6f - R(0, .5f)), -.02f, z), R(0, 360), R(.5f, 1)); } foreach (var (x, z) in new[] { (-21f, 41f), (15f, 43f), (-12.5f, -41f), (14f, -42f), (24.5f, -20f), (-25f, 2f) }) Put("quiver_tree_02", new(x, 0, z), R(0, 360), R(2.4f, 3.4f), 0); Put("dead_quiver_trunk", new(9.5f, 0, 44), 40, 1.5f);
    }
    static void Ground()
    {
        const int N = 513; const float S = 520; var at = new Vector3(-S / 2, 0, 120 - S / 2); var d = new TerrainData { heightmapResolution = N, size = new Vector3(S, 14, S), alphamapResolution = 1024, baseMapResolution = 2048 }; var h = new float[N, N];
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { h[y, x] = Mathf.Clamp01(Height(x / (N - 1f) * S + at.x, y / (N - 1f) * S + at.z) / 14f); } d.SetHeights(0, 0, h);
        TerrainLayer L(string n, float size, Color tint) { var p = $"Assets/Art/Ground/{n}.terrainlayer"; AssetDatabase.DeleteAsset(p); var l = new TerrainLayer { diffuseTexture = Load<Texture2D>($"Assets/Art/Ground/{n}_b.jpg"), normalMapTexture = Load<Texture2D>($"Assets/Art/Ground/{n}_n.jpg"), tileSize = Vector2.one * size, normalScale = 1.1f, smoothness = .06f, diffuseRemapMax = tint }; AssetDatabase.CreateAsset(l, p); return l; }
        AssetDatabase.DeleteAsset("Assets/Art/Ground/Town.asset"); AssetDatabase.CreateAsset(d, "Assets/Art/Ground/Town.asset"); d.terrainLayers = new[] { L("red_laterite_soil_stones", 3.4f, new(.98f, 1.0f, .98f)), L("sandy_gravel_02", 2.8f, new(.72f, .70f, .66f)) }; int A = d.alphamapResolution; var a = new float[A, A, 2];
        for (int y = 0; y < A; y++) for (int x = 0; x < A; x++) { float wx = x / (A - 1f) * S + at.x, wz = y / (A - 1f) * S + at.z, road = Mathf.Max(wz < 100 ? 1 - Mathf.Clamp01((Mathf.Abs(wx + Mathf.Sin(wz * .09f) * .9f) - 3.2f) / 2.6f) : 0, 1 - Mathf.Clamp01((Mathf.Abs(Oval(wx, wz, Track) - 1) * 68 - 2.6f) / 2.6f)), n = Mathf.PerlinNoise(wx * .13f + 3, wz * .13f + 7), m = Mathf.PerlinNoise(wx * .6f, wz * .6f); float k = Mathf.Clamp01(road * .85f + (n - .5f) * 1.5f + (m - .5f) * .6f); a[y, x, 0] = 1 - k; a[y, x, 1] = k; } d.SetAlphamaps(0, 0, a);
        var t = Terrain.CreateTerrainGameObject(d); t.transform.position = at; var tr = t.GetComponent<Terrain>(); var tm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Mat/Terrain.mat"); if (!tm) { tm = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")); AssetDatabase.CreateAsset(tm, "Assets/Art/Mat/Terrain.mat"); } tr.materialTemplate = tm; tr.basemapDistance = 2000; tr.heightmapPixelError = 4; tr.drawInstanced = true; tr.shadowCastingMode = ShadowCastingMode.Off; AssetDatabase.SaveAssets();
    }
    static void Light()
    {
        var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.color = new(1, .90f, .76f); sun.intensity = 2.7f; sun.shadows = LightShadows.Soft; sun.shadowStrength = .93f; sun.transform.rotation = Quaternion.LookRotation(-new Vector3(-.62f, .78f, -.35f)); RenderSettings.sun = sun;
        var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Mat/Sky.mat"); if (!sky) { sky = new Material(Shader.Find("Skybox/Panoramic")); AssetDatabase.CreateAsset(sky, "Assets/Art/Mat/Sky.mat"); } sky.SetTexture("_MainTex", Load<Texture2D>("Assets/Art/Sky/kloppenheim_06_puresky_4k.hdr")); sky.SetFloat("_Rotation", 158); sky.SetFloat("_Exposure", .68f); sky.SetColor("_Tint", new(.50f, .50f, .52f)); EditorUtility.SetDirty(sky); RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new(.88f, .93f, 1.08f); RenderSettings.ambientEquatorColor = new(.84f, .78f, .74f); RenderSettings.ambientGroundColor = new(.60f, .48f, .40f); RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .0036f; RenderSettings.fogColor = new(.80f, .74f, .68f);
        var rp = new GameObject("Reflections").AddComponent<ReflectionProbe>(); rp.mode = ReflectionProbeMode.Realtime; rp.refreshMode = ReflectionProbeRefreshMode.OnAwake; rp.size = new(140, 60, 160); rp.resolution = 128; rp.transform.position = new(0, 3, -4); rp.intensity = .9f;
        var v = new GameObject("Look").AddComponent<Volume>(); v.isGlobal = true; const string P = "Assets/Settings/Look.asset"; AssetDatabase.DeleteAsset(P); var pr = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(pr, P); v.sharedProfile = pr; T Fx<T>() where T : VolumeComponent { var c = pr.Add<T>(); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, pr); return c; }
        Fx<Tonemapping>().mode.Override(TonemappingMode.ACES); var b = Fx<Bloom>(); b.threshold.Override(1.05f); b.intensity.Override(.32f); b.scatter.Override(.68f); b.tint.Override(new(1, .9f, .8f)); var c = Fx<ColorAdjustments>(); c.postExposure.Override(.35f); c.contrast.Override(12); c.saturation.Override(2); var vg = Fx<Vignette>(); vg.intensity.Override(.10f); vg.smoothness.Override(.5f); vg.color.Override(new(.10f, .07f, .12f));
        var s = Fx<ShadowsMidtonesHighlights>(); s.shadows.Override(new(.94f, .97f, 1.1f, .02f)); s.highlights.Override(new(1.05f, 1, .93f, 0)); AssetDatabase.SaveAssets();
    }
    static Material Fx(string n, Color c, bool add, bool lit = false)
    {
        var m = Art.Mat("Fx_" + n, c, .9f, 0, lit ? "Universal Render Pipeline/Lit" : "Universal Render Pipeline/Particles/Unlit"); m.SetTexture("_BaseMap", Load<Texture2D>($"Assets/Art/Fx/{n}.png")); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", add ? 2 : 0); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)(add ? BlendMode.One : BlendMode.OneMinusSrcAlpha)); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; return m;
    }
    static void Interface(Hero hero)
    {
        var s = new GameObject("Show").AddComponent<CraftedShow>(); s.clips = Directory.GetFiles("Assets/Sound", "*", SearchOption.AllDirectories).Where(f => f.EndsWith(".ogg") || f.EndsWith(".wav")).Select(f => Load<AudioClip>(f.Replace('\\', '/'))).ToArray(); s.glow = Fx("glow", new Color(2.6f, 2.6f, 2.6f), true); s.dust = Fx("dust", Color.white, false); s.oil = Fx("oil", new(.03f, .025f, .03f), false, true);
        var bm = new Material(s.glow) { name = "Fx_beam" }; bm.SetTexture("_BaseMap", null); bm.SetColor("_BaseColor", new Color(.5f, 4.5f, 4)); AssetDatabase.DeleteAsset("Assets/Art/Mat/Fx_beam.mat"); AssetDatabase.CreateAsset(bm, "Assets/Art/Mat/Fx_beam.mat"); s.beam = bm;
        s.plank = Load<GameObject>("Assets/Art/Plank.prefab"); s.plate = Load<GameObject>("Assets/Art/Plate.prefab"); s.flash = new GameObject("Flash").AddComponent<Light>(); s.flash.type = LightType.Point; s.flash.range = 9;
        s.titleAt = new GameObject("TitleView").transform; s.titleAt.position = new(2.2f, 1.75f, -33.2f); s.titleAt.rotation = Quaternion.LookRotation(new Vector3(-.9f, 2.1f, 10) - s.titleAt.position); hero.transform.SetPositionAndRotation(new(2.75f, .05f, -30.85f), Quaternion.Euler(0, 200, 0));   // on the title the hunter looks at the player
        const string P = "Assets/UI/Panel.asset"; var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(P); if (!ps) { ps = ScriptableObject.CreateInstance<PanelSettings>(); AssetDatabase.CreateAsset(ps, P); } ps.themeStyleSheet = Load<ThemeStyleSheet>("Assets/UI/Theme.tss"); ps.scaleMode = PanelScaleMode.ScaleWithScreenSize; ps.referenceResolution = new(1920, 1080); ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight; ps.match = .5f; EditorUtility.SetDirty(ps);
        var u = new GameObject("Hud"); var doc = u.AddComponent<UIDocument>(); doc.panelSettings = ps; doc.visualTreeAsset = Load<VisualTreeAsset>("Assets/UI/Hud.uxml"); var hud = u.AddComponent<Hud>(); hud.doc = doc; hud.show = s; s.hud = hud; AssetDatabase.SaveAssets();
    }
}

public static class Build
{
    public static void Run()
    {
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x); PlayerSettings.defaultScreenWidth = 1920; PlayerSettings.defaultScreenHeight = 1080; PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        var r = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, "Build/FakeFaces.exe", BuildTarget.StandaloneWindows64, BuildOptions.None); Debug.Log($"BUILD {r.summary.result} errors {r.summary.totalErrors} size {r.summary.totalSize / 1048576} MB in {r.summary.totalTime.TotalSeconds:0}s");
    }
    public static void Full() { World.All(); Run(); }
    public static void Quick() { World.JustCrafted(); Run(); }
}
