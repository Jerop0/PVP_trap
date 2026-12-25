using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Prepares the project by itself (model import, materials, scene) and builds the Android app.
public class ModelRules : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (!assetPath.Contains("Resources/Models")) return;
        var m = (ModelImporter)assetImporter;
        string file = Path.GetFileNameWithoutExtension(assetPath);
        bool hero = Enum.GetNames(typeof(RuneTrap.Core.ClassId)).Contains(file) || file.StartsWith("Skeleton_");
        m.materialImportMode = ModelImporterMaterialImportMode.None;
        m.animationType = hero ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None;
        m.importAnimation = hero;
        m.importCameras = m.importLights = false;
        m.isReadable = hero;        // the parts of a character are joined into one mesh when the game starts
    }
}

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
        // If a model was imported before ModelRules was ready, import it again.
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Resources/Models" }))
        {
            string model = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(model) as ModelImporter;
            if (importer != null && importer.materialImportMode != ModelImporterMaterialImportMode.None)
                AssetDatabase.ImportAsset(model, ImportAssetOptions.ForceUpdate);
        }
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

    // Where the online server is. Comes from GitHub repository variables, never from the source code. Empty = offline game.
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
        PlayerSettings.Android.forceInternetPermission = true;      // duels and the game server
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
