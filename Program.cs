using GameOasis.Shared.LocalApplications;
using OasisMahjong;

internal static class Program
{
    private static string? testRecords;
    internal static string RecordRoot => testRecords ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OasisMahjong", "LocalMatch", "Records");
    internal static string LobbyRoot => Environment.GetEnvironmentVariable("GAMEOASIS_DATA_DIRECTORY") is { Length: > 0 } root
        ? Path.GetFullPath(root) : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KifuwarabeGo2026");

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args is [EngineProtocolServiceRequest.Command, var protocolRequest])
                return LocalApplicationEngineProtocolService.RunAsync(protocolRequest, EngineClient.Protocol, EngineClient.Check).GetAwaiter().GetResult();
            if (args is ["--register-package"])
            {
                Registration.RegisterPackage(CancellationToken.None).GetAwaiter().GetResult();
                ReportFolders();
                return 0;
            }
            if (args is ["--register-with-game-oasis"])
            {
                new LocalApplicationCatalog(Path.Combine(LobbyRoot, "local-applications.local.json")).Register(Path.Combine(AppContext.BaseDirectory, "local-app.json"));
                ReportFolders();
                return 0;
            }
            if (args is ["--report-record-folders"])
            {
                ReportFolders();
                return 0;
            }
            if (args is ["--test-ui", var folder])
            {
                ApplicationConfiguration.Initialize();
                testRecords = Path.Combine(Path.GetFullPath(folder), "ui-game");
                Directory.CreateDirectory(testRecords);
                return MatchForm.CheckUi(Path.GetFullPath(folder));
            }
            bool smoke = args is ["--test-launch", _];
            if (args is ["--review",var recordPath])
            {
                ApplicationConfiguration.Initialize();
                using var review=new ReplayForm(ReplayRecord.Load(Path.GetFullPath(recordPath)));
                Application.Run(review);
                return 0;
            }

            var humans = new List<string>();
            var players = new List<EngineSpec>();
            if (args is ["--game-oasis-launch" or "--test-launch", var request])
            {
                var launch = LocalApplicationRequest.Read(request);
                humans.AddRange(launch.HumanEntries.Select(h => h.Name));
                foreach (var entry in launch.Entries)
                {
                    var engine = launch.Engines.FirstOrDefault(x => x.Id == entry.EngineId && x.ConfirmedProtocols.Contains(EngineClient.Protocol));
                    if (engine != null)
                        players.Add(new(entry.Name, engine.Executable, engine.Arguments, engine.WorkingDirectory, entry.Options, entry.Id));
                }
            }
            else if (args is ["--engine", var path]) players.Add(new("Bakelite", Path.GetFullPath(path)));
            else if (args.Length != 0) throw new ArgumentException("未知の起動引数");
            if (players.Count == 0)
            {
                var bakelite = EngineSpec.Default();
                players.Add(bakelite with { Name = "ベークライト 入門", EntryId = "bakelite-random",
                    Options = new Dictionary<string, string> { ["RandomOnly"] = "true" } });
                players.Add(bakelite with { Name = "ベークライト 標準", EntryId = "bakelite-baseline" });
            }
            // The lobby report is optional for play. A missing reports folder must not prevent a game.
            bool reported = TryReportFolders();
            ApplicationConfiguration.Initialize();
            players.Sort((a, b) => IsBeginner(a).CompareTo(IsBeginner(b)));
            using var form = new MatchForm(players, humans, reported);
            if (smoke)
            {
                form.Opacity = 0;
                form.ShowInTaskbar = false;
                form.Shown += (_,_) => form.BeginInvoke(() => form.VerifyLaunch());
            }
            Application.Run(form);
            if (smoke && !form.LaunchChecked) return 1;
            return 0;
        }
        catch (Exception error)
        {
            if (args.Length == 0 || args[0] == "--game-oasis-launch") MessageBox.Show(error.Message, "麻雀");
            else Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    private static bool IsBeginner(EngineSpec spec) =>
        spec.Options?.TryGetValue("RandomOnly", out var value) == true && bool.TryParse(value, out bool random) && random;

    private static bool TryReportFolders()
    {
        try { ReportFolders(); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void ReportFolders()
    {
        var path = Path.Combine(LobbyRoot, "reports", "oasismahjong-local", "record-folders.json");
        var report = new { schemaVersion = 1, folders = new[] { new { id = "default", label = "ローカル対局", directory = RecordRoot } } };
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                LocalLeague.Write(path, report);
                return;
            }
            catch (DirectoryNotFoundException) when (attempt < 2)
            {
                Thread.Sleep(80);
            }
        }
    }
}
