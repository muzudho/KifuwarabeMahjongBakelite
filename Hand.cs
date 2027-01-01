namespace Bakelite;

public static class Tile
{
    // 34～36 は赤五萬・赤五筒・赤五索。面子・待ちの比較時だけ通常牌へ戻す。
    public static int Base(int t) => t >= 34 ? 4 + 9*(t-34) : t;
    // 種類・数字の順。同じ５は通常牌、赤牌の順。
    public static int SortKey(int t) => Base(t) * 2 + (t >= 34 ? 1 : 0);
    public static string Name(int t) => t >= 34 ? "赤" + Name(Base(t)) : t >= 27 ? "東南西北白發中"[t - 27].ToString() : $"{t % 9 + 1}{"萬筒索"[t / 9]}";
    public static bool Outside(int t) => t >= 27 || t % 9 is 0 or 8;
    public static int Next(int t) => t < 27 ? t / 9 * 9 + (t + 1) % 9 :
        t < 31 ? 27 + (t - 26) % 4 : 31 + (t - 30) % 3;
    public static int[] Count(IEnumerable<int> tiles)
    {
        var counts = new int[34];
        foreach (int tile in tiles) counts[Base(tile)]++;
        return counts;
    }
}

public record Group(int Start, bool Triplet, bool Kan = false, bool Concealed = false, bool Red = false)
{
    public int[] Tiles
    {
        get
        {
            int[] tiles = Kan ? [Start,Start,Start,Start] : Triplet ? [Start,Start,Start] : [Start,Start+1,Start+2];
            if (Red)
            {
                int five = Array.FindIndex(tiles,t => t < 27 && t % 9 == 4);
                tiles[five] = 34 + Start / 9;
            }
            return tiles;
        }
    }

    public bool Includes(int t) => Triplet ? t == Start : t >= Start && t <= Start + 2;
}

// 役のある分解だけを採用する。和了牌がどの面子に入ったかで平和・三暗刻が変わる。
public static partial class Hand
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

    // 立直後は待ちが一致し、どの和了形でも元の３枚が独立した暗刻のときだけ認める。
    internal static bool CanQuad(int[] hand, int open)
    {
        int tile = Tile.Base(hand[^1]);
        var before = hand[..^1].Select(Tile.Base).ToArray();
        if (before.Count(t => t == tile) != 3) return false;
        var waits = Waits(before,open);
        if (waits.Length == 0 || !waits.SequenceEqual(Waits(before.Where(t => t != tile).ToArray(),open+1))) return false;
        foreach (int win in waits)
        {
            var counts = Tile.Count(before.Append(win));
            for (int pair = 0; pair < 34; pair++)
            {
                if (counts[pair] < 2) continue;
                counts[pair] -= 2;
                if (Decompose(counts,[]).Any(sets => !sets.Any(g => g.Triplet && g.Start == tile))) return false;
                counts[pair] += 2;
            }
        }
        return true;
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
