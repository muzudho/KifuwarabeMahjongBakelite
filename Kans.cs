namespace Bakelite;

public sealed partial class Table
{
    readonly bool[] ippatsu = new bool[4];
    Move? pendingKan;
    bool rinshan, abort;

    public int KanCount => 122 - end;
    public bool Aborted => abort && Result != null;
    bool CanKan => Remaining > 0 && KanCount < 4;

    int[] Waits(int seat, IEnumerable<int> hand)
    {
        var counts = Tile.Count(hand.Concat(Open[seat].SelectMany(g => g.Tiles)));
        return Hand.Waits(hand.ToArray(), Open[seat].Count).Where(t => counts[t] < 4).ToArray();
    }

    Score? Evaluate(int seat, bool draw)
    {
        int[] tiles = draw ? [..hands[seat]] : [..hands[seat],Offered];
        return Hand.Evaluate(tiles,Open[seat].ToArray(),seat,Ready(seat),draw,Remaining == 0,
            round:Round.Prevailing,honba:Round.Honba,ippatsu:ippatsu[seat],
            rinshan:draw && rinshan,chankan:pendingKan?.Kind == "kakan",
            indicators:Indicators,ura:Ready(seat) ? Markers(1) : [],
            doubleReady:doubleReady[seat],firstTurn:draw && FirstTurn(seat));
    }

    void OfferKans(int seat, List<Move> moves)
    {
        var hand = hands[seat];
        if (Ready(seat))
        {
            if (Hand.CanQuad(hand.ToArray(),Open[seat].Count)) moves.Add(new("ankan",hand[^1]));
            return;
        }
        int[] counts = Tile.Count(hand);
        for (int t = 0; t < counts.Length; t++)
            if (counts[t] == 4) moves.Add(new("ankan",t));
        foreach (var set in Open[seat].Where(g => g.Triplet && !g.Kan))
            if (counts[set.Start] == 1) moves.Add(new("kakan",hand.Single(t => Tile.Base(t) == set.Start)));
    }

    // 槍槓の返答を待つ間は元のポン・手牌・王牌を変更しない。
    void CompleteKan()
    {
        var move = pendingKan!;
        int seat = From, kind = Tile.Base(move.Tile);
        if (move.Kind == "ankan")
        {
            bool red = hands[seat].Any(t => t >= 34 && Tile.Base(t) == kind);
            hands[seat].RemoveAll(t => Tile.Base(t) == kind);
            Open[seat].Add(new(kind,true,true,true,red));
        }
        else
        {
            int index = Open[seat].FindIndex(g => g.Triplet && g.Start == kind);
            var pon = Open[seat][index];
            hands[seat].Remove(move.Tile);
            Open[seat][index] = pon with { Kan = true, Red = pon.Red || move.Tile >= 34 };
        }
        pendingKan = null;
        DrawReplacement(seat);
    }

    // 嶺上牌を１枚使い、生牌の末尾１枚を王牌に回す。４枚目の嶺上牌も表示牌と重ならない。
    void DrawReplacement(int seat)
    {
        firstTurnInterrupted = true;
        int tile = wall[wall.Length-1-KanCount];
        end--;
        From = -1;
        Array.Clear(ippatsu);
        passed[seat] = false;
        rinshan = true;
        abort = KanCount == 4 && Open[seat].Count(g => g.Kan) < 4;
        hands[seat].Sort((a, b) => Tile.SortKey(a).CompareTo(Tile.SortKey(b)));
        hands[seat].Add(tile);
        BeginDiscard(seat,true);
    }
}
