namespace Bakelite;

static partial class Checks
{
    static void CheckEndings()
    {
        var rules=new MatchRules(true,true,30000,10,20);
        var last=Round.First(MatchLength.East,rules) with { Number=3 };
        int[] below=[29000,26000,24000,21000], top=[35000,25000,22000,18000];
        Verify(last.Advance(1,false,false,0,below) is { Number:4, Prevailing:1 } next && next.Rules == rules,"東風戦は南入・設定継承");
        Verify((last with { Length=MatchLength.Half,Number=7 }).Advance(1,false,false,0,below)
            is { Number:8, Prevailing:2 },"半荘は西入");
        Verify(last.Advance(1,false,false,0,[30000,25000,24000,21000]) == null,"30000点ちょうどなら延長なし");
        var extension=last with { Number=4 };
        Verify(extension.EndReason(0,false,false,top) == MatchEndReason.ExtensionTarget &&
            extension.Advance(0,false,false,0,top) == null,"延長では親の和了でも30000点で終了");
        Verify(extension.Advance(-1,true,false,1000,top) == null,"延長は流局精算後の到達でも終了");
        Verify(extension.Advance(-1,false,true,1000,below) is { Number:4,Honba:1 },"延長中の途中流局は続行");
        Verify((last with { Number=7 }).EndReason(1,false,false,below) == MatchEndReason.ExtensionLimit,"南４局で延長の親が流れたら終了");
        Verify((last with { Length=MatchLength.Half,Number=11 }).Advance(1,false,false,0,below) == null,"西４局で延長終了");
        Verify((last with { Number=7 }).Advance(0,false,false,0,below) is { Number:7 },"延長の最終親も条件未達なら連荘");
        Verify(last.EndReason(0,false,false,top) == MatchEndReason.AgariYame,"トップ親のアガリやめ");
        Verify(last.Advance(0,false,false,0,below) is { Number:3 },"30000点未満の親はアガリやめなし");
        Verify(last.Advance(0,false,false,0,[31000,35000,18000,16000]) is { Number:3 },"２位の親はアガリやめなし");
        Verify(last.Advance(-1,true,false,0,top) is { Number:3 },"テンパイやめはしない");
        Verify((last with { Rules=rules with { AgariYame=false } }).Advance(0,false,false,0,top) is { Number:3 },"アガリやめ設定オフ");
        Verify((last with { Rules=rules with { Extend=false } }).Advance(1,false,false,0,below) == null,"延長設定オフ");
        Verify(last.EndReason(1,false,false,[-100,40000,30000,30100]) == MatchEndReason.Bankruptcy,"負の点数でトビ終了");
        Verify((last with { Number=0 }).Advance(1,false,false,0,[0,40000,30000,30000]) != null,"０点ではトビなし");
        Verify(last.Advance(0,false,false,0,[30000,30000,20000,20000]) is { Number:3 },"同点は起家優先・同点２位親は続行");
        var settled=Round.First(MatchLength.Half,rules).Settle([40600,29000,24400,6000]);
        Verify(settled.Select(s => s.Total).SequenceEqual([50.6m,9m,-15.6m,-44m]) && settled.Sum(s => s.Total) == 0,"ウマ10-20・オカ20・0.1点単位の精算");
        var plain=Round.First(MatchLength.East).Settle([40600,29000,24400,6000]);
        Verify(plain.Select(s => s.Total).SequenceEqual([15.6m,4m,-0.6m,-19m]),"ウマ・オカなしの精算");
        Verify(last.Settle([25000,25000,25000,25000]).Select(s => s.PlayerIndex).SequenceEqual([0,1,2,3]),"最終成績は起家の席番号で保存");
        int[] hand=[0,1,2,3,4,5,10,11,12,22,23,24,27];
        var table=new Table(Wall(hand,hand,27),last with { Initial=[24000,25000,25000,25000],Sticks=1000 });
        table.Play(new("tsumo",27));
        Verify(table.EndReason == MatchEndReason.AgariYame && table.Pot == 0 && table.FinalStandings is { Length:4 } final &&
            final.Sum(s => s.Points) == 100000 && final.Sum(s => s.Total) == 0 && final[0].PlayerIndex == 3,"最終局の供託回収・人物対応・精算保存用データ");
        Console.WriteLine("OK 延長・アガリやめ・トビ・ウマ／オカ・最終成績");
    }
}
