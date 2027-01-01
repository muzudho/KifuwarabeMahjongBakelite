namespace Bakelite;

public sealed partial class Table
{
    readonly bool[] doubleReady = new bool[4];
    bool firstTurnInterrupted;
    public string? AbortReason { get; private set; }
    public int[] NagashiWinners { get; private set; } = [];

    bool FirstTurn(int seat) => !firstTurnInterrupted && Rivers[seat].Count == 0;

    string? PendingAbort => Enumerable.Range(0,4).All(Ready) ? "四人リーチ" :
        !firstTurnInterrupted && Rivers.All(r => r.Count == 1) &&
        Rivers[0][0].Tile is >= 27 and <= 30 && Rivers.All(r => r[0].Tile == Rivers[0][0].Tile)
            ? "四風連打" : null;

    void Abort(string reason)
    {
        abort = true;
        AbortReason = reason;
        Tenpai = new bool[4];
        Score = null;
        Finish(reason);
    }

    bool SettleNagashi()
    {
        NagashiWinners = Enumerable.Range(0,4).Where(s => Open[s].Count == 0 && Rivers[s].Count > 0 &&
            Rivers[s].All(d => !d.Claimed && Tile.Outside(Tile.Base(d.Tile)))).ToArray();
        // 同時成立もそれぞれ満貫ツモ払い。本場を加算し、ノーテン罰符は課さない。
        foreach (int winner in NagashiWinners)
        {
            var score = Score.Calculate([new("流し満貫",5)],30,winner == 0,true,Round.Honba);
            for (int s = 0; s < 4; s++)
            {
                if (s == winner) continue;
                int payment = s == 0 ? score.DealerPays : score.ChildPays;
                Transfers[s] -= payment;
                Transfers[winner] += payment;
            }
        }
        return NagashiWinners.Length > 0;
    }
}
