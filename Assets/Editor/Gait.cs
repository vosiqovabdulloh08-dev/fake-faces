using System.Linq; using UnityEditor; using UnityEngine;

/// Compares a clip on its own skeleton with the same clip on our people: prints joint angles in degrees.
public static class Gait
{
    static readonly (string n, HumanBodyBones a, HumanBodyBones b)[] Bones = {
        ("spine", HumanBodyBones.Hips, HumanBodyBones.Neck), ("neck", HumanBodyBones.Neck, HumanBodyBones.Head), ("shoulderL", HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm), ("upperarmL", HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm), ("forearmL", HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand),
        ("upperarmR", HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm), ("forearmR", HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand), ("thighL", HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg), ("shinL", HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot), ("footL", HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes) };
    public static void Compare()
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Motion/Human.fbx").OfType<AnimationClip>().ToDictionary(c => c.name);
        foreach (var who in new[] { "Assets/Art/Motion/Rest.fbx", "Assets/Art/Motion/Human.fbx", "Assets/Art/Hero/Hero.fbx", "Assets/Art/People/Karim.fbx", "Assets/Art/People/Anna.fbx" })
        {
            var o = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(who)); var an = o.GetComponent<Animator>(); if (!an || !an.avatar) { Debug.Log("NOTE no avatar " + who); continue; }
            string P(string label) { var root = o.transform; return $"NOTE {System.IO.Path.GetFileNameWithoutExtension(who)} {label}: " + string.Join("  ", Bones.Select(b => { var x = an.GetBoneTransform(b.a); var y = an.GetBoneTransform(b.b); if (!x || !y) return b.n + " -"; var d = root.InverseTransformDirection((y.position - x.position).normalized); return $"{b.n} fwd{Mathf.Asin(d.z) * Mathf.Rad2Deg:0} side{Mathf.Asin(d.x) * Mathf.Rad2Deg:0} up{Mathf.Asin(d.y) * Mathf.Rad2Deg:0}"; })); }
            Debug.Log(P("bind")); foreach (var c in new[] { "real-still", "real-b", "real-slow", "real-run" }) foreach (var t in new[] { .25f, .5f }) { clips[c].SampleAnimation(o, t * clips[c].length); Debug.Log(P($"{c}@{t}")); }
            var h = an.avatar.humanDescription; Debug.Log($"NOTE {who} arm twist {h.upperArmTwist} stretch {h.armStretch} feet {h.feetSpacing}");
        }
    }
    /// Knee bend and hip height of every clip on the hero's own skeleton, without the game: what the feet would do with no correction.
    public static void Knees()
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Motion/Human.fbx").OfType<AnimationClip>().ToDictionary(c => c.name); foreach (var who in new[] { "Hero/Hero", "People/Jack", "People/Vera" })
        {
            var o = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/{who}.fbx")); var an = o.GetComponent<Animator>(); Transform B(HumanBodyBones b) => an.GetBoneTransform(b); float K(HumanBodyBones u, HumanBodyBones l, HumanBodyBones f) => 180 - Vector3.Angle(B(u).position - B(l).position, B(f).position - B(l).position); string S() => $"knees {K(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot):0}/{K(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot):0} hips {B(HumanBodyBones.Hips).position.y:0.000} feet {B(HumanBodyBones.LeftFoot).position.y:0.000}/{B(HumanBodyBones.RightFoot).position.y:0.000}";
            Debug.Log($"NOTE knees {who} rest {S()}"); foreach (var c in new[] { "real-still", "real-still2", "real-still3", "real-b", "real-a", "real-man", "real-jog", "idle-a", "idle-subtle" }) foreach (var t in new[] { 0f, .25f, .5f, .75f }) { clips[c].SampleAnimation(o, t * clips[c].length); Debug.Log($"NOTE knees {who} {c}@{t:0.00} {S()}"); } Object.DestroyImmediate(o);
        }
    }
    /// How fast the planted foot travels backwards in every walking clip on our bodies: the speed at which the feet do not slide.
    public static void Strides()
    {
        Pace.Clear(); var clips = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Motion/Human.fbx").OfType<AnimationClip>().ToDictionary(c => c.name);
        foreach (var who in new[] { "Hero/Hero", "People/Karim", "People/Jack", "People/Samuel", "People/Boris", "People/Timur", "People/Anna", "People/Leila", "People/Grace", "People/Vera" })
        {
            var o = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/{who}.fbx")); var an = o.GetComponent<Animator>(); var n = who.Split('/')[1]; var line = "";
            foreach (var c in clips.Values.Where(c => c.name.StartsWith("walk") || c.name.StartsWith("real-") || c.name is "jog" or "sprint").OrderBy(c => c.name)) { Pace[(n, c.name)] = Stride(o, an, c); line += $" {c.name}:{Pace[(n, c.name)]:0.00}"; }
            Debug.Log($"NOTE stride {n}{line}"); Object.DestroyImmediate(o);
        }
    }
    public static readonly System.Collections.Generic.Dictionary<(string, string), float> Pace = new();
    static float Stride(GameObject o, Animator an, AnimationClip c) => Stride(o, new[] { an.GetBoneTransform(HumanBodyBones.LeftToes), an.GetBoneTransform(HumanBodyBones.RightToes) }, c);
    public static float Stride(GameObject o, Transform[] toe, AnimationClip c)
    {
        const int N = 120; var p = new Vector3[toe.Length, N + 1];
        for (int i = 0; i <= N; i++) { c.SampleAnimation(o, c.length * i / N); for (int f = 0; f < toe.Length; f++) p[f, i] = o.transform.InverseTransformPoint(toe[f].position); }
        var v = new System.Collections.Generic.List<float>(); for (int f = 0; f < toe.Length; f++) { float low = Enumerable.Range(0, N + 1).Min(i => p[f, i].y); for (int i = 0; i < N; i++) if (p[f, i].y < low + .02f && p[f, i + 1].y < low + .02f) { float s = (p[f, i].z - p[f, i + 1].z) / (c.length / N); if (s > .1f) v.Add(s); } }
        v.Sort(); return v.Count > 0 ? v[v.Count / 2] : 1;
    }
}
