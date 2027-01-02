using System.Text.Json;
using Bakelite;

namespace OasisMahjong;

internal sealed record ReplayFrame(string Label, int Seat, bool Drew, int? Remaining, int[][]? Hands,
    Group[][] Melds, Discard[][] Rivers, int[]? Points, int? Pot, int[] Indicators,
    string? Result = null, int Winner = -1, Score? Score = null, int[]? WinningHand = null)
{
    public static ReplayFrame Capture(Table game, string label)
    {
        var hands=Enumerable.Range(0,4).Select(game.HandOf).ToArray();
        if (game.Result == null && game.From < 0) hands[game.Seat]=game.Observe().Hand;
        return new(label,game.Seat,game.Drew && game.From < 0,game.Remaining,hands,
            game.Open.Select(m => m.ToArray()).ToArray(),game.Rivers.Select(r => r.ToArray()).ToArray(),
            Enumerable.Range(0,4).Select(game.Points).ToArray(),game.Pot,game.Indicators,game.Result,game.Winner,game.Score);
    }
}

internal sealed record ReplayRecord(string Title, string[] Names, ReplayFrame[] Frames, bool FullHands, string Details="")
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static ReplayRecord Load(string path)
    {
        if (new FileInfo(path).Length > 20*1024*1024) throw new InvalidDataException("牌譜が大きすぎます。");
        try
        {
            using var doc=JsonDocument.Parse(File.ReadAllText(path));
            return Read(doc.RootElement);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException)
        { throw new InvalidDataException("牌譜の形式が不正です。",ex); }
    }

    internal static ReplayRecord Read(JsonElement root)
    {
        if (!root.TryGetProperty("game",out var game) || game.GetString() != "Mahjong")
            throw new InvalidDataException("麻雀の牌譜を選んでください。");
        string[] names=Enumerable.Range(0,4).Select(i => Table.Winds[i]+"家").ToArray();
        if (root.TryGetProperty("seats",out var seats) && seats.GetArrayLength() == 4)
            names=seats.EnumerateArray().Select((s,i) => Table.Winds[i]+"家　"+s.GetProperty("name").GetString()).ToArray();
        string title=root.TryGetProperty("round",out var round) && round.TryGetProperty("title",out var t)
            ? t.GetString() ?? "牌譜" : "牌譜";
        if (root.TryGetProperty("replay",out var replay))
        {
            if (replay.GetProperty("schemaVersion").GetInt32() != 1) throw new InvalidDataException("未対応の再生形式です。");
            var frames=replay.GetProperty("frames").Deserialize<ReplayFrame[]>(Json) ?? [];
            if (frames.Length is < 1 or > 1000) throw new InvalidDataException("再生手順の件数が不正です。");
            foreach (var frame in frames) Validate(frame);
            return new(title,names,frames,frames.All(f => f.Hands != null),Metadata(root));
        }
        return Legacy(root,title,names);
    }

    static void Validate(ReplayFrame frame)
    {
        if (frame == null) throw new InvalidDataException("再生手順が空です。");
        static bool TileOk(int t) => t is >= 0 and < 37;
        if (frame.Label == null || frame.Seat is < 0 or > 3 || frame.Winner is < -1 or > 3 || frame.Remaining is < 0 or > 70 ||
            (frame.Score != null && (frame.Score.Awards == null || frame.Score.Awards.Length > 64 || frame.Score.Awards.Any(a => a == null || a.Name == null))) ||
            frame.Melds == null || frame.Rivers == null || frame.Melds.Length != 4 || frame.Rivers.Length != 4 ||
            frame.Melds.Any(m => m == null || m.Length > 4 || m.Any(g => g == null || g.Start is < 0 or > 33 ||
                (!g.Triplet && (g.Start >= 27 || g.Start%9 > 6)))) ||
            frame.Rivers.Any(r => r == null || r.Length > 136 || r.Any(d => d == null || !TileOk(d.Tile))) ||
            frame.Points is { Length: not 4 } || frame.Indicators == null || frame.Indicators.Length > 5 || frame.Indicators.Any(t => !TileOk(t)) ||
            (frame.WinningHand != null && (frame.WinningHand.Length > 14 || frame.WinningHand.Any(t => !TileOk(t)))) ||
            (frame.Hands != null && (frame.Hands.Length != 4 || frame.Hands.Any(h => h == null || h.Length > 14 || h.Any(t => !TileOk(t))))))
            throw new InvalidDataException("牌譜に不正な牌・席・表示データがあります。");
    }

    static ReplayRecord Legacy(JsonElement root,string title,string[] names)
    {
        var rivers=Enumerable.Range(0,4).Select(_ => new List<Discard>()).ToArray();
        var melds=Enumerable.Range(0,4).Select(_ => new List<Group>()).ToArray();
        var frames=new List<ReplayFrame>();
        int last=-1;
        (int Seat,Move Move,int From,int RiverIndex)? pending=null;
        void ApplyCall((int Seat,Move Move,int From,int RiverIndex) call)
        {
            int seat=call.Seat,kind=Tile.Base(call.Move.Tile); string action=call.Move.Kind;
            if (action == "kakan")
            {
                int index=melds[seat].FindIndex(m => m.Start == kind && m.Triplet && !m.Kan);
                if (index >= 0) melds[seat][index]=melds[seat][index] with { Kan=true,Red=melds[seat][index].Red || call.Move.Tile >= 34 };
                return;
            }
            bool red=call.Move.Tile >= 34;
            if (action != "ankan" && call.From >= 0 && call.RiverIndex >= 0)
            {
                var discard=rivers[call.From][call.RiverIndex]; red|=discard.Tile >= 34;
                rivers[call.From][call.RiverIndex]=discard with { Claimed=true };
            }
            melds[seat].Add(new(kind,action != "chi",action is "ankan" or "daiminkan",action == "ankan",red));
        }
        void Add(string label,int seat=0) => frames.Add(new(label,seat,false,null,null,
            melds.Select(m => m.ToArray()).ToArray(),rivers.Select(r => r.ToArray()).ToArray(),null,null,[]));
        Add("開始（旧牌譜・公開情報のみ）");
        if (root.TryGetProperty("actions",out var actions))
        {
            if (actions.GetArrayLength() > 1000) throw new InvalidDataException("手順が多すぎます。");
            foreach (var item in actions.EnumerateArray())
            {
                int seat=item.GetProperty("seat").GetInt32();
                if (seat is < 0 or > 3) throw new InvalidDataException("席番号が不正です。");
                var move=item.GetProperty("move").Deserialize<Move>(Json) ?? throw new InvalidDataException("手順が不正です。");
                if (pending is { } call)
                {
                    if (seat == call.Seat && move.Kind is "discard" or "riichi" or "tsumo" or "ankan" or "kakan") ApplyCall(call);
                    pending=null;
                }
                if (move.Kind is "discard" or "riichi")
                {
                    rivers[seat].Add(new(move.Tile,move.Kind == "riichi")); last=seat;
                }
                else if (move.Kind is "pon" or "chi" or "daiminkan" or "ankan" or "kakan")
                    pending=(seat,move,last,last >= 0 ? rivers[last].Count-1 : -1);
                Add(ActionName(seat,move)+(pending != null ? "（成立未確定）" : ""),seat);
            }
        }
        var final=new ReplayFrame("終局（旧牌譜）",0,false,null,null,
            root.TryGetProperty("melds",out var m) ? m.Deserialize<Group[][]>(Json) ?? [[],[],[],[]] : melds.Select(x => x.ToArray()).ToArray(),
            root.TryGetProperty("discards",out var d) ? d.Deserialize<Discard[][]>(Json) ?? [[],[],[],[]] : rivers.Select(x => x.ToArray()).ToArray(),
            root.TryGetProperty("points",out var p) ? p.Deserialize<int[]>(Json) : null,
            root.TryGetProperty("pot",out var pot) ? pot.GetInt32() : null,
            root.TryGetProperty("indicators",out var indicators) ? indicators.Deserialize<int[]>(Json) ?? [] :
                root.TryGetProperty("doraIndicator",out var marker) && marker.GetInt32() >= 0 ? [marker.GetInt32()] : [],
            root.TryGetProperty("result",out var result) ? result.GetString() : null,
            root.TryGetProperty("winner",out var winner) ? winner.GetInt32() : -1,
            root.TryGetProperty("score",out var score) ? score.Deserialize<Score>(Json) : null,
            root.TryGetProperty("winningHand",out var hand) ? hand.Deserialize<int[]>(Json) : null);
        frames.Add(final);
        foreach (var frame in frames) Validate(frame);
        return new(title,names,frames.ToArray(),false,Metadata(root));
    }

    static string Metadata(JsonElement root)
    {
        var text=new System.Text.StringBuilder();
        foreach (string key in new[] { "rules","length","matchId","handNumber","matchRules" })
            if (root.TryGetProperty(key,out var value)) text.AppendLine(key+": "+value);
        if (root.TryGetProperty("seats",out var seats))
            foreach (var seat in seats.EnumerateArray())
            {
                text.AppendLine().AppendLine(seat.GetProperty("name").GetString());
                if (!seat.TryGetProperty("engine",out var engine) || engine.ValueKind == JsonValueKind.Null)
                {
                    text.AppendLine("エンジン情報なし（人間、未起動、または未記録）");
                    continue;
                }
                foreach (string key in new[] { "name","entryId","version","binarySha256" })
                    if (engine.TryGetProperty(key,out var value)) text.AppendLine(key+": "+value);
                if (engine.TryGetProperty("options",out var options))
                    foreach (var option in options.EnumerateObject().OrderBy(p => p.Name)) text.AppendLine("  "+option.Name+" = "+option.Value);
            }
        return text.ToString();
    }

    public static string ActionName(int seat,Move move)
    {
        string verb=move.Kind switch { "discard"=>"打牌", "riichi"=>"リーチ", "chi"=>"チー", "pon"=>"ポン",
            "ankan"=>"暗槓", "kakan"=>"加槓", "daiminkan"=>"大明槓", "ron"=>"ロン", "tsumo"=>"ツモ",
            "pass"=>"見送り", "kyuushu"=>"九種九牌", _=>move.Kind };
        return Table.Winds[seat]+"家　"+verb+(move.Tile is >= 0 and < 37 ? "　"+Tile.Name(move.Tile) : "");
    }
}
