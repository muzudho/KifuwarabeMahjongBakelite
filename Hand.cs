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
