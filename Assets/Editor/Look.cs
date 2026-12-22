using System.Linq; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

/// Pictures of the people in their clips without building the game: Shots/look_*.png. Needs a built Crafted scene for the gun.
public static class Look
{
    public static void Hero() => Sheet("Hero", new[] { "real-still", "real-b", "real-jog", "pistol-idle-aim" }, 3);
    public static void People() { foreach (var n in new[] { "Karim", "Jack", "Samuel", "Boris", "Timur", "Anna", "Leila", "Grace", "Vera" }) Sheet(n, new[] { "real-still2", "real-jog" }, 3); }
    /// One wall under different contact-shadow settings: Shots/ao_*.png. The asset gets its own values back.
    public static void Wall()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Crafted.unity"); var main = Object.FindFirstObjectByType<Hero>().cam; var c = new GameObject("c").AddComponent<Camera>(); c.CopyFrom(main); var d = c.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); d.SetRenderer(1); d.renderPostProcessing = true; c.fieldOfView = 58; c.transform.position = new(2, 1.7f, 4); c.transform.LookAt(new Vector3(-8, 2.4f, 1));
        var rt = new RenderTexture(1920, 1080, 24); c.targetTexture = rt; var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false); var f = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>("Assets/Settings/Crafted.asset").rendererFeatures[0]; var s = new SerializedObject(f); var it = s.FindProperty("m_Settings"); var end = it.GetEndProperty(); var line = ""; while (it.NextVisible(true) && !SerializedProperty.EqualContents(it, end)) line += it.name + " "; Debug.Log("NOTE ao fields " + line);
        var views = new System.Collections.Generic.List<(string, Vector3, Vector3)> { ("", new(2, 1.7f, 4), new(-8, 2.4f, 1)) }; foreach (var who in new[] { "Boris", "Hero" }) { var b = Object.FindObjectsByType<RealBody>(FindObjectsSortMode.None).First(x => x.transform.parent.name == who).transform; views.Add((who + "_", b.position + b.forward * 2.1f + b.right * .5f + Vector3.up * 1.6f, b.position + Vector3.up * 1.2f)); }
        void Set(string n, float v) { var p = s.FindProperty("m_Settings." + n); if (p == null) return; if (p.propertyType == SerializedPropertyType.Float) p.floatValue = v; else if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = (int)v; else p.intValue = (int)v; }
        foreach (var (name, set) in new (string, (string, float)[])[] { ("base", new (string, float)[0]), ("base2", new (string, float)[0]), ("gauss", new[] { ("BlurQuality", 1f) }), ("kawase", new[] { ("BlurQuality", 2f) }), ("depth", new[] { ("Source", 0f) }), ("depthhigh", new[] { ("Source", 0f), ("NormalSamples", 2f) }), ("depthgauss", new[] { ("Source", 0f), ("BlurQuality", 1f) }), ("soft", new[] { ("Intensity", .7f) }), ("softgauss", new[] { ("Intensity", .9f), ("BlurQuality", 1f) }), ("gtao", new[] { ("Mode", 2f) }), ("off", new[] { ("Intensity", 0f) }) })
        {
            var keep = JsonUtility.ToJson(f); foreach (var (n, v) in set) Set(n, v); s.ApplyModifiedPropertiesWithoutUndo(); f.Create(); foreach (var (view, from, to) in views) { c.transform.position = from; c.transform.LookAt(to); c.fieldOfView = view == "" ? 58 : 32; for (int i = 0; i < 3; i++) c.Render(); RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); t.Apply(); System.IO.File.WriteAllBytes($"Shots/ao_{view}{name}.png", t.EncodeToPNG()); } JsonUtility.FromJsonOverwrite(keep, f); s.Update();
        }
        Debug.Log("NOTE ao done");
    }
    public static void Count()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Crafted.unity"); Debug.Log($"NOTE skinning {PlayerSettings.meshDeformation} static batching, graphics jobs {PlayerSettings.graphicsJobs} mt {PlayerSettings.GetMobileMTRendering(UnityEditor.Build.NamedBuildTarget.Standalone)}");
        foreach (var b in Object.FindObjectsByType<RealBody>(FindObjectsSortMode.None)) Debug.Log($"NOTE tris {b.transform.parent.name}: " + string.Join(", ", b.GetComponentsInChildren<SkinnedMeshRenderer>().Select(r => $"{r.name} {r.sharedMesh.triangles.Length / 3} v{r.sharedMesh.vertexCount} s{r.sharedMesh.subMeshCount}")));
        var h = Object.FindFirstObjectByType<Horse>(); Debug.Log("NOTE tris Horse: " + string.Join(", ", h.GetComponentsInChildren<SkinnedMeshRenderer>().Select(r => $"{r.name} {r.sharedMesh.triangles.Length / 3} v{r.sharedMesh.vertexCount}")));
    }
    static void Sheet(string who, string[] names, int n)
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Crafted.unity"); var clips = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Motion/Human.fbx").OfType<AnimationClip>().ToDictionary(c => c.name); var src = Object.FindObjectsByType<RealBody>(FindObjectsSortMode.None).First(b => b.transform.parent.name == who);
        var o = Object.Instantiate(src.gameObject); o.transform.SetPositionAndRotation(new(0, .02f, -34), Quaternion.Euler(0, 200, 0)); src.transform.parent.gameObject.SetActive(false); var an = o.GetComponent<Animator>(); var c = new GameObject("c").AddComponent<Camera>(); c.fieldOfView = 26; c.nearClipPlane = .1f; var rt = new RenderTexture(420, 640, 24) { antiAliasing = 4 }; c.targetTexture = rt; var all = new Texture2D(420 * n * 3, 640 * names.Length, TextureFormat.RGB24, false);
        foreach (var r in o.GetComponentsInChildren<SkinnedMeshRenderer>()) r.forceMatrixRecalculationPerRender = true;
        for (int k = 0; k < names.Length; k++) for (int i = 0; i < n; i++)
        {
            o.transform.SetPositionAndRotation(new(0, .02f, -34), Quaternion.Euler(0, 200, 0)); clips[names[k]].SampleAnimation(o, clips[names[k]].length * i / n); o.transform.SetPositionAndRotation(new(0, .02f, -34), Quaternion.Euler(0, 200, 0)); float room = who == "Hero" ? 3 : 8; var l = an.GetBoneTransform(HumanBodyBones.LeftUpperArm); var r = an.GetBoneTransform(HumanBodyBones.RightUpperArm); l.rotation = Quaternion.AngleAxis(-room, o.transform.forward) * l.rotation; r.rotation = Quaternion.AngleAxis(room, o.transform.forward) * r.rotation;
            for (int s = 0; s < 3; s++) { var at = o.transform.position + Vector3.up * .92f; c.transform.position = at + (s == 0 ? o.transform.forward : s == 1 ? -o.transform.right : -o.transform.forward) * 4.4f + Vector3.up * .15f; c.transform.LookAt(at); c.Render(); RenderTexture.active = rt; all.ReadPixels(new Rect(0, 0, 420, 640), (i * 3 + s) * 420, (names.Length - 1 - k) * 640); }
        }
        all.Apply(); System.IO.Directory.CreateDirectory("Shots"); System.IO.File.WriteAllBytes($"Shots/look_{who}.png", all.EncodeToPNG()); Debug.Log("NOTE look " + who);
    }
}
