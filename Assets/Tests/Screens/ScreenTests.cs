using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using RuneTrap;
using RuneTrap.Core;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

// Starts the real game, opens every screen, runs fights on every map and saves pictures of them.
// Without a graphics device the pictures are skipped and the test says so; nothing is ever drawn by hand.
[PrebuildSetup(typeof(PrepareProject))]
public class ScreenTests
{
    const string Folder = "Screenshots";
    static readonly Vector2Int Size = new Vector2Int(1600, 720);

    static readonly string[] Pages = { "lobby", "play", "drills", "weapons", "weapons:1", "weapons:2", "weapons:3", "soldiers", "tasks", "tasks:2", "ranking", "ranking:1", "ranking:2", "ranking:3", "shop", "shop:1", "shop:3", "settings", "settings:1", "settings:2", "settings:3", "tasks:3", "buttons" };

    [UnityTest]
    public IEnumerator Every_screen_opens([ValueSource(nameof(Pages))] string page)
    {
        yield return Start(page);
        GameMain.Instance.Pose(page);
        yield return Live(0.4f);
        Picture(page.Replace(':', '-'));
    }

    // Mode, map and what happens. The soldiers of these scenes act by script; the app itself has no such players.
    static readonly string[] Fights = { "fight:team:0:man4-z22-gold", "fight:squad:1:x", "fight:war:2:run", "fight:duel:3:man0-aim", "fight:team:4:man5-x50-z22", "fight:bomb:5:man2-aim", "fight:team:0:man7-z22-kneel-boom", "fight:team:0:man3-z22-prone-aim", "training", "training:0", "training:2" };

    [UnityTest]
    public IEnumerator Every_kind_of_fight_runs([ValueSource(nameof(Fights))] string fight)
    {
        yield return Start(fight);
        GameMain.Instance.Pose(fight);
        yield return Live(1.5f);
        Picture(fight.Replace(':', '-'));
    }

