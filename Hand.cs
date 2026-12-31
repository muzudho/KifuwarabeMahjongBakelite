namespace Bakelite;

public static class Tile
{
    public static string Name(int t) => t >= 27 ? "東南西北白發中"[t - 27].ToString() : $"{t % 9 + 1}{"萬筒索"[t / 9]}";
    public static bool Outside(int t) => t >= 27 || t % 9 is 0 or 8;
    public static int Next(int t) => t < 27 ? t / 9 * 9 + (t + 1) % 9 :
        t < 31 ? 27 + (t - 26) % 4 : 31 + (t - 30) % 3;
    public static int[] Count(IEnumerable<int> tiles)
    {
        var counts = new int[34];
        foreach (int tile in tiles) counts[tile]++;
        return counts;
    }
}

public record Group(int Start, bool Triplet)
{
    public int[] Tiles => Triplet ? [Start, Start, Start] : [Start, Start + 1, Start + 2];
    public bool Includes(int t) => Triplet ? t == Start : t >= Start && t <= Start + 2;
}

// 役のある分解だけを採用する。和了牌がどの面子に入ったかで平和・三暗刻が変わる。
public static class Hand
{
    public static int[] Waits(int[] tiles, int open)
    {
        int[] counts = Tile.Count(tiles);
        var result = new List<int>();
        for (int i = 0; i < 34; i++)
        {
            if (counts[i] >= 4) continue;
            counts[i]++;
            if (Complete(counts, open)) result.Add(i);
            counts[i]--;
        }
        return result.ToArray();
    }

    static bool Orphans(int[] c) => Enumerable.Range(0,34).All(i => Tile.Outside(i) == (c[i] > 0));
    static bool Pairs(int[] c) => c.Count(v => v == 2) == 7;

    static bool Complete(int[] c, int open)
    {
        if (open == 0 && (Orphans(c) || Pairs(c))) return true;
        for (int i = 0; i < 34; i++)
        {
            if (c[i] < 2) continue;
            c[i] -= 2;
            bool ok = Melds(c, 0);
            c[i] += 2;
            if (ok) return true;
        }
        return false;
    }

    static bool Melds(int[] c, int i)
    {
        while (i < 34 && c[i] == 0) i++;
        if (i == 34) return true;
        if (c[i] >= 3)
        {
            c[i] -= 3;
            bool ok = Melds(c, i);
            c[i] += 3;
            if (ok) return true;
        }
        if (i >= 27 || i % 9 >= 7 || c[i+1] == 0 || c[i+2] == 0) return false;
        c[i]--; c[i+1]--; c[i+2]--;
        bool sequence = Melds(c, i);
        c[i]++; c[i+1]++; c[i+2]++;
        return sequence;
    }

    public static string? Win(int[] tiles, Group[] open, int seat, bool ready, bool draw, bool last)
    {
        if (tiles.Length != 14 - 3 * open.Length) return null;
        int[] c = Tile.Count(tiles);
        if (c.Any(n => n > 4) || !Complete(c, open.Length)) return null;
        if (open.Length == 0 && Orphans(c)) return "国士無双";
        var all = tiles.Concat(open.SelectMany(g => g.Tiles)).ToArray();
        var yaku = new List<string>();
        if (ready) yaku.Add("リーチ");
        if (draw && open.Length == 0) yaku.Add("門前清自摸和");
        if (last) yaku.Add(draw ? "海底摸月" : "河底撈魚");
        if (all.All(t => !Tile.Outside(t))) yaku.Add("断么九");
        if (all.All(Tile.Outside)) yaku.Add(all.All(t => t >= 27) ? "字一色" : all.All(t => t < 27) ? "清老頭" : "混老頭");
        if (all.Where(t => t < 27).Select(t => t / 9).Distinct().Count() == 1)
            yaku.Add(all.Any(t => t >= 27) ? "混一色" : "清一色");
        if (all.All(t => t is 19 or 20 or 21 or 23 or 25 or 32)) yaku.Add("緑一色");
        if (open.Length == 0 && Pairs(c)) return string.Join("・", yaku.Append("七対子"));
        for (int pair = 0; pair < 34; pair++)
        {
            if (c[pair] < 2) continue;
            c[pair] -= 2;
            foreach (var groups in Decompose(c, []))
            {
                var tags = new List<string>(yaku);
                var sets = groups.Concat(open).ToArray();
                var runs = sets.Where(g => !g.Triplet).Select(g => g.Start).ToArray();
                var triples = sets.Where(g => g.Triplet).Select(g => g.Start).ToArray();
                if (runs.Length == 0) tags.Add("対々和");
                if (open.Length == 0)
                {
                    if (runs.Length == 4 && pair != 27 && pair != seat + 27 && pair < 31 &&
                        runs.Any(i => (tiles[^1] == i && i % 9 != 6) || (tiles[^1] == i + 2 && i % 9 != 0)))
                        tags.Add("平和");
                    int copies = runs.GroupBy(i => i).Sum(g => g.Count()/2);
                    if (copies > 0) tags.Add(copies == 2 ? "二盃口" : "一盃口");
                }
                int concealed = groups.Count(g => g.Triplet);
                if (!draw && pair != tiles[^1] && !groups.Any(g => !g.Triplet && g.Includes(tiles[^1]))) concealed--;
                if (concealed >= 3) tags.Add(concealed == 4 ? "四暗刻" : "三暗刻");
                if (runs.Length > 0 && Tile.Outside(pair) && sets.All(g => g.Tiles.Any(Tile.Outside)))
                    tags.Add(all.Any(i => i >= 27) ? "混全帯么九" : "純全帯么九");
                if (runs.Any(i => i % 9 == 0 && runs.Contains(i+3) && runs.Contains(i+6))) tags.Add("一気通貫");
                if (runs.Any(i => i < 9 && runs.Contains(i+9) && runs.Contains(i+18))) tags.Add("三色同順");
                if (triples.Any(i => i < 9 && triples.Contains(i+9) && triples.Contains(i+18))) tags.Add("三色同刻");
                if (triples.Contains(27)) tags.Add("場風 東");
                if (triples.Contains(27+seat)) tags.Add("自風 " + Tile.Name(27+seat));
                foreach (int i in triples.Where(i => i >= 31)) tags.Add("役牌 " + Tile.Name(i));
                int dragons = triples.Count(i => i >= 31);
                if (dragons == 3) tags.Add("大三元");
                if (dragons == 2 && pair >= 31) tags.Add("小三元");
                int winds = triples.Count(i => i is >= 27 and <= 30);
                if (winds == 4) tags.Add("大四喜");
                if (winds == 3 && pair is >= 27 and <= 30) tags.Add("小四喜");
                if (tags.Count > 0) return string.Join("・", tags);
            }
            c[pair] += 2;
        }
        return null;
    }

    static IEnumerable<Group[]> Decompose(int[] counts, List<Group> current)
    {
        int i = Array.FindIndex(counts, n => n > 0);
        if (i == -1) { yield return current.ToArray(); yield break; }
        foreach (var group in new[] {new Group(i,true), new Group(i,false)})
        {
            if (!group.Triplet && (i >= 27 || i % 9 >= 7)) continue;
            var tiles = group.Tiles;
            foreach (int t in tiles) counts[t]--;
            current.Add(group);
            if (tiles.All(t => counts[t] >= 0))
                foreach (var answer in Decompose(counts, current)) yield return answer;
            current.RemoveAt(current.Count - 1);
            foreach (int t in tiles) counts[t]++;
        }
    }
}
