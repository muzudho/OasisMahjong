using Bakelite;

namespace OasisMahjong;

internal sealed partial class MatchForm
{
    public bool LaunchChecked { get; private set; }

    public void VerifyLaunch()
    {
        // Exercise an actual message loop, the lobby player projection and the handoff cover.
        if (choices.Length >= 4 && choices[1].Name == "A" && choices[2].Name == "B")
        {
            selected[0] = 1;
            selected[1] = 2;
            StartGame();
            LaunchChecked = session is { Covered:true, Visible:null } && targets.Count == 2;
        }
        Close();
    }

    internal static int CheckUi(string folder)
    {
        void Require(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException(step);
        }
        using var room = new MatchForm([EngineSpec.Default()],[]);
        void Render(string name)
        {
            using var image = new Bitmap(room.ClientSize.Width,room.ClientSize.Height);
            using var graphics = Graphics.FromImage(image);
            room.OnPaint(new PaintEventArgs(graphics, room.ClientRectangle));
            image.Save(Path.Combine(folder,name + ".png"));
        }
        Require(room.Text.Contains("v0.3.1"),"caption version");
        Render("setup");
        room.targets[2].Click();
        Render("half");
        Require(room.length == MatchLength.Half,"half");
        room.targets[1].Click();
        Render("east");
        Require(room.length == MatchLength.East,"east");
        Require(room.targets.Count >= 9,"setup controls");
        foreach (int count in new[] {1,2,3,4})
        {
            var sample = new Session(Enumerable.Range(0,4).Select(i => new Player($"P{i}", i < count ? null : EngineSpec.Default())).ToArray());
            Require(sample.Covered == (count > 1) && (sample.Visible == null) == (count > 1),"seat count");
        }
        // Set all four seats to human.
        Array.Fill(room.selected,0);
        room.StartGame();
        var s = room.session!;
        Render("mask");
        Require(s.Covered && s.Visible == null && room.targets.Count == 2, "initial mask");
        try { s.Play(s.Game.Legal[0]); throw new Exception("cover bypass"); }
        catch (InvalidOperationException) { }
        room.targets[0].Click();
        Render("hand");
        Require(s.Visible?.Hand.Length == 14 && s.Visible.Seat == 0, "own hand");
        room.OnDeactivate(EventArgs.Empty);
        Render("closed");
        Require(s.Covered && s.Visible == null && room.targets.Count == 2, "focus cover");
        int switches = 1;
        var rng = new Random(45);
        // Test the same mouse targets used by the player: reveal, select a tile, confirm.
        room.targets[0].Click();
        Render("open");
        room.targets.First(t => t.Area.Top == 515).Click();
        Render("selected");
        room.targets.Single(t => t.Area.Left == 901).Click();
        Render("handoff");
        Require(s.Covered && s.Visible == null && room.targets.Count == 2,"discard click");
        while (s.Game.Result == null)
        {
            if (s.Covered) s.Reveal();
            int old = s.Game.Seat;
            var view = s.Visible!;
            s.Play(view.Legal[rng.Next(view.Legal.Length)]);
            if (s.Game.Result == null && old != s.Game.Seat)
            {
                Require(s.Covered && s.Visible == null,"handoff");
                switches++;
            }
        }
        Require(switches > 0 && s.Visible == null,"end");
        Render("result");
        if (s.Game.NextRound is { } following)
        {
            room.targets.Single(t => t.Area.Left == 865).Click();
            Require(s.Game.Round == following && s.Covered && s.Visible == null,"next hand cover");
            Render("next");
        }
        room.session = new Session(Enumerable.Range(0,4)
            .Select(i => new Player($"CPU {i+1}",EngineSpec.Default() with
            {
                Options = new Dictionary<string,string> { ["RandomOnly"] = (i == 3).ToString(), ["Seed"] = "101" }
            })).ToArray());
        var cpu = room.session;
        Task.Run(async () =>
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            while (cpu.Game.Result == null) await cpu.Think(limit.Token);
            using var record = System.Text.Json.JsonDocument.Parse(File.ReadAllText(cpu.Save()));
            var result = record.RootElement;
            var points = result.GetProperty("points").EnumerateArray().Select(v => v.GetInt32());
            Require(points.SequenceEqual(Enumerable.Range(0,4).Select(cpu.Game.Points)), "record points");
            if (cpu.Game.Score is { } score)
                Require(result.GetProperty("score").GetProperty("points").GetInt32() == score.Points, "record score");
            else Require(result.GetProperty("tenpai").GetArrayLength() == 4, "record draw");
        }).GetAwaiter().GetResult();
        Render("computer");
        room.OnFormClosing(new FormClosingEventArgs(CloseReason.UserClosing,false));
        return 0;
    }
}
