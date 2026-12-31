namespace Bakelite;

public enum MatchLength { Single, East, Half }

// 並びは常にその局の東南西北順。親が流れると人と点棒を一緒に回す。
public sealed record Round(MatchLength Length, int Number, int Honba, int Sticks, int[] Initial)
{
    public static Round First(MatchLength length) => new(length,0,0,0,Enumerable.Repeat(Table.StartingPoints,4).ToArray());
    public int Prevailing => Number / 4;
    public int Dealer => Number % 4;
    public string Title => $"{Table.Winds[Prevailing]}{Number%4+1}局　{Honba}本場";
    public int Player(int seat) => (Dealer + seat) % 4;
    public int[] Ranking(int[] scores) => Enumerable.Range(0,4)
        .OrderByDescending(i => scores[i]).ThenBy(Player).ToArray();

    public Round? Advance(int winner, bool dealerTenpai, bool aborted, int pot, int[] scores)
    {
        if (Length == MatchLength.Single || scores.Any(n => n < 0)) return null;
        bool repeat = aborted || winner == 0 || (winner < 0 && dealerTenpai);
        int number = Number + (repeat ? 0 : 1);
        if (number >= (Length == MatchLength.East ? 4 : 8)) return null;
        int honba = winner < 0 || repeat ? Honba + 1 : 0;
        return new(Length,number,honba,pot,repeat ? [..scores] : [scores[1],scores[2],scores[3],scores[0]]);
    }
}
