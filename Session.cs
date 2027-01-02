using System.Text.Json;
using Bakelite;

namespace OasisMahjong;

internal sealed record Player(string Name, EngineSpec? Engine = null)
{
    public override string ToString() => Name;
}

// Only the current human can obtain a private view. A closed cover has no tile controls or cached hand.
internal sealed class Session(Player[] players, MatchLength length = MatchLength.Single, Table? initialGame = null,
    MatchRules? rules = null) : IAsyncDisposable
{
    readonly EngineClient?[] clients = new EngineClient?[4];
    readonly Guid matchId = Guid.NewGuid();
    int handNumber = 1;
    DateTimeOffset started = DateTimeOffset.UtcNow;
    int viewer = -1;
    readonly List<ReplayFrame> replay = [];
    public string? LastRecord { get; private set; }
    public Table Game { get; private set; } = initialGame ?? new(Round.First(length,rules));
    public string PlayerName(int index) => players[index].Name;
    public Player[] Seats => Enumerable.Range(0,4).Select(i => players[Game.Round.Player(i)]).ToArray();

    public void NextHand()
    {
        var next = Game.NextRound ?? throw new InvalidOperationException("次局がありません。");
        Hide();
        Game = new Table(next);
        replay.Clear();
        LastRecord=null;
        started = DateTimeOffset.UtcNow;
        handNumber++;
    }
    public bool Human => players[Game.Round.Player(Game.Seat)].Engine == null;
    public bool Shared => players.Count(p => p.Engine == null) >= 2;
    public bool Covered => Game.Result == null && Human && Shared && viewer != Game.Seat;
    public string Label(int seat) => Table.Winds[seat] + "家　" + players[Game.Round.Player(seat)].Name;
    public Bakelite.View? Visible => Human && Game.Result == null && !Covered ? Game.Observe() : null;
    public void Hide() => viewer = -1;
    public void Reveal()
    {
        if (!Covered) throw new InvalidOperationException("交代待ちではありません。");
        viewer = Game.Seat;
    }

    public void Play(Move move)
    {
        if (Visible == null) throw new InvalidOperationException("手牌を開いてください。");
        int previous = Game.Seat;
        BeforeMove();
        Game.Play(move);
        replay.Add(ReplayFrame.Capture(Game,ReplayRecord.ActionName(previous,move)));
        if (previous != Game.Seat || Game.From >= 0 || Game.Result != null) Hide();
    }

    public async Task Think(CancellationToken token)
    {
        int seat = Game.Round.Player(Game.Seat);
        if (Human || Game.Result != null) throw new InvalidOperationException();
        Hide();
        var client = clients[seat] ??= await EngineClient.Start(players[seat].Engine!,token);
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        string command = "genmove " + JsonSerializer.Serialize(Game.Observe(), json);
        var move = JsonSerializer.Deserialize<Move>(await client.Command(command,token),json);
        token.ThrowIfCancellationRequested();
        if (move == null || !Game.Legal.Contains(move)) throw new InvalidDataException("エンジンの応答が合法手にありません。");
        BeforeMove();
        int previous=Game.Seat;
        Game.Play(move);
        replay.Add(ReplayFrame.Capture(Game,ReplayRecord.ActionName(previous,move)));
    }

    void BeforeMove()
    {
        if (replay.Count == 0) replay.Add(ReplayFrame.Capture(Game,"配牌・親の第一ツモ"));
    }

    public string Save()
    {
        if (Game.Result == null) throw new InvalidOperationException();
        string directory = Path.Combine(Program.RecordRoot, $"{started.ToLocalTime():yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var record = new
        {
            schemaVersion = 6, game = "Mahjong", rules = "four-seat-v5", matchId, handNumber,
            replay = new { schemaVersion=1, frames=replay.Count > 0 ? replay.ToArray() : [ReplayFrame.Capture(Game,"終局のみ")] },
            length = Game.Round.Length.ToString(), round = Game.Round, finished = Game.NextRound == null,
            matchRules = Game.Round.Rules, endReason = Game.EndReason?.ToString(), finalStandings = Game.FinalStandings,
            nextRound = Game.NextRound, ranking = Game.NextRound == null ? Game.Ranking : null,
            finalSticksSeat = Game.FinalSticksSeat, startedAt = started,
            finishedAt = DateTimeOffset.UtcNow, seats = Seats.Select((p,i) => new
            {
                seat = Table.Winds[i], name = p.Name, computer = p.Engine != null, playerIndex = Game.Round.Player(i),
                engine = clients[Game.Round.Player(i)]?.Participant
            }),
            discards = Game.Rivers, melds = Game.Open,
            result = Game.Result, winner = Game.Winner, yaku = Game.Yaku, winningHand = Game.WinningHand,
            abortReason = Game.AbortReason, nagashiWinners = Game.NagashiWinners,
            winningTile = Game.Winner < 0 ? (int?)null : Game.History[^1].Action.Tile,
            discarder = Game.Winner >= 0 ? Game.From : -1,
            doraIndicator = Game.DoraIndicator, uraIndicator = Game.UraIndicator, score = Game.Score,
            indicators = Game.Indicators, uraIndicators = Game.UraIndicators,
            startingPoints = Game.Round.Initial, points = Enumerable.Range(0,4).Select(Game.Points).ToArray(),
            transfers = Game.Transfers, deposits = Game.Deposits, pot = Game.Pot, tenpai = Game.Tenpai,
            actions = Game.History.Where(a => a.Action.Kind != "pass").Select(a => new {seat = a.Seat, move = a.Action})
        };
        string path = Path.Combine(directory, "record.json");
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        JsonSerializer.Serialize(file, record, GameOasis.Shared.LocalApplications.LocalApplicationRequest.Json);
        LastRecord=path;
        return path;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in clients)
            if (client != null) await client.DisposeAsync();
    }
}
