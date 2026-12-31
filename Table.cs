using System.Security.Cryptography;

namespace Bakelite;

// A tile is a kind (0..33), not a physical copy. The last element on a draw is the drawn tile.
public record Move(string Kind, int Tile = -1);
public record Discard(int Tile, bool Ready, bool Claimed = false);
public record View(int Seat, int[] Hand, Group[][] Open, Discard[][] Rivers, int Remaining,
    int From, int Offered, bool Drew, Move[] Legal, int DoraIndicator = -1);

public sealed class Table
{
    public static readonly string[] Winds = ["東", "南", "西", "北"];
    readonly Queue<int> wall;
    readonly List<int>[] hands = [[], [], [], []];
    readonly List<Move>[] replies = [[], [], [], []];
    readonly bool[] passed = new bool[4];
    readonly Move?[] claims = new Move?[4];
    public List<Group>[] Open { get; } = [[], [], [], []];
    public List<Discard>[] Rivers { get; } = [[], [], [], []];
    public bool Ready(int seat) => Rivers[seat].Any(d => d.Ready);
    public int Remaining => wall.Count;
    public int Seat { get; private set; }
    public int From { get; private set; } = -1;
    public int Offered => From < 0 ? -1 : Rivers[From][^1].Tile;
    public bool Drew { get; private set; }
    public string? Result { get; private set; }
    public const int StartingPoints = 25000;
    public int DoraIndicator { get; }
    readonly int hiddenIndicator;
    public int? UraIndicator => Winner >= 0 && Ready(Winner) ? hiddenIndicator : null;
    public Score? Score { get; private set; }
    public string? Yaku => Score?.Yaku;
    public int[] Transfers { get; } = new int[4];
    public bool[]? Tenpai { get; private set; }

    // 宣言牌で放銃した場合はリーチ不成立。流局の供託は卓上に残す。
    bool Deposited(int s) => Ready(s) && !(Winner >= 0 && From == s && Rivers[s][^1].Ready);
    public int Pot => Winner >= 0 ? 0 : Deposits;
    public int Deposits => Enumerable.Range(0,4).Count(Deposited) * 1000;
    public int Points(int s) => StartingPoints + Transfers[s] - (Deposited(s) ? 1000 : 0)
        + (s == Winner ? Deposits : 0);

    void SettleWin()
    {
        var score = Score ?? throw new InvalidOperationException("和了点がありません");
        for (int s = 0; s < 4; s++)
        {
            if (s == Winner) continue;
            int payment = From < 0 ? (s == 0 ? score.DealerPays : score.ChildPays)
                : s == From ? score.Ron : 0;
            Transfers[s] -= payment;
            Transfers[Winner] += payment;
        }
    }

    void SettleDraw()
    {
        Tenpai = Enumerable.Range(0,4).Select(s =>
        {
            int[] counts = Tile.Count(hands[s].Concat(Open[s].SelectMany(g => g.Tiles)));
            return Hand.Waits(hands[s].ToArray(), Open[s].Count).Any(t => counts[t] < 4);
        }).ToArray();
        int count = Tenpai.Count(t => t);
        if (count is 0 or 4) return;
        for (int s = 0; s < 4; s++)
            Transfers[s] = Tenpai[s] ? 3000 / count : -3000 / (4 - count);
    }
    public int LastDiscarder { get; private set; } = -1;
    public int[] HandOf(int seat) => hands[seat].Order().ToArray();
    public int Winner { get; private set; } = -1;
    public string Event { get; private set; } = "東家から開始";
    public List<(int Seat, Move Action)> History { get; } = [];
    public Move[] Legal { get; private set; } = [];
    public int[] WinningHand => Winner < 0 ? [] : hands[Winner].Order().ToArray();

    public Table() : this(Shuffle()) { }

    static int[] Shuffle()
    {
        int[] tiles = Enumerable.Range(0,136).Select(i => i/4).ToArray();
        RandomNumberGenerator.Shuffle(tiles.AsSpan());
        return tiles;
    }

    // Explicit wall for reproducible tests. The last 14 tiles remain in the dead wall.
    public Table(int[] tiles)
    {
        if (tiles.Length != 136 || tiles.Any(i => i is < 0 or >= 34) || Tile.Count(tiles).Any(n => n != 4))
            throw new ArgumentException("Invalid wall");
        // 王牌の末尾４枚を嶺上牌用に空け、３段目の表裏を使う。
        DoraIndicator = tiles[^6];
        hiddenIndicator = tiles[^5];
        wall = new Queue<int>(tiles.Take(122));
        for (int i = 0; i < 52; i++) hands[i%4].Add(wall.Dequeue());
        Draw(0);
    }

    public View Observe() => new(Seat, hands[Seat].ToArray(), Open.Select(o => o.ToArray()).ToArray(),
        Rivers.Select(r => r.ToArray()).ToArray(), Remaining, From, Offered, Drew, Legal.ToArray(), DoraIndicator);

    void Draw(int seat)
    {
        From = -1;
        if (wall.Count == 0)
        {
            Score = null;
            SettleDraw();
            Result = "流局";
            Legal = [];
            return;
        }
        passed[seat] = false;
        hands[seat].Sort();
        hands[seat].Add(wall.Dequeue());
        BeginDiscard(seat, true);
    }

