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
        Require(room.Text.Contains("v0.5.0"),"caption version");
        Render("setup");
        using (var settingsTimer = new System.Windows.Forms.Timer { Interval=100 })
        {
            settingsTimer.Tick += (_,_) =>
            {
                var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.Text == "終局・成績の設定");
                if (dialog == null) return;
                settingsTimer.Stop();
                using var picture=new Bitmap(dialog.Width,dialog.Height);
                dialog.DrawToBitmap(picture,new(0,0,picture.Width,picture.Height));
                picture.Save(Path.Combine(folder,"match-settings.png"));
                ((CheckBox)dialog.Controls["extend"]!).Checked=false;
                ((CheckBox)dialog.Controls["agari"]!).Checked=false;
                ((ComboBox)dialog.Controls["returns"]!).SelectedIndex=0;
                ((ComboBox)dialog.Controls["uma"]!).SelectedIndex=0;
                dialog.DialogResult=DialogResult.OK;
            };
            settingsTimer.Start();
            room.ConfigureMatch();
            Require(room.matchRules == new MatchRules(),"match settings dialog applies choices");
            room.matchRules=new(true,true,30000,10,20);
        }
        // 固定山で、追加の流局操作・結果表示・保存形式も実画面と同じ経路で確認する。
        var people = Enumerable.Range(0,4).Select(i => new Player($"P{i}")).ToArray();
        int[] nineWall = Enumerable.Repeat(-1,136).ToArray();
        int[] orphans = [0,8,9,17,18,26,27,28,29,30,31,32,33];
        for (int i = 0; i < 13; i++) nineWall[i*4] = orphans[i];
        nineWall[52] = 6;
        int[] counts = Tile.Count(nineWall.Where(t => t >= 0));
        var pool = new Queue<int>(Enumerable.Range(0,34).SelectMany(t => Enumerable.Repeat(t,4-counts[t])));
        for (int i = 0; i < nineWall.Length; i++) if (nineWall[i] < 0) nineWall[i] = pool.Dequeue();
        room.session = new Session(people, initialGame:new Table(nineWall));
        room.session.Reveal();
        Render("nine-terminals-choice");
        room.targets.Single(t => t.Area.Left == 24 && t.Area.Top == 640).Click();
        Require(room.session.Game.AbortReason == "九種九牌", "nine terminals button");
        Render("nine-terminals-result");
        using (var record = System.Text.Json.JsonDocument.Parse(File.ReadAllText(room.session.Save())))
        {
            Require(record.RootElement.GetProperty("abortReason").GetString() == "九種九牌" &&
                record.RootElement.GetProperty("rules").GetString() == "four-seat-v5", "abort record");
        }
        var nagashiPool = Enumerable.Range(0,34).SelectMany(t => Enumerable.Repeat(t,4)).ToList();
        var nagashiWall = nagashiPool.Where(t => !Tile.Outside(t)).Take(52).ToList();
        foreach (int t in nagashiWall) nagashiPool.Remove(t);
        for (int i = 0; i < 70; i++)
        {
            int index = i%4 == 0 ? nagashiPool.FindIndex(Tile.Outside) : nagashiPool.FindIndex(t => !Tile.Outside(t));
            if (index < 0) index = 0;
            nagashiWall.Add(nagashiPool[index]); nagashiPool.RemoveAt(index);
        }
        nagashiWall.AddRange(nagashiPool);
        var nagashi = new Table(nagashiWall.ToArray());
        while (nagashi.Result == null)
            nagashi.Play(nagashi.From >= 0 ? new("pass") : new("discard",nagashi.Observe().Hand[^1]));
        room.session = new Session(people, initialGame:nagashi);
        Render("nagashi-result");
        using (var record = System.Text.Json.JsonDocument.Parse(File.ReadAllText(room.session.Save())))
        {
            Require(record.RootElement.GetProperty("nagashiWinners").EnumerateArray().Select(v => v.GetInt32()).SequenceEqual([0]) &&
                record.RootElement.GetProperty("winningTile").ValueKind == System.Text.Json.JsonValueKind.Null, "nagashi record");
        }
        var finalGame = new Table(nagashiWall.ToArray(),Round.First(MatchLength.East,room.matchRules) with { Number=3 });
        while (finalGame.Result == null)
            finalGame.Play(finalGame.From >= 0 ? new("pass") : new("discard",finalGame.Observe().Hand[^1]));
        room.session = new Session(people,initialGame:finalGame);
        Render("final-standings");
        Require(finalGame.FinalStandings is { Length:4 } standings && standings.Sum(r => r.Total) == 0 &&
            finalGame.EndReason == MatchEndReason.AgariYame && standings[0].PlayerIndex == 3,"final standings after dealer rotation");
        using (var record = System.Text.Json.JsonDocument.Parse(File.ReadAllText(room.session.Save())))
        {
            var root=record.RootElement;
            Require(root.GetProperty("schemaVersion").GetInt32() == 6 && root.GetProperty("finalStandings").GetArrayLength() == 4 &&
                root.GetProperty("finalStandings").EnumerateArray().Sum(row => row.GetProperty("total").GetDecimal()) == 0 &&
                root.GetProperty("matchRules").GetProperty("returnPoints").GetInt32() == 30000,"final settlement record");
        }
        room.session = null;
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
        Require(s.Game.Round.Rules == room.matchRules,"match rules reach the table");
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
        CheckReviewAndOptions(folder,cpu);
        Render("computer");
        room.OnFormClosing(new FormClosingEventArgs(CloseReason.UserClosing,false));
        return 0;
    }
}
