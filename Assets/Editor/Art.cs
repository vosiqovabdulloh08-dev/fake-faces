using System; using System.IO; using System.Linq; using System.Collections.Generic; using UnityEditor; using UnityEngine;

/// Import rules for everything that ship.py exports, and materials from its json files.
public class ArtRules : AssetPostprocessor
{
    public override uint GetVersion() => 10;   // raise after changing a rule, so Unity imports everything again
    static bool Human(string p) => p.Contains("/People/") || p.Contains("/Hero/") || p.Contains("/Motion/");
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Art/")) return;
        var t = (TextureImporter)assetImporter; var n = Path.GetFileNameWithoutExtension(assetPath);
        if (n.EndsWith("_n")) t.textureType = TextureImporterType.NormalMap; else if (n.EndsWith("_m")) t.sRGBTexture = false;
        if (assetPath.EndsWith(".hdr")) { t.maxTextureSize = 4096; t.mipmapEnabled = false; t.wrapModeV = TextureWrapMode.Clamp; return; }
        t.alphaIsTransparency = n.EndsWith("_b") || assetPath.Contains("/Fx/"); t.maxTextureSize = assetPath.Contains("/Hero/") ? 4096 : 2048; t.anisoLevel = 9; t.mipmapEnabled = true; t.streamingMipmaps = false;
        t.mipMapsPreserveCoverage = (assetPath.Contains("/People/") || n.Contains("alpha") || n.StartsWith("Image_")) && n.EndsWith("_b"); t.alphaTestReferenceValue = .4f;
    }
    void OnPreprocessAudio()
    {   // nothing is read from the disk in the middle of the game: long music streams, everything else waits in memory
        var a = (AudioImporter)assetImporter; bool music = new System.IO.FileInfo(assetPath).Length > 600000; var s = a.defaultSampleSettings; s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad; s.preloadAudioData = !music; a.defaultSampleSettings = s; a.loadInBackground = false;
    }
    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith("Assets/Art/")) return;
        var m = (ModelImporter)assetImporter; m.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; m.importCameras = m.importLights = false; m.importBlendShapes = false; m.generateMeshLods = true;   // far things are drawn with fewer triangles
        m.isReadable = assetPath.Contains("/Town/"); m.meshCompression = ModelImporterMeshCompression.Off; m.addCollider = false; bool beast = assetPath.Contains("/Animals/"); m.importAnimation = assetPath.Contains("/Motion/") || beast;
        m.animationType = Human(assetPath) ? ModelImporterAnimationType.Human : beast ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None; if (Human(assetPath)) { m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; m.skinWeights = ModelImporterSkinWeights.Standard; m.optimizeGameObjects = false; }
        if (assetPath.EndsWith("/Human.fbx")) { const string rest = "Assets/Art/Motion/Rest.fbx"; context.DependsOnArtifact(rest); m.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; m.sourceAvatar = AssetDatabase.LoadAllAssetsAtPath(rest).OfType<Avatar>().FirstOrDefault(); if (!m.sourceAvatar) Debug.Log("NOTE no rest avatar"); }
        if (assetPath.Contains("/Town/")) m.generateSecondaryUV = false;
    }
    void OnPreprocessAnimation()
    {
        var m = (ModelImporter)assetImporter; var loops = new[] { "idle", "walk", "run", "jog", "sprint", "strafe", "dizzy", "hammering", "consume", "kneeling", "sitting", "tired", "knock", "greeting", "chop", "real" };
        m.clipAnimations = m.defaultClipAnimations.Select(c => { c.name = c.name.Split('|').Last(); c.loopTime = c.loopPose = assetPath.Contains("/Animals/") || loops.Any(l => c.name.StartsWith(l) || c.name.EndsWith(l)); c.lockRootRotation = c.lockRootHeightY = true; c.lockRootPositionXZ = true; c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = true; return c; }).ToArray();
    }
}

