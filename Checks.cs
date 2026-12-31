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
        return [..tiles,draw,..rest];
    }

    public static void Run()
    {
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
        var ready = new Table(Wall(hand,south,32));
        ready.Play(new("riichi",32));
        Verify(ready.Ready(0), "riichi");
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
            if (table.Winner >= 0) wins++;
            else { Verify(table.Remaining == 0, "draw"); draws++; }
        }
        Verify(wins > 0 && calls > 0 && draws > 0, "coverage");
        Console.WriteLine($"OK 120 games: {wins} wins, {draws} draws, {calls} calls requested");
    }
}
