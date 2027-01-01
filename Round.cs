namespace Bakelite;

public enum MatchLength { Single, East, Half }
public enum MatchEndReason { SingleHand, Bankruptcy, ScheduledEnd, AgariYame, ExtensionTarget, ExtensionLimit }

public sealed record MatchRules(bool Extend = false, bool AgariYame = false, int ReturnPoints = 25000,
    int UmaSecond = 0, int UmaFirst = 0)
{
    public void Validate()
    {
        if (ReturnPoints is not (25000 or 30000) || UmaSecond < 0 || UmaFirst < UmaSecond || UmaFirst > 100)
            throw new ArgumentException("Invalid match rules");
    }
}

public sealed record Standing(int PlayerIndex, int Rank, int Points, decimal Base, decimal Uma, decimal Oka)
{
    public decimal Total => Base + Uma + Oka;
}

// 並びは常にその局の東南西北順。親が流れると人と点棒を一緒に回す。
public sealed record Round(MatchLength Length, int Number, int Honba, int Sticks, int[] Initial)
{
    public MatchRules Rules { get; init; } = new();
    public static Round First(MatchLength length, MatchRules? rules = null)
    {
        rules ??= new();
        rules.Validate();
        return new(length,0,0,0,Enumerable.Repeat(Table.StartingPoints,4).ToArray()) { Rules=rules };
    }
    public int Prevailing => Number / 4;
    public int Dealer => Number % 4;
    public string Title => $"{Table.Winds[Prevailing]}{Number%4+1}局　{Honba}本場";
    public int Player(int seat) => (Dealer + seat) % 4;
    public int[] Ranking(int[] scores) => Enumerable.Range(0,4)
        .OrderByDescending(i => scores[i]).ThenBy(Player).ToArray();

    public Standing[] Settle(int[] scores)
    {
        Rules.Validate();
        if (scores.Length != 4 || scores.Sum() != 4*Table.StartingPoints)
            throw new ArgumentException("Final points must include all deposits");
        int[] uma = [Rules.UmaFirst,Rules.UmaSecond,-Rules.UmaSecond,-Rules.UmaFirst];
        return Ranking(scores).Select((seat,rank) => new Standing(Player(seat),rank+1,scores[seat],
            (scores[seat]-Rules.ReturnPoints)/1000m,uma[rank],
            rank == 0 ? (Rules.ReturnPoints-Table.StartingPoints)*4/1000m : 0)).ToArray();
    }

    public MatchEndReason? EndReason(int winner, bool dealerTenpai, bool aborted, int[] scores)
    {
        if (Length == MatchLength.Single) return MatchEndReason.SingleHand;
        if (scores.Any(n => n < 0)) return MatchEndReason.Bankruptcy;
        int scheduled = Length == MatchLength.East ? 4 : 8;
        bool repeat = aborted || winner == 0 || (winner < 0 && dealerTenpai);
        if (Number >= scheduled && !aborted && scores.Max() >= 30000) return MatchEndReason.ExtensionTarget;
        if (Number >= scheduled-1 && Rules.AgariYame && winner == 0 && !aborted &&
            scores[0] >= 30000 && Ranking(scores)[0] == 0) return MatchEndReason.AgariYame;
        if (!repeat && Number+1 >= scheduled)
        {
            if (!Rules.Extend || scores.Max() >= 30000) return MatchEndReason.ScheduledEnd;
            if (Number+1 >= scheduled+4) return MatchEndReason.ExtensionLimit;
        }
        return null;
    }

    public Round? Advance(int winner, bool dealerTenpai, bool aborted, int pot, int[] scores)
    {
        if (EndReason(winner,dealerTenpai,aborted,scores) != null) return null;
        bool repeat = aborted || winner == 0 || (winner < 0 && dealerTenpai);
        int number = Number + (repeat ? 0 : 1);
        int honba = winner < 0 || repeat ? Honba + 1 : 0;
        return new(Length,number,honba,pot,repeat ? [..scores] : [scores[1],scores[2],scores[3],scores[0]]) { Rules=Rules };
    }
}
