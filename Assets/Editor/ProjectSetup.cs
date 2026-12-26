using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// How pictures are stored: small for the phone, smooth at a distance, without hidden changes by Unity.
public class PictureRules : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/")) return;
        var t = (TextureImporter)assetImporter;
        bool world = assetPath.Contains("/World/"), model = assetPath.Contains("/Men/") || assetPath.Contains("/Weapons/");
        t.textureType = TextureImporterType.Default;
        t.sRGBTexture = true;
        t.npotScale = TextureImporterNPOTScale.None;
        t.mipmapEnabled = true;
        t.alphaIsTransparency = !world && !model;
        t.wrapMode = world ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Trilinear;
        t.anisoLevel = world ? 6 : model ? 2 : 1;
        t.maxTextureSize = 2048;
        t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = world || model ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_5x5 });
    }
}

// Prepares the project by itself (scene, input, picture settings) and builds the Android app.
[InitializeOnLoad]
public static class ProjectSetup
{
    const string ScenePath = "Assets/Main.unity";

    static ProjectSetup()
    {
        if (!Application.isBatchMode) EditorApplication.delayCall += Prepare;
    }

    [MenuItem("Rune Trap/Prepare project")]
    public static void Prepare()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        // All colours are chosen for linear light. Never leave this to the default of the Unity version.
        if (PlayerSettings.colorSpace != ColorSpace.Linear) PlayerSettings.colorSpace = ColorSpace.Linear;
        // A picture that was imported before PictureRules was ready is imported again.
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && importer.filterMode != FilterMode.Trilinear) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }
        KeepFog();
        AddAxes();
        if (!File.Exists(ScenePath))
        {
            // Never replace a saved scene that is open: during a test run it holds Unity's test controller, and without
            // that the run waits forever. Next to an unsaved scene Unity cannot add another one, so there it is replaced.
            var open = EditorSceneManager.GetActiveScene();
            bool beside = open.path != "";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, beside ? NewSceneMode.Additive : NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            if (beside)
            {
                EditorSceneManager.SetActiveScene(open);
                EditorSceneManager.CloseScene(scene, true);
            }
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        // The controls use the classic Input class.
        var settings = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
        if (settings != null)
        {
            var so = new SerializedObject(settings);
            var p = so.FindProperty("activeInputHandler");
            if (p != null && p.intValue != 0) { p.intValue = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
        }
        AssetDatabase.SaveAssets();
    }

    // The maps switch on fog when the game runs. Without this Unity would throw the fog out of the shaders.
    static void KeepFog()
    {
        var all = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (all.Length == 0) return;
        var so = new SerializedObject(all[0]);
        Action<string, int> set = (name, v) => { var p = so.FindProperty(name); if (p == null) return; if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = v != 0; else p.intValue = v; };
        set("m_FogStripping", 1); set("m_FogKeepLinear", 1); set("m_FogKeepExp", 0); set("m_FogKeepExp2", 0);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Sticks and triggers of Xbox, PlayStation and other controllers. Some phones report the triggers on other axes, so there are two entries.
    static void AddAxes()
    {
        var all = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/InputManager.asset");
        if (all.Length == 0) return;
        var so = new SerializedObject(all[0]);
        SerializedProperty axes = so.FindProperty("m_Axes");
        if (axes == null) return;
        for (int i = 0; i < axes.arraySize; i++) if (axes.GetArrayElementAtIndex(i).FindPropertyRelative("m_Name").stringValue == "PadX") return;
        Action<string, int, bool> add = (name, axis, invert) =>
        {
            axes.arraySize++;
            SerializedProperty a = axes.GetArrayElementAtIndex(axes.arraySize - 1);
            foreach (string text in new[] { "descriptiveName", "descriptiveNegativeName", "negativeButton", "positiveButton", "altNegativeButton", "altPositiveButton" }) a.FindPropertyRelative(text).stringValue = "";
            a.FindPropertyRelative("m_Name").stringValue = name; a.FindPropertyRelative("gravity").floatValue = 0; a.FindPropertyRelative("dead").floatValue = 0.12f; a.FindPropertyRelative("sensitivity").floatValue = 1;
            a.FindPropertyRelative("snap").boolValue = false; a.FindPropertyRelative("invert").boolValue = invert; a.FindPropertyRelative("type").intValue = 2; a.FindPropertyRelative("axis").intValue = axis; a.FindPropertyRelative("joyNum").intValue = 0;
        };
        add("PadX", 0, false); add("PadY", 1, true); add("PadLookX", 2, false); add("PadLookY", 3, true); add("PadAim", 6, false); add("PadAim", 12, false); add("PadFire", 7, false); add("PadFire", 11, false);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Where the online server is. Comes from GitHub repository variables, never from the source code. Empty = only training, or an address typed in the settings.
    static void WriteConfig()
    {
        string api = Arg("runetrapApi"), google = Arg("runetrapGoogleClient");
        if (api == "" && google == "") return;
        Directory.CreateDirectory("Assets/Resources/Config");
        File.WriteAllText("Assets/Resources/Config/online.txt", api + "\n" + google + "\n");
        AssetDatabase.ImportAsset("Assets/Resources/Config/online.txt", ImportAssetOptions.ForceUpdate);
    }

    // Keeps errors in a file, so GitHub can show them next to the build.
    static void KeepLog()
    {
        Directory.CreateDirectory("build/Logs");
        File.WriteAllText("build/Logs/unity-errors.txt", "");
        Application.logMessageReceivedThreaded += (text, stack, type) =>
        {
            if (type != LogType.Error && type != LogType.Exception) return;
            try { lock (ScenePath) File.AppendAllText("build/Logs/unity-errors.txt", text + "\n"); } catch (IOException) { }
        };
    }

    [MenuItem("Rune Trap/Build Android APK")]
    public static void BuildFromMenu() { Build("Builds/RuneTrap.apk", false); }

    // GitHub calls this one.
    public static void BuildFromCommandLine()
    {
        KeepLog();
        WriteConfig();
        bool bundle = Arg("androidExportType") == "androidAppBundle";
        string path = Arg("customBuildPath");
        if (path == "") path = bundle ? "build/Android/RuneTrap.aab" : "build/Android/RuneTrap.apk";
        if (Arg("buildVersion") != "") PlayerSettings.bundleVersion = Arg("buildVersion");
        int code;
        if (int.TryParse(Arg("androidVersionCode"), out code)) PlayerSettings.Android.bundleVersionCode = code;
        if (Arg("androidKeystoreName") != "" && Arg("androidKeystorePass") != "")
        {
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = Path.GetFullPath(Arg("androidKeystoreName"));
            PlayerSettings.Android.keystorePass = Arg("androidKeystorePass");
            PlayerSettings.Android.keyaliasName = Arg("androidKeyaliasName");
            PlayerSettings.Android.keyaliasPass = Arg("androidKeyaliasPass");
        }
        bool ok = false;
        try { ok = Build(path, bundle); }
        catch (Exception e) { Debug.LogException(e); }
        EditorApplication.Exit(ok ? 0 : 1);
    }

    static bool Build(string path, bool bundle)
    {
        Prepare();
        PlayerSettings.companyName = "My Studio";
        PlayerSettings.productName = "Rune Trap";
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icon/icon.png");
        if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        // CHANGE THIS before the first Google Play upload. It can never change afterwards.
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.mystudio.runetrap");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;   // newest installed
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.stripEngineCode = false;
        PlayerSettings.gcIncremental = true;                        // cleans up in small steps, so the picture does not stop for it
        PlayerSettings.SetMobileMTRendering(NamedBuildTarget.Android, true);
        PlayerSettings.Android.forceInternetPermission = true;      // the game server
        EditorUserBuildSettings.buildAppBundle = bundle;

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = path,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
        });
        Debug.Log("Build " + report.summary.result + ": " + path);
        return report.summary.result == BuildResult.Succeeded;
    }

    static string Arg(string name)
    {
        string[] a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-" + name);
        return i >= 0 && i + 1 < a.Length && !a[i + 1].StartsWith("-") ? a[i + 1] : "";
    }
}

#if UNITY_ANDROID
// Adds the libraries for "Sign in with Google" (Assets/Plugins/Android/GoogleLogin.java) to the generated Android project.
public class AndroidLibraries : UnityEditor.Android.IPostGenerateGradleAndroidProject
{
    public int callbackOrder { get { return 10; } }

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string gradle = Path.Combine(path, "build.gradle");
        const string mark = "// Rune Trap libraries";
        if (!File.ReadAllText(gradle).Contains(mark))
            File.AppendAllText(gradle, "\n" + mark + "\ndependencies {\n    implementation 'androidx.credentials:credentials:1.5.0'\n    implementation 'androidx.credentials:credentials-play-services-auth:1.5.0'\n    implementation 'com.google.android.libraries.identity.googleid:googleid:1.1.1'\n}\n");
        string properties = Path.Combine(path, "..", "gradle.properties");
        if (File.Exists(properties) && !File.ReadAllText(properties).Contains("android.useAndroidX")) File.AppendAllText(properties, "\nandroid.useAndroidX=true\n");
    }
}
#endif
