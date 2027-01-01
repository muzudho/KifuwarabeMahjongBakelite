namespace Bakelite;

public record Award(string Name, int Han);
public record Score(Award[] Awards, int Fu, int Han, int Yakuman, string Limit,
    int Ron, int DealerPays, int ChildPays)
{
    public int Points => Ron + DealerPays + (DealerPays == 0 ? 3 : 2) * ChildPays;
    public string Yaku => string.Join("・", Awards.Select(a => a.Name));

    // 支払いは各家ごとに100点単位で切り上げる。東家のツモでは子３人が同額を払う。
    internal static Score Calculate(Award[] awards, int fu, bool dealer, bool draw, int honba = 0)
    {
        int han = awards.Sum(a => a.Han);
        int yakuman = awards.Count(a => a.Han == 0);
        int basic = yakuman > 0 ? 8000 * yakuman : han switch
        {
            >= 13 => 8000, >= 11 => 6000, >= 8 => 4000, >= 6 => 3000,
            >= 5 => 2000, _ => Math.Min(2000, fu << (han + 2))
        };
        string limit = yakuman > 1 ? $"{yakuman}倍役満" : yakuman == 1 ? "役満" : basic switch
        {
            8000 => "数え役満", 6000 => "三倍満", 4000 => "倍満", 3000 => "跳満", 2000 => "満貫", _ => ""
        };
        int Pay(int factor) => (basic * factor + 99) / 100 * 100 + honba * (draw ? 100 : 300);
        return new(awards, yakuman > 0 ? 0 : fu, han, yakuman, limit,
            draw ? 0 : Pay(dealer ? 6 : 4), draw && !dealer ? Pay(2) : 0, draw ? Pay(dealer ? 2 : 1) : 0);
    }
}

public static partial class Hand
{
    public static string? Win(int[] tiles, Group[] open, int seat, bool ready, bool draw, bool last)
        => Evaluate(tiles, open, seat, ready, draw, last)?.Yaku;

