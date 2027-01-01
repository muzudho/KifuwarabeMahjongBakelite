namespace Bakelite;

static partial class Checks
{
    static Table Dealt(int[][] deal, int[] draws, Round? round = null)
    {
        int[] tiles = Enumerable.Repeat(-1,136).ToArray();
        for (int i = 0; i < 13; i++)
            for (int s = 0; s < 4; s++) tiles[i*4+s] = deal[s][i];
        draws.CopyTo(tiles,52);
        var counts = Tile.Count(tiles.Where(t => t >= 0));
        Verify(counts.All(n => n <= 4),"追加ルールの固定山");
        var pool = new Queue<int>(Enumerable.Range(0,34).SelectMany(t => Enumerable.Repeat(t,4-counts[t])));
        for (int i = 0; i < tiles.Length; i++) if (tiles[i] < 0) tiles[i] = pool.Dequeue();
        return new Table(tiles,round);
    }

    static void PassReplies(Table game)
    {
        while (game.Result == null && game.From >= 0) game.Play(new("pass"));
    }

    static void CheckAdditionalRules()
    {
        int[] pinfu = [0,1,2,3,4,5,10,11,12,16,16,22,23,24];
        var twice = Hand.Evaluate(pinfu,[],1,true,false,false,doubleReady:true);
        Verify(twice is { Han:3 } && twice.Yaku.Contains("ダブルリーチ") &&
            twice.Awards.All(a => a.Name != "リーチ"),"ダブルリーチは２翻・重複なし");
        Verify(Hand.Evaluate(pinfu,[],1,false,false,false,doubleReady:true)?.Yaku == "平和","宣言なしにダブルリーチなし");
        int[] gates = [0,0,0,1,2,3,4,5,6,7,8,8,8,4];
        foreach (int suit in Enumerable.Range(0,3))
        {
            var score = Hand.Evaluate(gates.Select(t => t+suit*9).ToArray(),[],1,false,false,false);
            Verify(score is { Yakuman:1, Ron:32000, Yaku:"九蓮宝燈" },"三色の九蓮宝燈");
        }
        gates[^1] = 34;
        Verify(Hand.Evaluate(gates,[],1,false,true,false,firstTurn:true) is { Yakuman:2, Points:64000 },"赤入り九蓮と地和の複合");
        Verify(Hand.Evaluate([1,2,3,4,5,6,7,8,8,8,4],[new(0,true)],1,false,false,false)?.Yakuman == 0,"副露した九蓮形には九蓮なし");
        Verify(Hand.Evaluate([0,0,1,2,3,1,2,3,4,5,6,8,8,8],[],1,false,false,false)?.Yakuman == 0,"么九牌の足りない清一色には九蓮なし");
        Verify(Hand.Evaluate(pinfu,[],0,false,true,false,firstTurn:true)?.Yaku == "天和","天和");
        Verify(Hand.Evaluate(pinfu,[],1,false,true,false,firstTurn:true)?.Yaku == "地和","地和");
        Verify(!Hand.Evaluate(pinfu,[],1,false,false,false,firstTurn:true)!.Yaku.Contains("地和"),"地和はツモのみ");
        Verify(Hand.Evaluate([0,8,9,17,18,26,27,28,29,30,31,32,33,33],[],0,false,true,false,firstTurn:true)
            is { Yakuman:2, Points:96000 },"国士無双と天和の複合");

        int[] waiting = [0,1,2,3,4,5,10,11,12,22,23,24,27];
        var round = Round.First(MatchLength.East) with { Honba=2, Sticks=2000 };
        int[][] fourHands = Enumerable.Range(0,4).Select(_ => waiting.ToArray()).ToArray();
        var winds = Dealt(fourHands,[28,28,28,28],round);
        for (int s = 0; s < 4; s++) { winds.Play(new("discard",28)); PassReplies(winds); }
        Verify(winds is { Aborted:true, AbortReason:"四風連打", Remaining:66, Pot:2000 } &&
            winds.NextRound is { Number:0, Honba:3, Sticks:2000 } && winds.Transfers.All(n => n == 0),"四風連打・連荘・供託維持");
        var ready = Dealt(fourHands,[32,32,32,32],round);
        for (int s = 0; s < 4; s++) { ready.Play(new("riichi",32)); PassReplies(ready); }
        Verify(ready is { Aborted:true, AbortReason:"四人リーチ", Pot:6000 } &&
            ready.Transfers.All(n => n == 0) && Enumerable.Range(0,4).All(s => ready.Points(s) == 24000),"四人リーチ・４本の供託");
        fourHands[1][^1] = 31;
        var ron = Dealt(fourHands,[32,32,32,31]);
        for (int s = 0; s < 3; s++) { ron.Play(new("riichi",32)); PassReplies(ron); }
        ron.Play(new("riichi",31));
        while (ron.Seat != 1) ron.Play(new("pass"));
        ron.Play(new("ron",31));
        Verify(ron is { Winner:1, Aborted:false, Result:"ロン", Deposits:3000 },"四人目の宣言牌はロン優先・供託不成立");
        Verify(ron.Yaku!.Contains("ダブルリーチ"),"第一打の宣言を実際の採点へ引き継ぐ");
        var differentWind = Dealt(fourHands,[28,28,28,29]);
        foreach (int t in new[] {28,28,28,29}) { differentWind.Play(new("discard",t)); PassReplies(differentWind); }
        Verify(differentWind.Result == null,"第一打の風が異なると四風連打なし");

        int[] orphans = [0,8,9,17,18,26,27,28,29,30,31,32,33];
        var nine = new Table(Wall(orphans,waiting,6),round);
        Verify(nine.Legal.Contains(new("kyuushu")),"第一ツモで九種九牌を選べる");
        nine.Play(new("kyuushu"));
        Verify(nine is { Aborted:true, AbortReason:"九種九牌" } && nine.NextRound is { Honba:3, Sticks:2000 } &&
            nine.Transfers.All(n => n == 0),"九種九牌は罰符なしで連荘");
        int[] exactlyNine = [0,8,9,17,18,26,27,28,29,0,8,9,17];
        Verify(new Table(Wall(exactlyNine,waiting,6)).Legal.Contains(new("kyuushu")),"９種類ちょうどで宣言可");
        exactlyNine[8] = 0;
        Verify(!new Table(Wall(exactlyNine,waiting,6)).Legal.Contains(new("kyuushu")),"枚数が多くても８種類では宣言不可");
        var decline = new Table(Wall(orphans,waiting,6));
        decline.Play(new("discard",6)); PassReplies(decline);
        while (decline.Seat != 0 && decline.Result == null)
        {
            decline.Play(new("discard",decline.Observe().Hand[^1])); PassReplies(decline);
        }
        Verify(!decline.Legal.Contains(new("kyuushu")),"九種九牌を見送ったら次巡は宣言不可");

        // 鳴きなしで最初のツモを和了した子には地和、次のツモには付けない。
        // 次の山を聴牌の東に固定する。
        var earthWall = Wall(waiting,waiting,32);
        int eastIndex = Array.IndexOf(earthWall,27,54);
        (earthWall[53],earthWall[eastIndex]) = (earthWall[eastIndex],earthWall[53]);
        var earthly = new Table(earthWall);
        earthly.Play(new("discard",32)); PassReplies(earthly);
        Verify(earthly.Score?.Yaku == "地和","子の第一ツモの地和");

        // 第一巡の暗槓で、地和・ダブルリーチ・九種九牌の権利が消える。
        int[] kanHand = [31,31,31,0,1,2,9,10,11,21,22,23,28];
        var kanWall = Wall(kanHand,[..waiting[..12],28],31);
        int replacement = Array.IndexOf(kanWall,32,54);
        (kanWall[^1],kanWall[replacement]) = (kanWall[replacement],kanWall[^1]);
        int nextDraw = Array.IndexOf(kanWall,33,54);
        (kanWall[53],kanWall[nextDraw]) = (kanWall[nextDraw],kanWall[53]);
        var interrupted = new Table(kanWall);
        interrupted.Play(new("ankan",31)); PassReplies(interrupted);
        Verify(interrupted.Score?.Yaku.Contains("天和") != true,"暗槓後の嶺上ツモは天和なし");
        interrupted.Play(new("discard",32)); PassReplies(interrupted);
        interrupted.Play(new("riichi",33)); PassReplies(interrupted);
        while (interrupted.Seat != 0)
        {
            interrupted.Play(new("discard",interrupted.Observe().Hand[^1])); PassReplies(interrupted);
        }
        interrupted.Play(new("discard",28));
        Verify(interrupted.Seat == 1 && interrupted.Score?.Yaku.Contains("リーチ") == true &&
            !interrupted.Score.Yaku.Contains("ダブル"),"暗槓の後は第一打でも通常リーチ");

        var nineAfterKan = new Table(Wall(kanHand,[..orphans.Where(t => t != 31),6],31));
        nineAfterKan.Play(new("ankan",31)); PassReplies(nineAfterKan);
        nineAfterKan.Play(new("discard",nineAfterKan.Observe().Hand[^1])); PassReplies(nineAfterKan);
        Verify(nineAfterKan.Seat == 1 && !nineAfterKan.Legal.Contains(new("kyuushu")) &&
            nineAfterKan.Score?.Yaku.Contains("地和") != true,"暗槓後は地和・九種九牌なし");

        var middlePool = Enumerable.Range(0,9).SelectMany(t => Enumerable.Repeat(t,4)).ToArray();
        var fourKanHands = Enumerable.Range(0,4).Select(s =>
            Enumerable.Repeat(27+s,4).Concat(middlePool.Skip(s*9).Take(9)).ToArray()).ToArray();
        var fourKan = Dealt(fourKanHands,[31,31,31,31],round);
        for (int s = 0; s < 4; s++)
        {
            fourKan.Play(new("ankan",27+s)); PassReplies(fourKan);
            Verify(fourKan.Result == null,"四開槓でも嶺上和了と直後のロンの機会を残す");
            fourKan.Play(new("discard",fourKan.Observe().Hand[^1])); PassReplies(fourKan);
        }
        Verify(fourKan is { Aborted:true, AbortReason:"四開槓", KanCount:4 } &&
            fourKan.NextRound is { Number:0, Honba:3 },"複数人の四開槓・親続行");

        var second = new Table(earthWall);
        second.Play(new("discard",32)); PassReplies(second);
        second.Play(new("discard",second.Observe().Hand[^1])); PassReplies(second);
        while (second.Seat != 1)
        {
            second.Play(new("discard",second.Observe().Hand[^1])); PassReplies(second);
        }
        Verify(second.Score?.Yaku.Contains("地和") != true,"第二ツモは地和なし");

        CheckNagashi();
        Console.WriteLine("OK 追加役・途中流局・流し満貫の境界条件と精算");
    }

