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
        yield return Start();
        GameMain.Instance.Pose(page);
        for (int i = 0; i < 8; i++) yield return null;
        Picture(page.Replace(':', '-'));
    }

    // Mode, map and what happens. The soldiers of these scenes act by script; the app itself has no such players.
    static readonly string[] Fights = { "fight:team:0:man4-z22-gold", "fight:squad:1:x", "fight:war:2:run", "fight:duel:3:man0-aim", "fight:team:4:man5-x50-z22", "fight:bomb:5:man2-aim", "fight:team:0:man7-z22-kneel-boom", "fight:team:0:man3-z22-prone-aim", "training", "training:0", "training:2" };

    [UnityTest]
    public IEnumerator Every_kind_of_fight_runs([ValueSource(nameof(Fights))] string fight)
    {
        yield return Start();
        GameMain.Instance.Pose(fight);
        for (int i = 0; i < 40; i++) yield return null;
        Picture(fight.Replace(':', '-'));
    }

    // What is drawn and what a bullet can hit are the same body.
    [UnityTest]
    public IEnumerator The_target_is_the_drawn_soldier()
    {
        yield return Start();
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

    public static IEnumerator Start()
    {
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
        Camera cam = GameMain.Instance.Cam;
        cam.Render();
        RenderTexture.active = target;
        var t = new Texture2D(Size.x, Size.y, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect(0, 0, Size.x, Size.y), 0, 0);
        t.Apply();
        RenderTexture.active = null;
        Directory.CreateDirectory(Folder);
        File.WriteAllBytes(Path.Combine(Folder, name + ".png"), t.EncodeToPNG());
        Judge(name, t.GetPixels32());
        UnityEngine.Object.Destroy(t);
    }

    // Finds the usual accidents: nothing drawn, broken shaders (pink), no light, too much light. The numbers go into the report.
    static void Judge(string name, Color32[] px)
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
        File.AppendAllText(Path.Combine(Folder, "looks.txt"), name + ": top " + tone(2) + ", middle " + tone(1) + ", bottom " + tone(0) + ", black " + 100 * black / n + "%, white " + 100 * white / n + "%, pink " + pink + "\n");
        Assert.Greater(different, n / 20, name + " is empty");
        Assert.Less(pink, n / 500, name + " has pink places: a shader does not work");
        Assert.Less(black, n * 6 / 10, name + " is nearly black");
        Assert.Less(white, n * 5 / 10, name + " is nearly white");
    }

    // The biggest mode. Measures what one frame costs; the time to draw says nothing on a machine without a graphics card.
    [UnityTest]
    public IEnumerator Ten_against_ten_is_light()
    {
        yield return Start();
        GameMain.Instance.Pose("fight:war:2:run");
        for (int i = 0; i < 30; i++) yield return null;
        using (ProfilerRecorder garbage = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 60), code = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "BehaviourUpdate", 60),
            calls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 60), passes = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count", 60), corners = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 60))
        {
            for (int i = 0; i < 60; i++) yield return null;
            string text = "10v10, per frame: " + Middle(garbage) / 1024 + " KB garbage, " + (Middle(code) / 1000000.0).ToString("0.0") + " ms game code, " + Middle(calls) + " draw calls, " + Middle(passes) + " material changes, " + Middle(corners) / 1000 + " thousand triangles";
            Debug.Log(text); Directory.CreateDirectory(Folder); File.AppendAllText(Path.Combine(Folder, "looks.txt"), text + "\n");
            Assert.Less(Middle(garbage), 64 * 1024, text);
            Assert.Less(Middle(corners), 900000, text);
        }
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
