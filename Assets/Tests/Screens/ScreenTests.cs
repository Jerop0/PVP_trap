using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using RuneTrap;
using RuneTrap.Core;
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

    static IEnumerator Start()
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

    static void Picture(string name)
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
        // A picture of one flat colour means that nothing was drawn.
        Color32[] px = t.GetPixels32();
        int different = 0;
        for (int i = 0; i < px.Length; i += 997) if (Mathf.Abs(px[i].r - px[0].r) + Mathf.Abs(px[i].g - px[0].g) + Mathf.Abs(px[i].b - px[0].b) > 24) different++;
        UnityEngine.Object.Destroy(t);
        Assert.Greater(different, 40, name + " is empty");
    }
}

// Prepares the project (scene, input, picture settings) before the game starts.
public class PrepareProject : IPrebuildSetup
{
    public void Setup()
    {
#if UNITY_EDITOR
        foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = a.GetType("ProjectSetup");
            if (t != null) t.GetMethod("Prepare", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
        }
#endif
    }
}