    // 末尾が和了牌。七対子と通常形、同じ牌を使う複数の待ちをすべて比較する。
    public static Score? Evaluate(int[] tiles, Group[] open, int seat, bool ready, bool draw, bool last,
        int indicator = -1, int hidden = -1, int round = 0, int honba = 0,
        bool ippatsu = false, bool rinshan = false, bool chankan = false,
        int[]? indicators = null, int[]? ura = null, bool doubleReady = false, bool firstTurn = false)
    {
        bool closed = open.All(g => g.Concealed);
        int kans = open.Count(g => g.Kan);
        if (tiles.Length != 14 - 3 * open.Length || (ready && !closed)) return null;
        int[] c = Tile.Count(tiles);
        if (!Complete(c, open.Length)) return null;
        var physical = tiles.Concat(open.SelectMany(g => g.Tiles)).ToArray();
        int red = physical.Count(t => t >= 34);
        var all = physical.Select(Tile.Base).ToArray();
        if (Tile.Count(all).Any(n => n > 4)) return null;
        var common = new List<Award>();
        if (firstTurn && draw && open.Length == 0) common.Add(new(seat == 0 ? "天和" : "地和",0));
        if (open.Length == 0 && Orphans(c))
            return Score.Calculate([..common,new("国士無双",0)],0,seat == 0,draw,honba);
        if (open.Length == 0 && all.All(t => t < 27 && t/9 == all[0]/9))
        {
            int start = all[0]/9*9;
            if (Enumerable.Range(0,9).All(i => c[start+i] >= (i is 0 or 8 ? 3 : 1)))
                common.Add(new("九蓮宝燈",0));
        }
        if (ready) common.Add(new(doubleReady ? "ダブルリーチ" : "リーチ",doubleReady ? 2 : 1));
        if (draw && closed) common.Add(new("門前清自摸和",1));
        if (ippatsu && ready) common.Add(new("一発",1));
        if (draw && rinshan) common.Add(new("嶺上開花",1));
        if (!draw && chankan) common.Add(new("槍槓",1));
        if (kans == 3) common.Add(new("三槓子",2));
        if (kans == 4) common.Add(new("四槓子",0));
        if (last && !rinshan && !chankan) common.Add(new(draw ? "海底摸月" : "河底撈魚",1));
        if (all.All(t => !Tile.Outside(t))) common.Add(new("断么九",1));
        bool honors = all.Any(t => t >= 27);
        if (all.All(Tile.Outside))
        {
            if (all.All(t => t >= 27)) common.Add(new("字一色",0));
            else if (!honors) common.Add(new("清老頭",0));
            else common.Add(new("混老頭",2));
        }
        if (all.Where(t => t < 27).Select(t => t / 9).Distinct().Count() == 1)
            common.Add(new(honors ? "混一色" : "清一色", (honors ? 3 : 6) - (closed ? 0 : 1)));
        if (all.All(t => t is 19 or 20 or 21 or 23 or 25 or 32)) common.Add(new("緑一色",0));

        Score? best = null;
        void Consider(List<Award> awards, int fu)
        {
            if (awards.Count == 0) return; // ドラだけでは和了できない。
            if (awards.Any(a => a.Han == 0)) awards.RemoveAll(a => a.Han > 0);
            else
            {
                AddBonus("ドラ", indicators ?? [indicator]);
                if (red > 0) awards.Add(new("赤ドラ",red));
                if (ready) AddBonus("裏ドラ", ura ?? [hidden]);
            }
            void AddBonus(string name, int[] markers)
            {
                int copies = markers.Where(m => m >= 0).Sum(m => all.Count(t => t == Tile.Next(Tile.Base(m))));
                if (copies > 0) awards.Add(new(name,copies));
            }
            var score = Score.Calculate(awards.ToArray(),fu,seat == 0,draw,honba);
            if (best == null || (score.Points,score.Yakuman,score.Han,score.Fu)
                .CompareTo((best.Points,best.Yakuman,best.Han,best.Fu)) > 0) best = score;
        }

        if (open.Length == 0 && Pairs(c)) Consider([..common, new("七対子",2)],25);
        int win = Tile.Base(tiles[^1]);
        for (int pair = 0; pair < 34; pair++)
        {
            if (c[pair] < 2) continue;
            c[pair] -= 2;
            foreach (var groups in Decompose(c, []))
            {
                var sets = groups.Concat(open).ToArray();
                var runs = sets.Where(g => !g.Triplet).Select(g => g.Start).ToArray();
                var triples = sets.Where(g => g.Triplet).Select(g => g.Start).ToArray();
                var tags = new List<Award>(common);
                if (runs.Length == 0) tags.Add(new("対々和",2));
                if (closed)
                {
                    int copies = runs.GroupBy(i => i).Sum(g => g.Count()/2);
                    if (copies > 0) tags.Add(copies == 2 ? new("二盃口",3) : new("一盃口",1));
                }
                if (runs.Length > 0 && Tile.Outside(pair) && sets.All(g => g.Tiles.Any(Tile.Outside)))
                    tags.Add(new(honors ? "混全帯么九" : "純全帯么九", (honors ? 2 : 3) - (closed ? 0 : 1)));
                if (runs.Any(i => i % 9 == 0 && runs.Contains(i+3) && runs.Contains(i+6))) tags.Add(new("一気通貫",closed ? 2 : 1));
                if (runs.Any(i => i < 9 && runs.Contains(i+9) && runs.Contains(i+18))) tags.Add(new("三色同順",closed ? 2 : 1));
                if (triples.Any(i => i < 9 && triples.Contains(i+9) && triples.Contains(i+18))) tags.Add(new("三色同刻",2));
                if (triples.Contains(27+round)) tags.Add(new("場風 " + Tile.Name(27+round),1));
                if (triples.Contains(27+seat)) tags.Add(new("自風 " + Tile.Name(27+seat),1));
                foreach (int i in triples.Where(i => i >= 31)) tags.Add(new("役牌 " + Tile.Name(i),1));
                int dragons = triples.Count(i => i >= 31);
                if (dragons == 3) tags.Add(new("大三元",0));
                if (dragons == 2 && pair >= 31) tags.Add(new("小三元",2));
                int winds = triples.Count(i => i is >= 27 and <= 30);
                if (winds == 4) tags.Add(new("大四喜",0));
                if (winds == 3 && pair is >= 27 and <= 30) tags.Add(new("小四喜",0));

                // 連風牌は場風・自風にそれぞれ２符。ロンで完成した刻子は明刻。
                int pairFu = (pair == 27 + round ? 2 : 0) + (pair == seat + 27 ? 2 : 0) + (pair >= 31 ? 2 : 0);
                for (int index = -1; index < groups.Length; index++)
                {
                    Group? target = index < 0 ? null : groups[index];
                    if (!(target?.Includes(win) ?? pair == win)) continue;
                    bool twoSided = target is { Triplet:false } &&
                        ((win == target.Start && win % 9 != 6) || (win == target.Start+2 && win % 9 != 2));
                    int fu = 20 + pairFu;
                    if (target == null || (!target.Triplet && !twoSided)) fu += 2;
                    int concealed = 0;
                    for (int i = 0; i < sets.Length; i++)
                    {
                        if (!sets[i].Triplet) continue;
                        bool hiddenSet = sets[i].Concealed || (i < groups.Length && (draw || index != i));
                        if (hiddenSet) concealed++;
                        fu += (sets[i].Kan ? 4 : 1) * (hiddenSet ? 4 : 2) * (Tile.Outside(sets[i].Start) ? 2 : 1);
                    }
                    var awards = new List<Award>(tags);
                    if (concealed >= 3) awards.Add(new(concealed == 4 ? "四暗刻" : "三暗刻",concealed == 4 ? 0 : 2));
                    bool pinfu = closed && fu == 20;
                    if (pinfu) awards.Add(new("平和",1));
                    if (draw && !pinfu) fu += 2;
                    if (!draw && closed) fu += 10;
                    if (!closed && fu == 20) fu = 30;
                    Consider(awards,(fu + 9) / 10 * 10);
                }
            }
            c[pair] += 2;
        }
        return best;
    }
}
