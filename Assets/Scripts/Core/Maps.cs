// EDIT THIS FILE to change the team maps. One letter is 1.5 metres.
using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    // Only the near half is drawn, from the middle row down to the own base. The far half is the same, turned around, so no side has an advantage.
    // #  wall          =  low cover: stops feet, not shots      ~  water, lava or a chasm: the same
    // o  pillar        b  tall grass: hides who stands still     h  health
    // S  start         P  place to hold in the middle            Q  place to hold in front of the base
    public static class Maps
    {
        static readonly string[] Shrine =
        {
            "bb..#....P....#..bb",
            "bb..#.........#..bb",
            "....#...#.#...#....",
            "...................",
            "..==....bbb....==..",
            "..=.............=..",
            "....##...o...##....",
            "h...#.........#...h",
            "...................",
            "bbb...===.===...bbb",
            "...................",
            "....#....S....#....",
            "....#..S...S..#....",
            "...................",
        };
        static readonly string[] Weir =
        {
            "..~~~....P....~~~..",
            "..~~...........~~..",
            ".........#.........",
            ".bb..#.......#..bb.",
            ".bb..#..===..#..bb.",
            ".....#.......#.....",
            "..h.............h..",
            "......o..#..o......",
            "==.......#.......==",
            ".......bbbbb.......",
            "....##.......##....",
            "....#....S....#....",
            ".......S...S.......",
            "...................",
        };
        static readonly string[] Market =
        {
            "b...##....b.b....##...b",
            "b...##...........##...b",
            ".........##.##.........",
            "..==...............==..",
            "..=....h.......h....=..",
            "......##.......##......",
            "bb....#....o....#....bb",
            "bb...................bb",
            "....==....###....==....",
            ".........b.#.b.........",
            "...#...b.......b...#...",
            "...#...............#...",
            ".......==.....==.......",
            "h.....................h",
            "....##....S.S....##....",
            "....#..S.......S..#....",
            "...........S...........",
        };
        static readonly string[] Orchard =
        {
            "..o....bb..o..bb....o..",
            ".......bb.....bb.......",
            "...==......#......==...",
            "...........#...........",
            "bb...#...........#...bb",
            "bb...#...~~~~~...#...bb",
            ".........~~~~~.........",
            "h.....................h",
            "....o.....#.#.....o....",
            ".......==.....==.......",
            "..bb...............bb..",
            "..bb....#.....#....bb..",
            "........#.....#........",
            "...==.............==...",
            ".......S...S...S.......",
            ".........S...S.........",
            ".......................",
        };
        static readonly string[] Streets =
        {
            "bbb....##......P......##....bbb",
            "bb.....##.............##.....bb",
            ".......#....#.....#....#.......",
            "...==.....................==...",
            "....=....bb..==.==..bb....=....",
            ".........bb.........bb.........",
            "##....h.................h....##",
            "#........###.......###........#",
            ".........#....bbb....#.........",
            "....==........bbb........==....",
            "...............................",
            "bb...#.........Q.........#...bb",
            "bb...#...................#...bb",
            "........==....#.#....==........",
            "h.............................h",
            "....##...bbb.......bbb...##....",
            "....#.........===.........#....",
            "...............................",
            "..==.....#...........#.....==..",
            "......S..#..S.....S..#..S......",
            "........S....S...S....S........",
            "..........S....S....S..........",
        };
        static readonly string[] Pass =
        {
            "..~~~~~......#.P.#......~~~~~..",
            "..~~~~...................~~~~..",
            "...~~....o...........o....~~...",
            ".............##.##.............",
            "bbb...==...............==...bbb",
            "bbb........h.......h........bbb",
            "......#.................#......",
            "......###....bbbbb....###......",
            "........#.............#........",
            "..o.........==...==.........o..",
            "...............................",
            "....bb.........Q.........bb....",
            "....bb...................bb....",
            "##.......#...........#.......##",
            ".........#....===....#.........",
            "h.............................h",
            ".....==.................==.....",
            "............bb...bb............",
            "....#.....................#....",
            "....#.S....S.......S....S.#....",
            "........S....S...S....S........",
            "..........S....S....S..........",
        };
        static readonly string[] Graves =
        {
            "S...bb...#....o.o....#...bb...S",
            "....bb...#...........#...bb....",
            ".........#...........#.........",
            "...==.......bb...bb.......==...",
            ".......h....bb...bb....h.......",
            "...............................",
            "#....###....#.....#....###....#",
            ".....#......#.....#......#.....",
            "..bb..........===..........bb..",
            "..bb.......................bb..",
            "...........o.......o...........",
            "S.....==...............==.....S",
            "........#.....bbb.....#........",
            "...bb...#.............#...bb...",
            "...bb.....................bb...",
            ".........S...........S.........",
        };
        static readonly string[] Cloister =
        {
            "..bb....#....bb..",
            "........#........",
            "...#.........#...",
            "...#..==.==..#...",
            ".................",
            "bb......o......bb",
            "bb..=.......=..bb",
            "....==.....==....",
            ".................",
            "......#...#......",
            "........S........",
        };

        static Solid S(float x, float z, float r) { return new Solid(x, z, r); }
        // Bosses need room: their circles and shockwaves are made for a round floor.
        static ArenaDef Pit(string name, Region region, params Solid[] solids)
        {
            return new ArenaDef { Name = name, Region = region, Radius = 14, Solids = solids, Spawns = new[] { new[] { new V2(-3, -10), new V2(-1, -11), new V2(1, -11), new V2(3, -10) } }, Packs = new[] { new V2(-10.5f, 0), new V2(10.5f, 0) } };
        }

        public static readonly ArenaDef[] Duel = { Arenas.Court, Make("Cloister", Region.Crypt, Cloister), Arenas.All[3], Arenas.All[5] };
        public static readonly ArenaDef[] Squad = { Make("Old Shrine", Region.Court, Shrine), Make("Frozen Weir", Region.Frost, Weir) };
        public static readonly ArenaDef[] Team = { Make("Burning Market", Region.Ember, Market), Make("Black Orchard", Region.Rot, Orchard) };
        public static readonly ArenaDef[] War = { Make("Fallen Streets", Region.Capital, Streets), Make("White Pass", Region.Frost, Pass) };
        public static readonly ArenaDef[] Alone = { Make("Five Graves", Region.Crypt, Graves) };
        public static readonly ArenaDef[] Raid =
        {
            Pit("Gravelord's Pit", Region.Crypt, S(-6, 0, 0.9f), S(6, 0, 0.9f), S(-4.5f, -7, 0.7f), S(4.5f, -7, 0.7f), S(-4.5f, 7, 0.7f), S(4.5f, 7, 0.7f)),
            Pit("Ash Circle", Region.Ember, S(-7, -3, 1), S(7, -3, 1), S(-7, 5, 1), S(7, 5, 1), S(0, -7, 0.8f)),
            Pit("Broken Ice", Region.Frost, S(-5, -4, 0.9f), S(5, -4, 0.9f), S(-8, 3, 0.8f), S(8, 3, 0.8f), S(0, 9, 0.8f)),
            Pit("Throne of Roots", Region.Rot, S(-6.5f, -5, 0.9f), S(6.5f, -5, 0.9f), S(-6.5f, 6, 0.9f), S(6.5f, 6, 0.9f)),
            Pit("Under the Fifth Bell", Region.Capital, S(-6, -5, 0.8f), S(6, -5, 0.8f), S(-9, 2, 0.8f), S(9, 2, 0.8f), S(-4, 9, 0.8f), S(4, 9, 0.8f)),
        };

        public static ArenaDef Make(string name, Region region, string[] half)
        {
            int w = half[0].Length, rows = half.Length, deep = rows * 2 - 1;
            var cells = new char[w, deep];          // row 0 is the own base, row deep - 1 the other one
            for (int r = 0; r < rows; r++)
            {
                if (half[r].Length != w) throw new InvalidOperationException(name + ": row " + r + " has " + half[r].Length + " letters, not " + w);
                for (int x = 0; x < w; x++)
                {
                    cells[x, rows - 1 - r] = half[r][x];
                    if (r > 0) cells[w - 1 - x, rows - 1 + r] = half[r][x];
                    else if (half[0][x] != half[0][w - 1 - x]) throw new InvalidOperationException(name + ": the middle row must read the same from both sides");
                }
            }

            const float c = Grid.Cell;
            float x0 = -(w - 1) / 2f * c, z0 = -(rows - 1) * c;
            var blocks = new List<Block>();
            var solids = new List<Solid>();
            var bushes = new List<V2>(); var packs = new List<V2>(); var posts = new List<V2>();
            var spawns = new[] { new List<V2>(), new List<V2>() };
            var used = new bool[w, deep];
            for (int z = 0; z < deep; z++)
                for (int x = 0; x < w; x++)
                {
                    char ch = cells[x, z];
                    var p = new V2(x0 + x * c, z0 + z * c);
                    if (ch == 'o') solids.Add(new Solid(p.X, p.Z, 0.7f));
                    else if (ch == 'b') bushes.Add(p);
                    else if (ch == 'h') packs.Add(p);
                    else if (ch == 'P' || ch == 'Q') posts.Add(p);
                    else if (ch == 'S') spawns[z < rows - 1 || z == rows - 1 && x < w / 2 ? 0 : 1].Add(p);
                    if (used[x, z] || ch != '#' && ch != '=' && ch != '~') continue;
                    // Neighbouring cells become one box, so nobody gets caught on a seam.
                    int right = x, up = z;
                    while (right + 1 < w && cells[right + 1, z] == ch && !used[right + 1, z]) right++;
                    while (up + 1 < deep)
                    {
                        bool full = true;
                        for (int k = x; k <= right; k++) if (cells[k, up + 1] != ch || used[k, up + 1]) full = false;
                        if (!full) break;
                        up++;
                    }
                    for (int k = x; k <= right; k++) for (int n = z; n <= up; n++) used[k, n] = true;
                    blocks.Add(new Block(x0 + (x + right) / 2f * c, z0 + (z + up) / 2f * c, (right - x + 1) * c / 2, (up - z + 1) * c / 2, ch == '#' ? BlockKind.Wall : ch == '=' ? BlockKind.Low : BlockKind.Water));
                }
            float hx = w * c / 2, hz = deep * c / 2;
            return new ArenaDef
            {
                Name = name, Region = region, HalfX = hx, HalfZ = hz, Radius = (float)Math.Sqrt(hx * hx + hz * hz) + 1, Solids = solids.ToArray(), Blocks = blocks.ToArray(),
                Bushes = bushes.ToArray(), Packs = packs.ToArray(), Posts = posts.ToArray(), Spawns = new[] { spawns[0].ToArray(), spawns[1].ToArray() }
            };
        }
    }

    // Ways around walls. Every goal gets one field of distances, and everybody who goes there uses it.
    public class Nav
    {
        const float Cell = 0.75f, Body = 0.48f;
        const int Most = 40, Far = int.MaxValue;
        readonly ArenaDef arena;
        readonly int w, h;
        readonly float x0, z0;
        readonly bool[] free;
        readonly Dictionary<int, int[]> fields = new Dictionary<int, int[]>();
        readonly Queue<int> order = new Queue<int>();
        readonly List<int>[] buckets = new List<int>[8];
        static readonly int[] Dx = { 1, -1, 0, 0, 1, 1, -1, -1 }, Dz = { 0, 0, 1, -1, 1, -1, 1, -1 };

        public Nav(ArenaDef a)
        {
            arena = a;
            float hx = a.Boxed ? a.HalfX : a.Radius, hz = a.Boxed ? a.HalfZ : a.Radius;
            w = (int)Math.Ceiling(hx * 2 / Cell); h = (int)Math.Ceiling(hz * 2 / Cell);
            x0 = -w * Cell / 2; z0 = -h * Cell / 2;
            free = new bool[w * h];
            for (int i = 0; i < free.Length; i++)
            {
                V2 p = Mid(i);
                free[i] = (a.Inside(p, Body) - p).Len < 0.01f && !a.Map.Hits(p, Body, true);
                foreach (Patch q in a.Patches) if (q.Damage > 0 && (p - new V2(q.X, q.Z)).Len < q.R) free[i] = false;
            }
            for (int i = 0; i < 8; i++) buckets[i] = new List<int>();
        }

        V2 Mid(int i) { return new V2(x0 + (i % w + 0.5f) * Cell, z0 + (i / w + 0.5f) * Cell); }

        int At(V2 p)
        {
            int x = Math.Max(0, Math.Min(w - 1, (int)((p.X - x0) / Cell))), z = Math.Max(0, Math.Min(h - 1, (int)((p.Z - z0) / Cell)));
            if (free[z * w + x]) return z * w + x;
            // Standing right at a wall: take the closest free cell.
            int best = -1; float bestGap = 99;
            for (int dz = -3; dz <= 3; dz++)
                for (int dx = -3; dx <= 3; dx++)
                {
                    int nx = x + dx, nz = z + dz;
                    if (nx < 0 || nz < 0 || nx >= w || nz >= h || !free[nz * w + nx]) continue;
                    float gap = (Mid(nz * w + nx) - p).Len;
                    if (gap < bestGap) { bestGap = gap; best = nz * w + nx; }
                }
            return best;
        }

        public bool Free(V2 p) { int x = (int)Math.Floor((p.X - x0) / Cell), z = (int)Math.Floor((p.Z - z0) / Cell); return x >= 0 && z >= 0 && x < w && z < h && free[z * w + x]; }

        int[] Field(int goal)
        {
            int[] d;
            if (fields.TryGetValue(goal, out d)) return d;
            if (order.Count >= Most) { int old = order.Dequeue(); d = fields[old]; fields.Remove(old); } else d = new int[free.Length];
            for (int i = 0; i < d.Length; i++) d[i] = Far;
            d[goal] = 0;
            buckets[0].Add(goal);
            int empty = 0;
            for (int now = 0; empty < 8; now++)
            {
                List<int> b = buckets[now & 7];
                if (b.Count == 0) { empty++; continue; }
                empty = 0;
                for (int k = 0; k < b.Count; k++)
                {
                    int c = b[k];
                    if (d[c] != now) continue;
                    int x = c % w, z = c / w;
                    for (int n = 0; n < 8; n++)
                    {
                        int nx = x + Dx[n], nz = z + Dz[n];
                        if (nx < 0 || nz < 0 || nx >= w || nz >= h) continue;
                        int q = nz * w + nx, cost = now + (n < 4 ? 5 : 7);
                        if (!free[q] || cost >= d[q] || n >= 4 && (!free[z * w + nx] || !free[nz * w + x])) continue;
                        d[q] = cost;
                        buckets[cost & 7].Add(q);
                    }
                }
                b.Clear();
            }
            fields[goal] = d;
            order.Enqueue(goal);
            return d;
        }

        // Metres to walk, or a very large number.
        public float Distance(V2 from, V2 goal)
        {
            int a = At(from), b = At(goal);
            if (a < 0 || b < 0) return 9999;
            int v = Field(b)[a];
            return v == Far ? 9999 : v * Cell / 5;
        }

        // The direction to walk now.
        public V2 Toward(V2 from, V2 goal)
        {
            V2 to = goal - from;
            if (to.Len < 0.3f) return new V2(0, 0);
            if (to.Len < 9 && arena.Map.Walks(from, goal, Body)) return to.Norm;
            int c = At(from), g = At(goal);
            if (c < 0 || g < 0) return to.Norm;
            int[] d = Field(g);
            if (d[c] == Far) return to.Norm;
            // Follow the field a few steps and walk straight to the last point that can be reached directly.
            V2 best = Mid(c);
            for (int i = 0; i < 12 && c != g; i++)
            {
                int next = -1, least = d[c], x = c % w, z = c / w;
                for (int n = 0; n < 8; n++)
                {
                    int nx = x + Dx[n], nz = z + Dz[n];
                    if (nx < 0 || nz < 0 || nx >= w || nz >= h) continue;
                    int q = nz * w + nx;
                    if (d[q] >= least || n >= 4 && (!free[z * w + nx] || !free[nz * w + x])) continue;
                    least = d[q]; next = q;
                }
                if (next < 0) break;
                c = next;
                if (i > 0 && !arena.Map.Walks(from, Mid(c), Body - 0.04f)) break;
                best = Mid(c);
            }
            V2 way = best - from;
            return way.Len < 0.1f ? to.Norm : way.Norm;
        }
    }
}
