namespace Bakelite;

static class Checks
{
    static void Verify(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
    }

    static int[] Wall(int[] east, int[] south, int draw)
    {
        var rest = Enumerable.Range(0,136).Select(i => i/4).ToList();
        foreach (int tile in east.Concat(south).Append(draw)) Verify(rest.Remove(tile), "wall");
        var tiles = new List<int>();
        for (int i = 0; i < 13; i++)
        {
            tiles.Add(east[i]); tiles.Add(south[i]);
            tiles.Add(rest[0]); tiles.Add(rest[1]);
            rest.RemoveRange(0,2);
        }
        // 精算テストは表示牌を西（ドラ北）で固定する。
        int marker = rest.IndexOf(29);
        (rest[marker],rest[^6]) = (rest[^6],rest[marker]);
        return [..tiles,draw,..rest];
    }

    static void CheckScoring()
    {
        int[] pinfu = [0,1,2,3,4,5,10,11,12,16,16,22,23,24];
        Score? Win(int[] hand, bool draw = false, int seat = 1, bool ready = false)
            => Hand.Evaluate(hand,[],seat,ready,draw,false);
        Verify(Win(pinfu) is { Fu:30, Han:1, Ron:1000 }, "平和ロン");
        Verify(Win(pinfu,true) is { Fu:20, Han:2, ChildPays:400, DealerPays:700, Points:1500 }, "平和ツモ");
        Verify(Win(pinfu,true,0) is { ChildPays:700, DealerPays:0, Points:2100 }, "親ツモ");
        Verify(Win(pinfu,false,0) is { Ron:1500 }, "親ロン");
        Verify(Win([0,1,2,3,4,5,10,11,12,16,16,22,24,23]) == null, "嵌張に平和なし");
        Verify(Win([3,4,5,10,11,12,16,16,22,23,24,0,1,2]) == null, "辺張に平和なし");
        Verify(Win([0,0,2,2,6,6,9,9,21,21,31,31,32,32]) is { Fu:25, Han:2, Ron:1600 }, "七対子");
        var high = Win([0,0,1,1,2,2,12,12,13,13,14,14,33,33]);
        Verify(high is { Fu:40, Han:3, Ron:5200 } && high.Yaku == "二盃口","七対子より高い二盃口");
        Verify(Win([0,1,2,3,4,5,10,11,12,22,23,24,27,27],false,0,true)
            is { Fu:40, Ron:2000 }, "連風牌４符・単騎２符");
        Verify(Win([0,1,2,12,13,14,18,19,20,33,33,33,31,31],false,1,true)
            is { Fu:50, Han:2, Ron:3200 }, "三元牌と単騎");
        int[] sets = [0,0,0,12,12,12,20,20,20,33,33,31,31,31];
        Verify(Win(sets) is { Fu:60, Han:5, Ron:8000 }, "ロンの明刻・対々和・三暗刻");
        Verify(Win(sets,true) is { Yakuman:1, Points:32000, Yaku:"四暗刻" }, "四暗刻ツモ");
        Verify(Win([27,27,27,28,28,28,29,29,29,30,30,30,31,31],true,0)
            is { Yakuman:3, Points:144000 }, "字一色・大四喜・四暗刻");
        Verify(Hand.Evaluate([0,1,2,12,13,14,24,25,26,28,28],[new(3,false)],2,false,false,false,0) == null, "ドラだけ");
        Verify(Hand.Evaluate(pinfu,[],1,true,false,false,8,15) is { Han:5, Ron:8000 }, "ドラと裏ドラ");
        Verify(Hand.Evaluate(pinfu,[],1,false,false,false,8,15) is { Han:2, Ron:2000 }, "裏ドラなし");
        foreach (var (han, points) in new[] { (4,7700),(5,8000),(6,12000),(8,16000),(11,24000),(13,32000) })
            Verify(Score.Calculate([new("検証",han)],30,false,false).Ron == points, $"30符{han}翻");
    }

    static void CheckDraws()
    {
        int[] waiting = [0,1,2,3,4,5,10,11,12,22,23,24,27];
        int[] scattered = [6,8,9,13,15,17,18,20,25,28,29,30,31];
        for (int count = 0; count <= 4; count++)
        {
            var tiles = new List<int>();
            for (int i = 0; i < 13; i++)
                for (int seat = 0; seat < 4; seat++)
                    tiles.Add(seat < count ? waiting[i] : scattered[i]);
            var used = Tile.Count(tiles);
            for (int tile = 33; tile >= 0; tile--)
                tiles.AddRange(Enumerable.Repeat(tile,4-used[tile]));
            var game = new Table(tiles.ToArray());
            while (game.Result == null)
            {
                if (game.From >= 0) game.Play(new("pass"));
                else game.Play(new(count > 0 && game.History.Count == 0 ? "riichi" : "discard", game.Observe().Hand[^1]));
            }
            Verify(game.Tenpai?.Count(t => t) == count, "流局時の聴牌者数");
            Verify(game.Pot == (count > 0 ? 1000 : 0), "流局供託");
            int[] expected = count switch
            {
                1 => [3000,-1000,-1000,-1000],
                2 => [1500,1500,-1500,-1500],
                3 => [1000,1000,1000,-3000],
                _ => [0,0,0,0]
            };
            Verify(game.Transfers.SequenceEqual(expected), $"聴牌{count}人の精算");
        }
    }

