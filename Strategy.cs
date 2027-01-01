namespace Bakelite;

public static class Strategy
{
    public static Move Choose(View v, Random random, bool randomOnly = false)
    {
        if (v.Legal.Length == 0 || v.Seat is < 0 or > 3 || v.Hand.Length > 14 || v.Hand.Any(t => t is < 0 or > 36))
            throw new ArgumentException("Invalid view");
        if (v.Legal.FirstOrDefault(m => m.Kind is "ron" or "tsumo") is { } win) return win;
        if (randomOnly) return v.Legal[random.Next(v.Legal.Length)];
        if (v.Legal.Contains(new Move("kyuushu"))) return new("kyuushu");
        if (v.From >= 0)
        {
            // A very small call policy: open only for a secured value triplet.
            int t = Tile.Base(v.Offered);
            return v.Legal.FirstOrDefault(m => m.Kind is "pon" or "daiminkan" && (t >= 31 || t == 27 + v.RoundWind || t == 27 + v.Seat))
                ?? v.Legal.First(m => m.Kind == "pass");
        }
        if (v.Legal.Length == 1) return v.Legal[0];
        if (v.Legal.FirstOrDefault(m => m.Kind is "ankan" or "kakan") is { } kan) return kan;
        int[] count = Tile.Count(v.Hand);
        int[] visible = Tile.Count(v.Hand.Concat(v.Rivers.SelectMany(r => r).Where(d => !d.Claimed).Select(d => d.Tile))
            .Concat(v.Open.SelectMany(gs => gs).SelectMany(g => g.Tiles)));
        double Score(Move m)
        {
            int t = Tile.Base(m.Tile);
            count[t]--;
            double score = Shape(count) - (m.Tile >= 34 ? 6 : 0);
            if (m.Kind == "riichi")
            {
                var list = new List<int>(v.Hand);
                list.Remove(m.Tile);
                score += 1000 + Hand.Waits(list.ToArray(),v.Open[v.Seat].Length).Sum(i => Math.Max(0,4-visible[i])) * 5;
            }
            for (int s = 0; s < 4; s++)
                if (s != v.Seat && v.Rivers[s].Any(d => d.Ready) && v.Rivers[s].Any(d => Tile.Base(d.Tile) == t)) score += 13;
            count[t]++;
            return score;
        }
        return v.Legal.OrderByDescending(Score).ThenBy(_ => random.Next()).First();
    }

    // 分解後の面子、対子、両面・嵌張の候補を比較する。
    static double Shape(int[] counts)
    {
        int[] c = (int[])counts.Clone();
        double value = 0;
        for (int i = 0; i < 34; i++)
        {
            if (c[i] >= 3) { c[i] -= 3; value += 12; }
            while (i < 27 && i%9 <= 6 && c[i] > 0 && c[i+1] > 0 && c[i+2] > 0)
            {
                c[i]--; c[i+1]--; c[i+2]--;
                value += 12;
            }
        }
        for (int i = 0; i < 34; i++)
        {
            if (c[i] == 0) continue;
            if (c[i] == 2) value += 5;
            if (i >= 27) continue;
            if (!Tile.Outside(i)) value += 0.4;
            if (i%9 < 8 && c[i+1] > 0) value += i%9 is 0 or 7 ? 2.0 : 3.5;
            if (i%9 < 7 && c[i+2] > 0) value += 1.5;
        }
        return value;
    }
}