    static Table NagashiWall(int[] candidates, Round? round = null)
    {
        var pool = Enumerable.Range(0,34).SelectMany(t => Enumerable.Repeat(t,4)).ToList();
        var middle = pool.Where(t => !Tile.Outside(t)).Take(52).ToArray();
        int[][] deal = Enumerable.Range(0,4).Select(s => Enumerable.Range(0,13).Select(i => middle[i*4+s]).ToArray()).ToArray();
        foreach (int t in middle) pool.Remove(t);
        int[] draws = new int[70];
        for (int i = 0; i < draws.Length; i++)
        {
            int index = candidates.Contains(i%4) ? pool.FindIndex(Tile.Outside) : pool.FindIndex(t => !Tile.Outside(t));
            if (index < 0) index = 0;
            draws[i] = pool[index]; pool.RemoveAt(index);
        }
        return Dealt(deal,draws,round);
    }

    static void Exhaust(Table game)
    {
        while (game.Result == null)
        {
            if (game.From >= 0) game.Play(new("pass"));
            else game.Play(new("discard",game.Observe().Hand[^1]));
        }
    }

    static void CheckNagashi()
    {
        var round = Round.First(MatchLength.East) with { Honba=1, Sticks=2000 };
        var dealer = NagashiWall([0],round);
        Exhaust(dealer);
        Verify(dealer.NagashiWinners.SequenceEqual([0]) && dealer.Result == "流し満貫" &&
            dealer.Transfers.SequenceEqual([12300,-4100,-4100,-4100]) && dealer.Points(0) == 39300 &&
            dealer.Pot == 0 && dealer.NextRound is { Number:0, Honba:2 },"親の流し満貫・本場・供託・連荘");
        var child = NagashiWall([1],round);
        Exhaust(child);
        Verify(child.Transfers.SequenceEqual([-4100,8300,-2100,-2100]) && child.NextRound is { Number:1, Honba:0 },"子の流し満貫・親交代");
        var both = NagashiWall([0,1],round);
        Exhaust(both);
        Verify(both.NagashiWinners.SequenceEqual([0,1]) && both.Transfers.SequenceEqual([8200,4200,-6200,-6200]) &&
            Enumerable.Range(0,4).Sum(both.Points) + both.Pot == 102000,"複数の流し満貫・点棒保存");
        var claimed = NagashiWall([0]);
        claimed.Play(new("discard",claimed.Observe().Hand[^1])); PassReplies(claimed);
        // 河の鳴かれた印を用いる精算条件の境界テスト。
        claimed.Rivers[0][0] = claimed.Rivers[0][0] with { Claimed=true };
        Exhaust(claimed);
        Verify(claimed.NagashiWinners.Length == 0 && claimed.Result == "流局","捨て牌を鳴かれたら流し満貫なし");
    }
}
