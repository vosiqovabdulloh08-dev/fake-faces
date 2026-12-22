using UnityEditor; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal;

/// Project settings that belong to the game: URP asset, colour space, input, player.
public static class Setup
{
    public static void Pipeline()
    {
        const string P = "Assets/Settings/URP.asset"; var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(P);
        if (!a)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Settings")) AssetDatabase.CreateFolder("Assets", "Settings");
            var r = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(r, "Assets/Settings/Renderer.asset"); ResourceReloader.TryReloadAllNullIn(r, UniversalRenderPipelineAsset.packagePath);
            a = UniversalRenderPipelineAsset.Create(r); AssetDatabase.CreateAsset(a, P);
        }
        const string R2 = "Assets/Settings/Crafted.asset"; var r2 = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(R2);
        if (!r2)
        {   // second renderer, used by the crafted camera: contact shadows and many lamps
            r2 = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(r2, R2); ResourceReloader.TryReloadAllNullIn(r2, UniversalRenderPipelineAsset.packagePath); r2.renderingMode = RenderingMode.ForwardPlus;
            var f = (ScriptableRendererFeature)ScriptableObject.CreateInstance(typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion")); f.name = "Contact shadows"; AssetDatabase.AddObjectToAsset(f, r2); r2.rendererFeatures.Add(f);
            var fs = new SerializedObject(f); fs.FindProperty("m_Settings.Intensity").floatValue = 1.4f; fs.FindProperty("m_Settings.Radius").floatValue = .35f; fs.FindProperty("m_Settings.Downsample").boolValue = true; fs.ApplyModifiedPropertiesWithoutUndo(); r2.SetDirty(); EditorUtility.SetDirty(r2);
            var la = new SerializedObject(a); var l = la.FindProperty("m_RendererDataList"); l.arraySize = 2; l.GetArrayElementAtIndex(1).objectReferenceValue = r2; la.ApplyModifiedPropertiesWithoutUndo();
        }
        foreach (var f in r2.rendererFeatures) { var fs = new SerializedObject(f); var src = fs.FindProperty("m_Settings.Source"); if (src != null) { src.enumValueIndex = 0; fs.FindProperty("m_Settings.Intensity").floatValue = .75f; fs.FindProperty("m_Settings.Downsample").boolValue = false; fs.ApplyModifiedPropertiesWithoutUndo(); } }   // full size, shapes from depth only: with real normals the thin sides of boards turned into black dashes (Look.Wall compares the settings)
        // both scenes use one rendering path and one graphics API: fewer shader variants to build
        var r1 = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/Renderer.asset"); r1.renderingMode = RenderingMode.ForwardPlus; EditorUtility.SetDirty(r1);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
        a.upscalingFilter = UpscalingFilterSelection.FSR; a.fsrOverrideSharpness = true; a.fsrSharpness = .75f; a.supportsHDR = true;   // sharpening runs at full resolution too
        a.msaaSampleCount = 4; a.shadowDistance = 50; a.shadowCascadeCount = 3; a.cascade3Split = new Vector2(.12f, .38f); a.mainLightShadowmapResolution = 4096; a.additionalLightsShadowmapResolution = 2048; a.maxAdditionalLightsCount = 6; a.shadowDepthBias = 1; a.shadowNormalBias = .6f;
        var so = new SerializedObject(a); var up = so.FindProperty("m_SelectedUpscalerName"); if (up != null) up.stringValue = "FidelityFX Super Resolution 1.0"; so.FindProperty("m_SoftShadowsSupported").boolValue = true; foreach (var off in new[] { "m_AdditionalLightShadowsSupported", "m_SupportsLightCookies", "m_SupportsTerrainHoles", "m_ReflectionProbeAtlas" }) so.FindProperty(off).boolValue = false; so.FindProperty("m_RequireDepthTexture").boolValue = true; so.FindProperty("m_RequireOpaqueTexture").boolValue = true; so.ApplyModifiedPropertiesWithoutUndo();
        GraphicsSettings.defaultRenderPipeline = a; for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = a; QualitySettings.skinWeights = SkinWeights.FourBones; QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable; }
        PlayerSettings.colorSpace = ColorSpace.Linear; PlayerSettings.meshDeformation = MeshDeformation.GPUBatched;   // beards and hair are 900 thousand moving points: far too many for the processor
        PlayerSettings.companyName = "Abdulloh"; PlayerSettings.productName = "Чужие лица"; PlayerSettings.runInBackground = true; PlayerSettings.SplashScreen.showUnityLogo = false;
        var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]); ps.FindProperty("activeInputHandler").intValue = 1; ps.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets();
    }
}
