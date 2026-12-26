using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using RuneTrap;
using RuneTrap.Core;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.TestTools;

// The real game plays a duel on the real server of this repository: account, name, search, fight, result, ranking.
// The workflow starts the server and writes its possible addresses into test-server.txt, one per line. Without that file the test is skipped.
[PrebuildSetup(typeof(PrepareProject))]
public class OnlineTests
{
    const string Note = "test-server.txt";
    Other other;

    [UnityTest, Timeout(240000)]
    public IEnumerator Two_players_meet_on_the_real_server()
    {
        if (!File.Exists(Note)) { Assert.Ignore("No server was started for this test."); yield break; }
        LogAssert.ignoreFailingMessages = true;
        string url = "", tried = "";
        foreach (string line in File.ReadAllLines(Note))
        {
            if (line.Trim() == "" || url != "") continue;
            using (UnityWebRequest r = UnityWebRequest.Get(line.Trim() + "/health"))
            {
                r.timeout = 6; r.SendWebRequest(); while (!r.isDone) yield return null;
                if (r.result == UnityWebRequest.Result.Success) url = line.Trim(); else tried += line.Trim() + ": " + r.error + "  ";
            }
        }
        Assert.AreNotEqual("", url, "The server does not answer. " + tried);

        yield return ScreenTests.Start();
        GameMain g = GameMain.Instance; Online o = g.Online; string number = (Environment.TickCount & 0xFFFF).ToString();
        g.Pose("lobby");
        o.Use("");
        typeof(Online).GetProperty("Url").GetSetMethod(true).Invoke(o, new object[] { url });       // the game itself only takes https and this computer
        o.Connect();
        yield return Until(() => o.SignedIn || o.Problem != "", 20);
        Assert.IsTrue(o.SignedIn, "signing in: " + o.Problem);
        string answer = null; o.Rename("Unity" + number, e => answer = e);
        yield return Until(() => answer != null, 10); Assert.AreEqual("", answer, "choosing a name");
        yield return Until(() => !o.NeedsName, 10); Assert.IsFalse(o.NeedsName, "the name did not arrive in the account");

        other = new Other(url); yield return other.Enter("Other" + number); Assert.AreEqual("", other.Problem, "the second player");
        int before = g.Profile.Stats[(int)Stat.Matches];
        g.StartServer("duel", ""); Assert.IsNotNull(g.Server, "the search did not start");
        yield return Until(() => g.Server == null || g.Server.State == ServerMatch.Stage.Queue || g.Server.State == ServerMatch.Stage.Failed, 15);
        Assert.IsNotNull(g.Server, "the search ended by itself"); Assert.AreEqual(ServerMatch.Stage.Queue, g.Server.State, g.Server.Error);
        ScreenTests.Picture("online-search");
        other.Search("duel");
        yield return Until(() => g.Server == null || g.Server.State == ServerMatch.Stage.Fight, 40);
        Assert.IsNotNull(g.Server, "the search failed"); Assert.AreEqual(ServerMatch.Stage.Fight, g.Server.State, g.Server.Error);

        // Walk, turn and shoot. Drawing is switched off: without a graphics card it would be far too slow for thirty ticks a second.
        g.Cam.enabled = false; Guest me = g.Server.Guest; Soldier s = me.Self; V3 start = s.Pos; int rounds = s.Gun.Magazine, least = rounds; float t = 0;
        g.Scripted = new Command { Yaw = s.Yaw };
        yield return Until(() => me.Info.State == MatchInfo.Stage.Play && other.G != null, 25); Assert.AreEqual(MatchInfo.Stage.Play, me.Info.State, "the round did not begin");
        Soldier shadow = other.G.Fight.Soldiers[me.Me]; V3 seen = shadow.Pos; float far = 0, farSeen = 0;
        while (t < 7 && me.Info.State == MatchInfo.Stage.Play)
        {
            t += Time.unscaledDeltaTime; other.Step(); s = me.Self; least = Mathf.Min(least, s.Ammo[0]);
            far = Mathf.Max(far, (s.Pos - start).Flat.Len); farSeen = Mathf.Max(farSeen, (shadow.Pos - seen).Flat.Len);
            g.Scripted = new Command { Z = 1, X = Mathf.Sin(t * 2), Yaw = s.Yaw + 0.01f, Pitch = 0.05f, Fire = t % 1 < 0.6f };
            yield return null;
        }
        string numbers = "own way " + far.ToString("0.0") + " m, seen by the other player " + farSeen.ToString("0.0") + " m, shots " + (rounds - least) + ", ping " + g.Server.Ping + " ms, corrections " + me.Wrong + " in " + t.ToString("0") + " s";
        Debug.Log(numbers); Directory.CreateDirectory("Screenshots"); File.AppendAllText("Screenshots/looks.txt", "Online duel in real Unity: " + numbers + "\n");
        Assert.Greater(far, 1.5f, numbers); Assert.Greater(farSeen, 1.5f, numbers); Assert.Greater(rounds - least, 2, numbers); Assert.GreaterOrEqual(g.Server.Ping, 0, numbers); Assert.Less(me.Wrong, 60, numbers);
        g.Cam.enabled = true; yield return null; ScreenTests.Picture("online-duel"); g.Cam.enabled = false;

        g.Scripted = null; g.Server.Surrender();
        yield return Until(() => g.Screens.Now == Page.Result, 25); Assert.AreEqual(Page.Result, g.Screens.Now, "no result came");
        Assert.AreEqual(before + 1, g.Profile.Stats[(int)Stat.Matches], "the match is not in the profile");
        g.Cam.enabled = true; yield return null; ScreenTests.Picture("online-result");
        // Such a short match gives no points for the day, and tables show players only after some matches. But the own season rating counts it.
        Func<int> played = () => { foreach (Js r in o.SeasonInfo["ratings"].List) if (r["mode"].Str == "duel") return r["wins"].Int + r["losses"].Int; return 0; };
        o.Refresh(); yield return Until(() => played() > 0, 15); Assert.AreEqual(1, played(), "the duel is missing in the season rating");
        g.Pose("ranking"); yield return Until(() => false, 1.5f); ScreenTests.Picture("online-ranking");
    }