    void BeginDiscard(int seat, bool drew, int forbidden = -1, int swap = -1)
    {
        Seat = seat;
        Drew = drew;
        var hand = hands[seat];
        var moves = new List<Move>();
        Score = drew ? Hand.Evaluate(hand.ToArray(), Open[seat].ToArray(), seat, Ready(seat), true, Remaining == 0, DoraIndicator, hiddenIndicator) : null;
        if (Yaku != null) moves.Add(new("tsumo", hand[^1]));
        if (Ready(seat))
        {
            moves.Add(new("discard", hand[^1]));
        }
        else
        {
            foreach (int t in hand.Distinct())
            {
                if (t == forbidden || t == swap) continue;
                moves.Add(new("discard", t));
                if (Open[seat].Count != 0 || Remaining < 4) continue;
                var rest = new List<int>(hand);
                rest.Remove(t);
                if (Hand.Waits(rest.ToArray(), 0).Length > 0) moves.Add(new("riichi", t));
            }
        }
        Legal = moves.ToArray();
    }

    public void Play(Move move)
    {
        if (!Legal.Contains(move)) throw new ArgumentException("Illegal move");
        History.Add((Seat, move));
        if (move.Kind is "ron" or "tsumo")
        {
            Winner = Seat;
            SettleWin();
            if (From >= 0) hands[Seat].Add(Offered);
            Result = From < 0 ? "ツモ" : "ロン";
            Legal = [];
            return;
        }
        if (From < 0)
        {
            hands[Seat].Remove(move.Tile);
            Rivers[Seat].Add(new(move.Tile, move.Kind == "riichi"));
            Event = $"{Winds[Seat]}家　{(move.Kind == "riichi" ? "リーチ　" : "")}{Tile.Name(move.Tile)} 切り";
            LastDiscarder = Seat;
            From = Seat;
            Drew = false;
            Array.Clear(claims);
            for (int d = 1; d <= 3; d++) Prepare((From + d) % 4);
        }
        else
        {
            if (Legal.Any(m => m.Kind == "ron")) passed[Seat] = true;
            if (move.Kind != "pass") claims[Seat] = move;
            replies[Seat].Clear();
        }
        Resolve();
    }

    void Prepare(int s)
    {
        var hand = hands[s];
        var list = replies[s];
        list.Clear();
        if (!passed[s])
        {
            int[] waits = Hand.Waits(hand.ToArray(), Open[s].Count);
            if (waits.Contains(Offered) && !Rivers[s].Any(d => waits.Contains(d.Tile)))
            {
                var yaku = Hand.Win([..hand, Offered], Open[s].ToArray(), s, Ready(s), false, Remaining == 0);
                if (yaku != null) list.Add(new("ron", Offered));
            }
        }
        if (Remaining == 0 || Ready(s)) return;
        if (hand.Count(t => t == Offered) >= 2) list.Add(new("pon", Offered));
        if (s != (From+1)%4 || Offered >= 27) return;
        for (int start = Offered-2; start <= Offered; start++)
        {
            if (start < 0 || start / 9 != Offered / 9 || start % 9 > 6) continue;
            var needed = new Group(start, false).Tiles.Where(t => t != Offered).ToArray();
            if (needed.All(hand.Contains) && hand.Except(needed).Any(t => t != Offered && t != Swap(start)))
                list.Add(new("chi", start));
        }
    }

    // 現物と筋の食い替えを禁止。
    int Swap(int start)
    {
        if (Offered == start && start % 9 < 6) return start+3;
        if (Offered == start+2 && start % 9 > 0) return start-1;
        return -1;
    }

    void Resolve()
    {
        // 頭ハネ。ポンの優先権がある人の返事を待ってからチーを確定。
        int caller = -1;
        for (int d = 1; d <= 3; d++)
        {
            int s = (From+d)%4;
            if (replies[s].Count != 0)
            {
                Seat = s;
                Legal = [..replies[s], new("pass")];
                Score = Legal.Any(m => m.Kind == "ron")
                    ? Hand.Evaluate([..hands[s], Offered], Open[s].ToArray(), s, Ready(s), false, Remaining == 0, DoraIndicator, hiddenIndicator) : null;
                return;
            }
            if (claims[s] is { } request && (caller < 0 || request.Kind == "pon")) caller = s;
        }
        if (caller < 0) { Draw((From+1)%4); return; }
        var move = claims[caller]!;
        bool pon = move.Kind == "pon";
        var group = new Group(move.Tile, pon);
        int forbidden = Offered, swap = pon ? -1 : Swap(move.Tile);
        var needed = group.Tiles.ToList();
        needed.Remove(Offered);
        foreach (int tile in needed) hands[caller].Remove(tile);
        hands[caller].Sort();
        Open[caller].Add(group);
        Rivers[From][^1] = Rivers[From][^1] with { Claimed = true };
        Event = $"{Winds[caller]}家　{(pon ? "ポン" : "チー")}　{Tile.Name(Offered)}";
        From = -1;
        // 見逃し後の同巡内フリテンは自摸で解除する。
        BeginDiscard(caller, false, forbidden, swap);
    }
}
