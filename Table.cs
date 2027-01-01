using System.Security.Cryptography;

namespace Bakelite;

// 0～33 は通常牌、34～36 は各色の赤五。
public record Move(string Kind, int Tile = -1);
public record Discard(int Tile, bool Ready, bool Claimed = false);
public record View(int Seat, int[] Hand, Group[][] Open, Discard[][] Rivers, int Remaining,
    int From, int Offered, bool Drew, Move[] Legal, int DoraIndicator = -1, int[]? Indicators = null, int RoundWind = 0,
    int Honba = 0, int[]? Points = null, int Sticks = 0, string? PendingKan = null);

public sealed partial class Table
{
    public static readonly string[] Winds = ["東", "南", "西", "北"];
    readonly int[] wall;
    int cursor, end = 122;
    public Round Round { get; }
    public Round? NextRound { get; private set; }
    public MatchEndReason? EndReason { get; private set; }
    public Standing[]? FinalStandings => Result != null && NextRound == null && Round.Length != MatchLength.Single
        ? Round.Settle(Enumerable.Range(0,4).Select(Points).ToArray()) : null;
    public int[] Ranking => Round.Ranking(Enumerable.Range(0,4).Select(Points).ToArray());
    public int FinalSticksSeat { get; private set; } = -1;
    readonly List<int>[] hands = [[], [], [], []];
    readonly List<Move>[] replies = [[], [], [], []];
    readonly bool[] passed = new bool[4];
    readonly Move?[] claims = new Move?[4];
    public List<Group>[] Open { get; } = [[], [], [], []];
    public List<Discard>[] Rivers { get; } = [[], [], [], []];
    public bool Ready(int seat) => Rivers[seat].Any(d => d.Ready);
    public int Remaining => end - cursor;
    public int Seat { get; private set; }
    public int From { get; private set; } = -1;
    public int Offered => From < 0 ? -1 : pendingKan?.Tile ?? Rivers[From][^1].Tile;
    public bool Drew { get; private set; }
    public string? Result { get; private set; }
    public const int StartingPoints = 25000;
    public int DoraIndicator => wall[^6];
    public int[] Indicators => Markers(0);
    public int[] UraIndicators => Winner >= 0 && Ready(Winner) ? Markers(1) : [];
    public int? UraIndicator => UraIndicators.Length > 0 ? UraIndicators[0] : null;
    int[] Markers(int offset) => Enumerable.Range(0,KanCount+1).Select(i => wall[wall.Length-6-i*2+offset]).ToArray();
    public Score? Score { get; private set; }
    public string? Yaku => Score?.Yaku;
    public int[] Transfers { get; } = new int[4];
    public bool[]? Tenpai { get; private set; }

    // 宣言牌で放銃した場合はリーチ不成立。流局の供託は卓上に残す。
    bool Deposited(int s) => Ready(s) && !(Winner >= 0 && pendingKan == null && From == s && Rivers[s][^1].Ready);
    int DepositWinner => Winner >= 0 ? Winner : NagashiWinners.FirstOrDefault(-1);
    public int Pot => DepositWinner >= 0 || FinalSticksSeat >= 0 ? 0 : Deposits;
    public int Deposits => Round.Sticks + Enumerable.Range(0,4).Count(Deposited) * 1000;
    public int Points(int s) => Round.Initial[s] + Transfers[s] - (Deposited(s) ? 1000 : 0)
        + (s == DepositWinner || s == FinalSticksSeat ? Deposits : 0);

