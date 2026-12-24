// EDIT THIS FILE to change the story of The Fifth Bell.
namespace RuneTrap.Core
{
    public struct Line
    {
        public string Who, Text;
        public Line(string who, string text) { Who = who; Text = text; }
    }

    public static class Story
    {
        const string Mara = "Mara", Commander = "Commander Iven", Merchant = "Osk the Merchant", Smith = "Brenna the Smith", Scout = "Tam the Scout", Regent = "The Hollow Regent", You = "You";
        static Line L(string who, string text) { return new Line(who, text); }

        public static readonly Line[] Opening =
        {
            L("", "At dawn, the bells rang in four cities that had been empty for a hundred years. By noon, the dead were marching home."),
            L("", "If the fifth bell rings beneath our capital, every grave in the kingdom will open."),
            L("", "Five bells once held the dead asleep. Mara, the rune keeper, watched over them. On the night the first city fell, she disappeared."),
            L("", "You are her last apprentice."),
            L(Commander, "So you are all that is left of the keepers. Then you will have to be enough. The crypt road is open. Go."),
        };

        // Shown before the first mission of a chapter.
        public static readonly Line[][] ChapterIntro =
        {
            new[] { L(Commander, "The old crypt woke first. Its lord carries a hammer that once hung beside Mara's own."), L(Scout, "Watch the ground. The dead have learned to set snares.") },
            new[] { L(Smith, "The Ember Halls made every bell in this kingdom. Now something is melting them down again."), L(Merchant, "I sell water, friend. Today I would trade all of it for a way out.") },
            new[] { L(Scout, "Tracks in the snow. One person, walking slowly. She was not running from anything."), L(You, "Mara.") },
            new[] { L(Merchant, "Nothing I bought in the fields stayed fresh for an hour. The ground itself is sick."), L(Commander, "The last seal is under that throne. Bring it home.") },
            new[] { L(Commander, "They are inside the walls. Everyone you saved is fighting beside us."), L(Mara, "Apprentice... if you can hear me, do not let the fifth bell fall silent. It is the only thing they fear.") },
        };

        // Shown when a boss appears.
        public static readonly string[] BossIntro =
        {
            "Kneel, or be buried standing.", "Ash remembers every shape it had.", "You are already in my tracks.", "Everything returns to the root. You too.", "I wore a crown before your kingdom had a name."
        };

        // Shown after the first win over a boss.
        public static readonly Line[][] ChapterEnd =
        {
            new[] { L(Commander, "The gate is ours again, and the graves are quiet. A courier brought this: Mara's bell hammer."), L(Smith, "Good steel. I will open my forge for you.") },
            new[] { L(Smith, "The forges burn clean. But look at this seal. It was broken from the inside."), L(You, "Someone in the city opened the way.") },
            new[] { L(Scout, "I saw her. She walked into the breach on her own, and the ice closed behind her."), L(Commander, "Then she is either a traitor or the bravest of us all.") },
            new[] { L(Mara, "You found all four. Listen: the bells do not call the dead. They hold them. I have kept the fifth one ringing alone."), L(You, "I am coming.") },
            new[] { L(Regent, "One more strike... and I would have been... home."), L(Mara, "Ring it. Not for me. For everyone who still sleeps."), L("", "The restored bell rang once. In four empty cities, the lights went out, and the dead lay down."), L(Commander, "It is morning. A real one."), L("", "The season's invasion may return. The bell keeper will be ready.") },
        };

        // Short words after a normal mission.
        static readonly Line[] After =
        {
            L(Commander, "Well fought. The road is a little safer."), L(Merchant, "I heard the fight from here. Have a look at my wares, hero."), L(Smith, "Bring me your iron. I can make that blade better."), L(Scout, "I marked the next place on your map."),
        };
        public static Line AfterMission(int index) { return After[index % After.Length]; }

        public static readonly Line[] SeasonWon = { L("", "Thousands of lanterns light the capital. The invasion is broken, and Mara walks through the gate at last."), L(Mara, "You did not need me after all.") };
        public static readonly Line[] SeasonLost = { L("", "The capital burns. The people cross the river by night, and one watchtower still holds its light."), L(Commander, "We lost the walls, not the kingdom. Rest. Then we take it back.") };
    }
}
