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

// Starts the real game, opens every screen, plays real fights and saves pictures of them.
// Without a graphics device the pictures are skipped and the test says so; nothing is ever drawn by hand.
[PrebuildSetup(typeof(PrepareProject))]
public class ScreenTests
{
    const string Folder = "Screenshots";
    static readonly Vector2Int Size = new Vector2Int(1600, 720);

    static readonly string[] Pages = { "create", "lobby", "arena", "world", "skills", "guns", "equipment", "looks", "shop", "rankings", "season", "tasks", "settings", "waiting", "victory", "battle-result", "scoreboard" };

    [UnityTest]
    public IEnumerator Every_screen_opens([ValueSource(nameof(Pages))] string page)
    {
        yield return Start();
        GameMain.Instance.Pose(page);
        for (int i = 0; i < 8; i++) yield return null;
        Picture(page);
    }

    static readonly string[] Fights = { "fight-crypt-0", "fight-fireball-1", "fight-meteor-3", "fight-gravelord-5", "fight-ember-8", "fight-ash-sorcerer-11", "fight-ice-17", "fight-rot-king-23", "fight-invasion-26", "fight-hollow-regent-29" };
    static readonly Effect[] Moments = { Effect.None, Effect.Fireball, Effect.Meteor, Effect.Shockwave, Effect.None, Effect.MeteorRain, Effect.IceSpikes, Effect.PoisonPool, Effect.None, Effect.VoidLance };

    [UnityTest]
    public IEnumerator Every_kind_of_fight_runs([ValueSource(nameof(Fights))] string fight)
    {
        yield return Start();
        GameMain.Instance.Pose(fight);
        yield return null;
        bool seen = GameMain.Instance.PlayUntil(Moments[Array.IndexOf(Fights, fight)], 30 * 90);
        for (int i = 0; i < 5; i++) yield return null;
        Picture(fight);
        Assert.IsTrue(seen, fight + ": the wanted moment did not come");
    }

    // Mode and seconds: bots play for all seats, also for the own hero.
    static readonly string[] Battles = { "battle-duel-8", "battle-squad-30", "battle-team-40", "battle-war-60", "battle-showdown-14", "battle-raid-20" };

    [UnityTest]
    public IEnumerator Every_kind_of_battle_runs([ValueSource(nameof(Battles))] string battle)
    {
        yield return Start();
        GameMain.Instance.Pose(battle);
        for (int i = 0; i < 20; i++) yield return null;
        Picture(battle);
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

// Imports the models with the right settings before the game starts.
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