    // Leaves the game as the other tests expect it: nobody signed in.
    [TearDown]
    public void Leave()
    {
        if (other != null) other.Close(); other = null;
        GameMain g = GameMain.Instance; if (g == null) return;
        g.Scripted = null; g.Cam.enabled = true; g.CancelSearch(); g.Online.Use(""); g.ToPages(Page.Lobby);
    }

    // Waits for something, at most some seconds. The other player lives on meanwhile.
    IEnumerator Until(Func<bool> done, float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!done() && Time.realtimeSinceStartup < end) { if (other != null) other.Step(); yield return null; }
    }

    // Another phone without a picture.
    class Other
    {
        readonly string url; string token = ""; WsLink link; bool sent; float next; public Guest G; public string Problem = "";
        public Other(string url) { this.url = url; }

        public IEnumerator Enter(string name)
        {
            for (int step = 0; step < 2; step++)
                using (var r = new UnityWebRequest(url + (step == 0 ? "/v1/auth/guest" : "/v1/player"), "POST"))
                {
                    r.downloadHandler = new DownloadHandlerBuffer(); r.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(step == 0 ? "{}" : Js.Write("name", name))); r.SetRequestHeader("Content-Type", "application/json");
                    if (token != "") r.SetRequestHeader("Authorization", "Bearer " + token);
                    r.timeout = 10; r.SendWebRequest(); while (!r.isDone) yield return null;
                    if (r.result != UnityWebRequest.Result.Success) { Problem = r.error + " " + r.downloadHandler.text; yield break; }
                    if (step == 0) token = Js.Read(r.downloadHandler.text)["token"].Str;
                }
        }

        public void Search(string mode) { link = new WsLink("ws" + url.Substring(4) + "/v1/play?mode=" + mode + "&arg=", token); }
        public void Close() { if (link != null) link.Close(); link = null; }

        public void Step()
        {
            if (link == null) return;
            if (link.Open && !sent) { sent = true; link.Send(Msg.Info, PlayerInfo.Plain("Other", 1).Write()); }
            byte[] m;
            while (link.Read(out m))
            {
                var r = new BinaryReader(new MemoryStream(m, 1, m.Length - 1)); var type = (Msg)m[0];
                if (type == Msg.Start) G = new Guest(r); else if (type == Msg.Snapshot && G != null) G.Snapshot(r); else if (type == Msg.Roster && G != null) G.People(r);
            }
            if (G == null) return;
            float now = Time.realtimeSinceStartup; if (next < now - 0.3f) next = now;
            while (next <= now) { next += Fight.Tick; link.Send(Msg.Command, G.Tick(new Command { X = Mathf.Sin(now), Yaw = G.Self.Yaw })); }
        }
    }
}