    void Finish(string result)
    {
        Result = result;
        Legal = [];
        int[] points = Enumerable.Range(0,4).Select(Points).ToArray();
        int advanceWinner = NagashiWinners.Contains(0) ? 0 : DepositWinner;
        EndReason = Round.EndReason(advanceWinner, Tenpai?[0] == true, abort, points);
        NextRound = Round.Advance(advanceWinner, Tenpai?[0] == true, abort, Pot, points);
        if (NextRound == null && Round.Length != MatchLength.Single && Pot > 0)
            FinalSticksSeat = Round.Ranking(points)[0];
    }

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
        Tenpai = Enumerable.Range(0,4).Select(s => Waits(s,hands[s]).Length > 0).ToArray();
        if (SettleNagashi()) return;
        int count = Tenpai.Count(t => t);
        if (count is 0 or 4) return;
        for (int s = 0; s < 4; s++)
            Transfers[s] = Tenpai[s] ? 3000 / count : -3000 / (4 - count);
    }
    public int LastDiscarder { get; private set; } = -1;
    public int[] HandOf(int seat) => hands[seat].OrderBy(Tile.SortKey).ToArray();
    public int Winner { get; private set; } = -1;
    public string Event { get; private set; } = "東家から開始";
    public List<(int Seat, Move Action)> History { get; } = [];
    public Move[] Legal { get; private set; } = [];
    public int[] WinningHand => Winner < 0 ? [] : hands[Winner].OrderBy(Tile.SortKey).ToArray();

    public Table() : this(Round.First(MatchLength.Single)) { }
    public Table(Round round) : this(Shuffle(),round) { }

    static int[] Shuffle()
    {
        int[] tiles = Enumerable.Range(0,136).Select(i => i/4).ToArray();
        for (int suit = 0; suit < 3; suit++) tiles[(4+9*suit)*4] = 34+suit;
        RandomNumberGenerator.Shuffle(tiles.AsSpan());
        return tiles;
    }

    // Explicit wall for reproducible tests. The last 14 tiles remain in the dead wall.
    public Table(int[] tiles, Round? round = null)
    {
        Round = round ?? Round.First(MatchLength.Single);
        if (tiles.Length != 136 || tiles.Any(i => i is < 0 or >= 37) || tiles.Where(t => t >= 34).Distinct().Count() != tiles.Count(t => t >= 34) || Tile.Count(tiles).Any(n => n != 4))
            throw new ArgumentException("Invalid wall");
        // 王牌の末尾４枚を嶺上牌用に空け、３段目の表裏を使う。
        wall = tiles.ToArray();
        for (int i = 0; i < 52; i++) hands[i%4].Add(wall[cursor++]);
        Draw(0);
    }

    public View Observe() => new(Seat, hands[Seat].ToArray(), Open.Select(o => o.ToArray()).ToArray(),
        Rivers.Select(r => r.ToArray()).ToArray(), Remaining, From, Offered, Drew, Legal.ToArray(), DoraIndicator,
        Indicators, Round.Prevailing, Round.Honba, Enumerable.Range(0,4).Select(Points).ToArray(), Pot, pendingKan?.Kind);

    void Draw(int seat)
    {
        From = -1;
        rinshan = false;
        if (Remaining == 0)
        {
            Score = null;
            SettleDraw();
            Finish(NagashiWinners.Length > 0 ? "流し満貫" : "流局");
            return;
        }
        passed[seat] = false;
        hands[seat].Sort((a, b) => Tile.SortKey(a).CompareTo(Tile.SortKey(b)));
        hands[seat].Add(wall[cursor++]);
        BeginDiscard(seat, true);
    }

    void BeginDiscard(int seat, bool drew, int forbidden = -1, int swap = -1)
    {
        Seat = seat;
        Drew = drew;
        var hand = hands[seat];
        var moves = new List<Move>();
        Score = drew ? Evaluate(seat,true) : null;
        if (Yaku != null) moves.Add(new("tsumo", hand[^1]));
        if (drew && FirstTurn(seat) && hand.Select(Tile.Base).Where(Tile.Outside).Distinct().Count() >= 9)
            moves.Add(new("kyuushu"));
        if (drew && CanKan) OfferKans(seat,moves);
        if (Ready(seat))
        {
            moves.Add(new("discard", hand[^1]));
        }
        else
        {
            foreach (int t in hand.Distinct())
            {
                if (Tile.Base(t) == forbidden || Tile.Base(t) == swap) continue;
                moves.Add(new("discard", t));
                if (Open[seat].Any(g => !g.Concealed) || Remaining < 4 || Points(seat) < 1000) continue;
                var rest = new List<int>(hand);
                rest.Remove(t);
                if (Waits(seat, rest).Length > 0) moves.Add(new("riichi", t));
            }
        }
        Legal = moves.ToArray();
    }

    public void Play(Move move)
    {
        if (!Legal.Contains(move)) throw new ArgumentException("Illegal move");
        History.Add((Seat, move));
        if (move.Kind == "kyuushu")
        {
            Abort("九種九牌");
            return;
        }
        if (move.Kind is "ron" or "tsumo")
        {
            Winner = Seat;
            SettleWin();
            if (From >= 0)
            {
                if (pendingKan != null) hands[From].Remove(Offered);
                hands[Seat].Add(Offered);
            }
            Finish(From < 0 ? "ツモ" : "ロン");
            return;
        }
        if (From < 0)
        {
            if (move.Kind is "ankan" or "kakan")
            {
                pendingKan = move;
                Event = $"{Winds[Seat]}家　{(move.Kind == "ankan" ? "暗槓" : "加槓")}　{Tile.Name(move.Tile)}";
                From = Seat;
                Drew = false;
                Array.Clear(claims);
                for (int d = 1; d <= 3; d++) Prepare((From+d)%4);
                Resolve();
                return;
            }
            ippatsu[Seat] = move.Kind == "riichi";
            if (move.Kind == "riichi") doubleReady[Seat] = FirstTurn(Seat);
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
            int[] waits = Waits(s,hand);
            if (waits.Contains(Tile.Base(Offered)) && !Rivers[s].Any(d => waits.Contains(Tile.Base(d.Tile))))
            {
                var score = Evaluate(s,false);
                if (score != null && (pendingKan?.Kind != "ankan" || score.Yaku.Contains("国士無双")))
                    list.Add(new("ron",Offered));
            }
        }
        if (pendingKan != null || abort || PendingAbort != null) return;
        if (Remaining == 0 || Ready(s)) return;
        int kind = Tile.Base(Offered);
        var matching = hand.Where(t => Tile.Base(t) == kind).ToArray();
        if (matching.Length == 3 && CanKan) list.Add(new("daiminkan",Offered));
        if (matching.Length >= 2) list.Add(new("pon",Offered));
        if (s != (From+1)%4 || kind >= 27) return;
        for (int start = kind-2; start <= kind; start++)
        {
            if (start < 0 || start / 9 != kind / 9 || start % 9 > 6) continue;
            var needed = new Group(start,false).Tiles.Where(t => t != kind).ToArray();
            if (needed.All(n => hand.Any(t => Tile.Base(t) == n)) &&
                hand.Select(Tile.Base).Except(needed).Any(t => t != kind && t != Swap(start)))
                list.Add(new("chi",start));
        }
    }

    int Swap(int start)
    {
        int kind = Tile.Base(Offered);
        if (kind == start && start % 9 < 6) return start+3;
        if (kind == start+2 && start % 9 > 0) return start-1;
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
                Score = Legal.Any(m => m.Kind == "ron") ? Evaluate(s,false) : null;
                return;
            }
            if (claims[s] is { } request && (caller < 0 || request.Kind is "pon" or "daiminkan")) caller = s;
        }
        if (pendingKan != null)
        {
            CompleteKan();
            return;
        }
        if (abort)
        {
            Abort("四開槓");
            return;
        }
        if (PendingAbort is { } reason) { Abort(reason); return; }
        if (caller < 0) { Draw((From+1)%4); return; }
        var move = claims[caller]!;
        bool chi = move.Kind == "chi", kan = move.Kind == "daiminkan";
        int kind = Tile.Base(Offered), swap = chi ? Swap(move.Tile) : -1;
        var group = new Group(Tile.Base(move.Tile), !chi, kan);
        var needed = group.Tiles.ToList();
        needed.Remove(kind);
        bool red = Offered >= 34;
        foreach (int tile in needed)
        {
            int copy = hands[caller].Last(t => Tile.Base(t) == tile);
            red |= copy >= 34;
            hands[caller].Remove(copy);
        }
        hands[caller].Sort((a, b) => Tile.SortKey(a).CompareTo(Tile.SortKey(b)));
        Open[caller].Add(group with { Red = red });
        Rivers[From][^1] = Rivers[From][^1] with { Claimed = true };
        Event = $"{Winds[caller]}家　{(chi ? "チー" : kan ? "大明槓" : "ポン")}　{Tile.Name(Offered)}";
        Array.Clear(ippatsu);
        firstTurnInterrupted = true;
        From = -1;
        if (kan) DrawReplacement(caller);
        else BeginDiscard(caller,false,kind,swap);
    }
}