public static class Art
{
    [Serializable] class M { public string name, @base, normal, mask; public float[] color, glow; public float metal, smooth; public bool cut; }
    [Serializable] class Ms { public M[] mats; }
    static T Load<T>(string p) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(p);
    public static Material Mat(string name, Color c, float smooth = .2f, float metal = 0, string shader = "Universal Render Pipeline/Lit")
    {
        var p = $"Assets/Art/Mat/{name}.mat"; var m = Load<Material>(p); if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, p); }
        m.shader = Shader.Find(shader); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); EditorUtility.SetDirty(m); return m;
    }
    static void Normal(Material m, Texture2D n, float k = 1) { if (!n) return; m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", k); m.EnableKeyword("_NORMALMAP"); }
    public static void Build()
    {
        foreach (var js in Directory.GetFiles("Assets/Art", "*.json", SearchOption.AllDirectories))
        {
            var dir = Path.GetDirectoryName(js).Replace('\\', '/'); var model = js.Replace('\\', '/').Replace(".json", ".fbx"); var imp = (ModelImporter)AssetImporter.GetAtPath(model); if (!imp) { Debug.Log("NOTE no model " + model); continue; }
            var map = imp.GetExternalObjectMap(); bool dirty = false;
            foreach (var d in JsonUtility.FromJson<Ms>(File.ReadAllText(js).Replace("\"base\"", "\"base\"")).mats)
            {
                var m = Mat(d.name.Replace(':', '_'), new Color(d.color[0], d.color[1], d.color[2]).gamma, d.smooth, d.metal); string n = d.name.ToLower(); bool person = dir.EndsWith("People") || dir.EndsWith("Hero");
                if (d.@base != "") { m.SetTexture("_BaseMap", Load<Texture2D>($"{dir}/{d.@base}")); m.SetColor("_BaseColor", Color.white); }
                if (d.normal.Contains("bump")) { m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); } else if (d.normal != "") Normal(m, Load<Texture2D>($"{dir}/{d.normal}"));
                if (d.mask != "") { var t = Load<Texture2D>($"{dir}/{d.mask}"); m.SetTexture("_MetallicGlossMap", t); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", person ? n.Contains("suit") ? .2f : .55f : 1); m.SetTexture("_OcclusionMap", t); m.EnableKeyword("_OCCLUSIONMAP"); }
                bool hair = n.Contains("short0") || n.Contains("long0") || n.Contains("bob0") || n.Contains("braid") || n.Contains("afro") || n.Contains("ponytail") || n.Contains("eyebrow") || n.Contains("eyelash") || n.StartsWith("hair");
                bool plant = n.Contains("bush") || n.Contains("rooibos") || n.Contains("grass") || n.Contains("quiver");
                if (person && !hair && d.mask == "") m.SetFloat("_Smoothness", n.Contains("high-poly") || n.Contains("eyes") ? .8f : d.@base.Contains("male_") || n == "skin" || n == "head" || (n.Split('_').Length == 2 && n.Split('_')[0] == n.Split('_')[1]) ? .34f : Mathf.Min(d.smooth, .3f));
                if (hair) { m.SetFloat("_Smoothness", .16f); m.SetFloat("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.SetFloat("_WorkflowMode", 0); m.EnableKeyword("_SPECULAR_SETUP"); m.SetColor("_SpecColor", Color.black); m.SetFloat("_Smoothness", 0); if (n.StartsWith("hair")) m.SetColor("_BaseColor", (new Color(d.color[0], d.color[1], d.color[2]) * (n == "hairdark" ? .3f : n == "hairmid" ? .45f : 1.1f)).gamma); }   // the sky no longer makes hair grey
                if (hair && !n.StartsWith("hair") || plant || (d.cut && !n.Contains("glass") && !n.Contains("bottle"))) { m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", hair ? .35f : .4f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450; }
                if (hair || plant || dir.EndsWith("People") || n == "herocoat" || n is "heroscarf" or "horsehair") { m.SetFloat("_Cull", 0); m.doubleSidedGI = true; }
                if (d.glow.Any(g => g > 0)) { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; m.SetColor("_EmissionColor", new Color(d.glow[0], d.glow[1], d.glow[2]) * (n == "t_lit" ? new Color(.42f, .27f, .14f) : new Color(.8f, .8f, .8f))); }
                if (n.Contains("cliff") || n.Contains("boulder") || n.Contains("stones")) m.SetColor("_BaseColor", new Color(1f, .74f, .58f));
                if (n == "horse" || n == "body") { m.SetFloat("_Smoothness", .22f); m.SetFloat("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); }   // a coat, not plastic: no spot of the sun
                if (n.Contains("chair")) m.SetColor("_BaseColor", new Color(.52f, .36f, .25f));
                m.enableInstancing = true; EditorUtility.SetDirty(m);
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), d.name); if (!map.TryGetValue(id, out var old) || old != m) { imp.AddRemap(id, m); dirty = true; }
            }
            if (dirty) imp.SaveAndReimport();
        }
        var rb = Mat("Robot", Color.white, 1, 1); const string R = "Assets/Art/Robot/robot_"; rb.SetTexture("_BaseMap", Load<Texture2D>(R + "b.png")); Normal(rb, Load<Texture2D>(R + "n.png")); var rm = Load<Texture2D>(R + "m.png"); rb.SetTexture("_MetallicGlossMap", rm); rb.EnableKeyword("_METALLICSPECGLOSSMAP");
        rb.EnableKeyword("_EMISSION"); rb.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; rb.SetTexture("_EmissionMap", Load<Texture2D>(R + "e.png")); rb.SetColor("_EmissionColor", new Color(1, 1, 1) * 5);
        var re = Mat("RobotEye", new Color(.02f, .05f, .05f), .9f); re.EnableKeyword("_EMISSION"); re.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; re.SetColor("_EmissionColor", new Color(.18f, .88f, .82f).linear * 7);
        AssetDatabase.SaveAssets();
    }
}