    // What is drawn and what a bullet can hit are the same body.
    [UnityTest]
    public IEnumerator The_target_is_the_drawn_soldier()
    {
        yield return Start("measuring the body");
        float worst = 0; string where = "";
        foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = a.GetType("RuneTrap.BodyMeasure");
            if (t == null) continue;
            var args = new object[] { null };
            worst = (float)t.GetMethod("Compare").Invoke(null, args); where = (string)args[0];
        }
        Debug.Log("Largest distance " + worst + " m: " + where);
        Assert.Less(worst, 0.17f, where);          // an elbow while walking and aiming down; everything else is closer
        Assert.Greater(worst, 0, "nothing was measured");
    }

    // Lets the game run without drawing, then draws once. Without a graphics card one picture takes a second or more.
    public static IEnumerator Live(float seconds)
    {
        Camera c = GameMain.Instance.Cam; float end = Time.time + seconds; c.enabled = false;
        for (int n = 0; Time.time < end || n < 8; n++) yield return null;
        c.enabled = true; yield return null;
    }

    static void Tell(string text) { Debug.Log(text); Directory.CreateDirectory(Folder); File.AppendAllText(Path.Combine(Folder, "looks.txt"), text + "\n"); }

    public static IEnumerator Start(string name)
    {
        Directory.CreateDirectory(Folder); File.WriteAllText(Path.Combine(Folder, "last.txt"), name + ", began after " + (int)Time.realtimeSinceStartup + " s");      // if the tests stop, the report names the one that hangs
        LogAssert.ignoreFailingMessages = true;
        View.Fixed = Size;
        if (GameMain.Instance == null) new GameObject("RuneTrap").AddComponent<GameMain>();
        yield return null;
        // Overlay canvases are not part of a camera picture, so the interface is drawn by the camera here.
        Canvas c = GameMain.Instance.Interface.Canvas;
        c.renderMode = RenderMode.ScreenSpaceCamera;
        c.worldCamera = GameMain.Instance.Cam;
        c.planeDistance = 0.5f;
        c.sortingOrder = 100;
        if (target == null) target = new RenderTexture(Size.x, Size.y, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        GameMain.Instance.Cam.targetTexture = target;
        yield return null;
    }
    static RenderTexture target;

    public static void Picture(string name)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Assert.Ignore("No graphics device on this machine: the screen was opened, but no picture was taken."); return; }
        Canvas.ForceUpdateCanvases();
        float took; Texture2D t = Draw(out took);
        Directory.CreateDirectory(Folder);
        File.WriteAllBytes(Path.Combine(Folder, name + ".png"), t.EncodeToPNG());
        Judge(name, t.GetPixels32(), took);
        UnityEngine.Object.Destroy(t);
    }

    // One picture, and how long it takes. Reading the points back waits until everything is really drawn.
    static Texture2D Draw(out float took)
    {
        float begin = Time.realtimeSinceStartup; GameMain.Instance.Cam.Render(); RenderTexture.active = target;
        var t = new Texture2D(Size.x, Size.y, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, Size.x, Size.y), 0, 0); t.Apply(); RenderTexture.active = null;
        took = Time.realtimeSinceStartup - begin; return t;
    }

    // What makes a picture expensive? Leaves out one thing after the other. Only a report: a calculated graphics card is not a phone.
    [UnityTest]
    public IEnumerator What_drawing_costs([Values("fight:team:0:man4-z22-gold", "fight:team:0:man3-z22-prone-aim", "fight:war:2:run")] string fight)
    {
        yield return Start("cost of " + fight);
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Assert.Ignore("No graphics device on this machine."); yield break; }
        GameMain g = GameMain.Instance; g.Pose(fight); yield return Live(1.5f);
        Func<float> cost = () => { float a, b; UnityEngine.Object.Destroy(Draw(out a)); UnityEngine.Object.Destroy(Draw(out b)); return Mathf.Min(a, b); };
        string text = "Cost of " + fight + ": all " + cost().ToString("0.00") + " s";
        Light fill = null; foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.name == "Fill light") fill = l;
        if (fill != null) { fill.renderMode = LightRenderMode.ForcePixel; text += ", second light as a full one " + cost().ToString("0.00"); fill.renderMode = LightRenderMode.ForceVertex; }
        ShadowQuality shadows = QualitySettings.shadows; QualitySettings.shadows = ShadowQuality.Disable; text += ", without shadows " + cost().ToString("0.00"); QualitySettings.shadows = shadows;
        AnisotropicFiltering sharp = QualitySettings.anisotropicFiltering; QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable; text += ", simple textures " + cost().ToString("0.00"); QualitySettings.anisotropicFiltering = sharp;
        foreach (string part in new[] { "Particles", "Map " })
        {
            var off = new List<Renderer>(); foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.enabled && r.transform.root.name.StartsWith(part)) { r.enabled = false; off.Add(r); }
            text += ", without " + part.Trim().ToLowerInvariant() + " " + cost().ToString("0.00"); foreach (Renderer r in off) if (r != null) r.enabled = true;
        }
        g.Interface.Canvas.enabled = false; text += ", without interface " + cost().ToString("0.00"); g.Interface.Canvas.enabled = true;
        Tell(text);
    }

    // Finds the usual accidents: nothing drawn, broken shaders (pink), no light, too much light. The numbers go into the report.
    static void Judge(string name, Color32[] px, float took)
    {
        int n = 0, different = 0, pink = 0, black = 0, white = 0; var sum = new Vector3[3]; var count = new int[3];
        for (int i = 0; i < px.Length; i += 7)
        {
            Color32 c = px[i]; n++; int part = Mathf.Min(2, i / Size.x * 3 / Size.y);
            sum[part] += new Vector3(c.r, c.g, c.b); count[part]++;
            if (Mathf.Abs(c.r - px[0].r) + Mathf.Abs(c.g - px[0].g) + Mathf.Abs(c.b - px[0].b) > 24) different++;
            if (c.r > 210 && c.b > 210 && c.g < 60) pink++;
            if (c.r + c.g + c.b < 10) black++;
            if (c.r > 250 && c.g > 250 && c.b > 250) white++;
        }
        Func<int, string> tone = p => { Vector3 v = sum[p] / Mathf.Max(1, count[p]); return (int)v.x + " " + (int)v.y + " " + (int)v.z; };
        Tell(name + ": top " + tone(2) + ", middle " + tone(1) + ", bottom " + tone(0) + ", black " + 100 * black / n + "%, white " + 100 * white / n + "%, pink " + pink + ", drawn in " + took.ToString("0.00") + " s after " + (int)Time.realtimeSinceStartup + " s");
        Assert.Greater(different, n / 20, name + " is empty");
        Assert.Less(pink, n / 500, name + " has pink places: a shader does not work");
        Assert.Less(black, n * 6 / 10, name + " is nearly black");
        Assert.Less(white, n * 5 / 10, name + " is nearly white");
    }

    // The biggest mode. Measures what one frame costs; the time to draw says nothing on a machine without a graphics card.
    [UnityTest]
    public IEnumerator Ten_against_ten_is_light()
    {
        yield return Start("ten against ten");
        GameMain g = GameMain.Instance; g.Pose("fight:war:2:run"); yield return Live(1); g.Cam.enabled = false; string text;
        using (ProfilerRecorder garbage = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 60), code = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "BehaviourUpdate", 60))
        {
            for (int i = 0; i < 60; i++) yield return null;
            text = "10v10, per frame: " + Middle(garbage) / 1024 + " KB garbage, " + (Middle(code) / 1000000.0).ToString("0.0") + " ms game code"; Assert.Less(Middle(garbage), 64 * 1024, text);
        }
        g.Cam.enabled = true;
        using (ProfilerRecorder calls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 6), passes = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count", 6), corners = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 6))
        {
            for (int i = 0; i < 6; i++) yield return null;
            text += ", " + Middle(calls) + " draw calls, " + Middle(passes) + " material changes, " + Middle(corners) / 1000 + " thousand triangles"; Tell(text); Assert.Less(Middle(corners), 900000, text);
        }
    }

    // Memory that is thrown away makes a phone stop for a moment now and then. This says which part of the game makes it.
    [UnityTest]
    public IEnumerator Where_garbage_comes_from()
    {
        yield return Start("garbage");
        GameMain g = GameMain.Instance; string text = "Garbage per frame in KB:"; long now = 0; const BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Func<string, object> field = n => typeof(GameMain).GetField(n, all).GetValue(g);
        g.Pose("lobby"); yield return Live(0.5f); g.Cam.enabled = false; yield return Garbage(null, x => now = x); text += " lobby " + Kb(now);
        g.Pose("fight:war:2:run"); yield return Live(1); g.Cam.enabled = false; yield return Garbage(null, x => now = x); text += ", 10v10 " + Kb(now);
        g.enabled = false; yield return Garbage(null, x => now = x); text += ", game stopped " + Kb(now);
        g.Interface.Canvas.enabled = false; yield return Garbage(null, x => now = x); text += ", and without interface " + Kb(now); g.Interface.Canvas.enabled = true;
        var view = (FightView)field("view"); var hud = (Hud)field("hud"); var rig = (CameraRig)field("rig"); object fx = field("fx");
        var tick = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), g, typeof(GameMain).GetMethod("SceneTick", all)); var draw = (Action<float>)Delegate.CreateDelegate(typeof(Action<float>), fx, fx.GetType().GetMethod("Draw", all));
        var parts = new Dictionary<string, Action> { { "rules", () => tick() }, { "soldiers", () => view.Draw(0.5f, 0.016f) }, { "after a tick", () => view.After() }, { "hud", () => hud.Draw(0.016f, rig, false, 30, 0) }, { "effects", () => draw(0.016f) }, { "interface size", () => g.Interface.Fit() }, { "menus", () => g.Screens.Tick() }, { "camera", () => rig.Look(new Vector3(0, 2, 0), Vector3.zero, 60) } };
        foreach (KeyValuePair<string, Action> part in parts) { yield return Garbage(part.Value, x => now = x); text += ", " + part.Key + " " + Kb(now); }
        g.enabled = true; Tell(text);
    }
    static string Kb(long bytes) { return (bytes / 1024f).ToString("0.0"); }
    static IEnumerator Garbage(Action call, Action<long> result)
    {
        for (int i = 0; i < 3; i++) { if (call != null) call(); yield return null; }
        using (ProfilerRecorder r = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 15)) { for (int i = 0; i < 16; i++) { if (call != null) call(); yield return null; } result(Middle(r)); }
    }

    static long Middle(ProfilerRecorder r)
    {
        if (!r.Valid || r.Count == 0) return 0;
        var all = new List<long>(); for (int i = 0; i < r.Count; i++) all.Add(r.GetSample(i).Value);
        all.Sort(); return all[all.Count / 2];
    }
}

// Prepares the project (scene, input, picture settings) before the game starts.
public class PrepareProject : IPrebuildSetup
{
    public void Setup()
    {
#if UNITY_EDITOR
        UnityEditor.PlayerSettings.insecureHttpOption = UnityEditor.InsecureHttpOption.AlwaysAllowed;       // only here: the server of OnlineTests has no certificate
        foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = a.GetType("ProjectSetup");
            if (t != null) t.GetMethod("Prepare", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
        }
#endif
    }
}