    public static void Run()
    {
        CheckScoring();
        CheckDraws();
        int[] hand = [0,1,2,3,4,5,10,11,12,22,23,24,27];
        Verify(Hand.Win([..hand,27], [],0,false,true,false) != null, "tsumo");
        Verify(Hand.Win([..hand,27], [],0,false,false,false) == null, "no yaku");
        Verify(Hand.Win([..hand,27], [],0,true,false,false) == "リーチ", "ready");
        Verify(Hand.Waits(hand,0).SequenceEqual([27]), "single wait");
        Verify(Hand.Win([0,8,9,17,18,26,27,28,29,30,31,32,33,33],[],0,false,false,false) == "国士無双", "kokushi");
        Verify(Hand.Win([0,0,2,2,6,6,9,9,21,21,31,31,32,32],[],0,false,false,false) == "七対子", "pairs");
        Verify(Hand.Win([0,0,0,0,1,1,2,2,3,3,4,4,32,32],[],0,false,false,false) == null,"quad is not two pairs");
        Verify(Hand.Win([0,1,2,12,13,14,24,25,26,28,28],[new(31,true)],2,false,false,false) != null,"open dragon");
        Verify(Hand.Win([0,1,2,12,13,14,24,25,26,28,28],[new(3,false)],2,false,false,false) == null,"open without yaku");
        int[] south = [31,31,31,3,4,5,12,13,14,20,21,22,33];
        var ron = new Table(Wall(hand,south,33));
        ron.Play(new("discard",33));
        Verify(ron.Seat == 1 && ron.Legal.Contains(new("ron",33)), "ron offer");
        ron.Play(new("ron",33));
        Verify(ron.Winner == 1 && ron.Result == "ロン", "winner");
        Verify(ron.Score is { Fu:50, Han:1, Ron:1600 } && ron.Points(0) == 23400 && ron.Points(1) == 26600, "子ロン精算");
        var declaration = new Table(Wall(hand,south,33));
        declaration.Play(new("riichi",33));
        declaration.Play(new("ron",33));
        Verify(declaration.Deposits == 0 && declaration.Points(0) == 23400, "宣言牌の放銃");
        var dealer = new Table(Wall(hand,south,27));
        dealer.Play(new("tsumo",27));
        Verify(dealer.Score is { Fu:30, Han:1, ChildPays:500 } && dealer.Points(0) == 26500,"親ツモ精算");
        // 立直成立後に南家が東を切って放銃。親は自分の供託も回収する。
        var sticks = new Table(Wall(hand,[..south[..12],27],32));
        sticks.Play(new("riichi",32));
        while (sticks.From >= 0) sticks.Play(new("pass"));
        sticks.Play(new("discard",27));
        while (sticks.Seat != 0) sticks.Play(new("pass"));
        sticks.Play(new("ron",27));
        Verify(sticks.Deposits == 1000 && sticks.Pot == 0 && sticks.Points(0) == 25000 + sticks.Score!.Ron, "供託の回収");
        var ready = new Table(Wall(hand,south,32));
        ready.Play(new("riichi",32));
        Verify(ready.Ready(0) && ready.Points(0) == 24000 && ready.Pot == 1000, "riichi");
        var test = new Table(Wall(hand,south,32));
        var mine = test.Observe();
        mine.Hand[0] = 33;
        Verify(test.Observe().Hand[0] == 0,"private snapshot");
        try { test.Play(new("discard",31)); throw new Exception("illegal discard"); }
        catch (ArgumentException) { }
        Verify(test.History.Count == 0 && test.Remaining == 69,"rejection");
        var call = new Table(Wall(hand,south,2));
        call.Play(new("discard",2));
        Verify(call.Legal.Contains(new("chi",2)),"chi offered");
        call.Play(new("chi",2));
        while (call.From >= 0) call.Play(new("pass"));
        Verify(call.Open[1].Count == 1 && call.Rivers[0][0].Claimed && call.Seat == 1 && !call.Drew,"chi");
        Verify(!call.Legal.Any(m => m.Tile is 2 or 5 || m.Kind == "riichi"),"no swap or ready");
        var rng = new Random(21);
        int wins = 0, calls = 0, draws = 0;
        for (int n = 0; n < 120; n++)
        {
            var tiles = Enumerable.Range(0,136).Select(i => i/4).ToArray();
            rng.Shuffle(tiles);
            var table = new Table(tiles);
            while (table.Result == null)
            {
                var v = table.Observe();
                Verify(v.Hand.Length + 3*v.Open[v.Seat].Length == (v.From < 0 ? 14 : 13), "size");
                var used = Enumerable.Range(0,4).SelectMany(seat => table.HandOf(seat)
                    .Concat(table.Open[seat].SelectMany(g => g.Tiles))
                    .Concat(table.Rivers[seat].Where(d => !d.Claimed).Select(d => d.Tile)));
                var counts = Tile.Count(used);
                Verify(counts.Sum() + table.Remaining == 122 && counts.All(c => c <= 4),"conservation");
                Verify(table.History.Count < 400 && v.Legal.Length > 0, "progress");
                Move chosen = Strategy.Choose(v,rng,n%4 == 0);
                if (chosen.Kind is "pon" or "chi") calls++;
                table.Play(chosen);
                Verify(!table.Legal.Contains(chosen) || table.Result == null,"terminal");
            }
            Verify(Enumerable.Range(0,4).Sum(table.Points) + table.Pot == 100000, "点棒保存");
            Verify(table.Transfers.Sum() == 0, "精算収支");
            if (table.Winner >= 0)
            {
                Verify(table.Score != null && table.Transfers[table.Winner] == table.Score.Points, "和了点");
                wins++;
            }
            else { Verify(table.Remaining == 0, "draw"); draws++; }
        }
        Verify(wins > 0 && calls > 0 && draws > 0, "coverage");
        Console.WriteLine($"OK 120 games: {wins} wins, {draws} draws, {calls} calls requested");
    }
}
