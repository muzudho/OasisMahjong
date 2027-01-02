using System.Text.Json;
using System.Text.Json.Nodes;
using Bakelite;
using GameOasis.Shared.UniversalForms;
using GameOasis.Shared.EngineSelector;

namespace OasisMahjong;

internal sealed partial class MatchForm
{
    static void CheckReviewAndOptions(string folder,Session completed)
    {
        void Require(bool ok,string description) { if (!ok) throw new InvalidOperationException(description); }
        string path=completed.Save();
        var replay=ReplayRecord.Load(path);
        Require(replay.FullHands && replay.Frames.Length == completed.Game.History.Count+1,"all replay steps saved");
        Require(replay.Details.Contains("UseHandShape = true") && replay.Details.Contains("Seed = 101"),"effective feature settings and seed visible in review");
        Require(replay.Frames[0].Rivers.All(r => r.Length == 0) && replay.Frames[0].Hands![0].Length == 14 &&
            replay.Frames[0].Hands!.Skip(1).All(h => h.Length == 13),"initial hands and immutable snapshots");
        var last=replay.Frames[^1];
        Require(last.Points!.SequenceEqual(Enumerable.Range(0,4).Select(completed.Game.Points)) && last.Result == completed.Game.Result &&
            JsonSerializer.Serialize(last.Rivers) == JsonSerializer.Serialize(completed.Game.Rivers.Select(r => r.ToArray()).ToArray()),"final replay equals played game");
        using (var review=new ReplayForm(replay))
        {
            review.Seek(int.MaxValue); Require(review.Position == replay.Frames.Length-1,"seek end");
            review.Seek(1); review.Seek(0); Require(review.Position == 0 && review.Canvas.Index == 0,"seek forward and backward");
            review.Seek(replay.Frames.Length/2);
            review.Opacity=0; review.ShowInTaskbar=false; review.Show(); Application.DoEvents(); review.PerformLayout();
            Require(review.Canvas.Visible && review.Canvas.Width > 0,"review canvas visible after layout");
            using var image=new Bitmap(review.Width,review.Height);
            review.DrawToBitmap(image,new(0,0,image.Width,image.Height)); image.Save(Path.Combine(folder,"review.png"));
            review.Seek(int.MinValue); Require(review.Position == 0,"seek clamps boundaries");
        }
        int[] hand=[0,1,2,3,4,5,10,11,12,22,23,24,27,33];
        var sample=new ReplayFrame("検討",0,true,69,[hand,[],[],[]],[[],[],[],[]],[[],[],[],[]],[25000,25000,25000,25000],0,[]);
        Require(ReplayCanvas.AnalysisText(sample,0,13).Contains("東"),"discard analysis finds the recorded hand's wait");
        var legacy=JsonNode.Parse(File.ReadAllText(path))!.AsObject(); legacy.Remove("replay"); legacy["schemaVersion"]=5;
        string legacyPath=Path.Combine(folder,"legacy-record.json"); File.WriteAllText(legacyPath,legacy.ToJsonString());
        var old=ReplayRecord.Load(legacyPath);
        Require(!old.FullHands && old.Frames.All(f => f.Hands == null) && old.Frames[^1].Points!.SequenceEqual(last.Points),"old public-only records never invent hands");
        using (var review=new ReplayForm(old))
        {
            review.Seek(old.Frames.Length-1); review.Opacity=0; review.ShowInTaskbar=false; review.Show(); Application.DoEvents(); review.PerformLayout();
            using var image=new Bitmap(review.Width,review.Height);
            review.DrawToBitmap(image,new(0,0,image.Width,image.Height)); image.Save(Path.Combine(folder,"review-legacy.png"));
        }
        string broken=Path.Combine(folder,"invalid-record.json");
        File.WriteAllText(broken,"{\"game\":\"Mahjong\",\"replay\":{\"schemaVersion\":1,\"frames\":[]}}");
        try { ReplayRecord.Load(broken); throw new Exception("invalid replay accepted"); } catch (InvalidDataException) { }
        File.WriteAllText(broken,"{\"game\":\"Mahjong\",\"replay\":{\"schemaVersion\":1,\"frames\":[null]}}");
        try { ReplayRecord.Load(broken); throw new Exception("null replay step accepted"); } catch (InvalidDataException) { }
        using (var robbed=JsonDocument.Parse("""
            {"game":"Mahjong","actions":[
            {"seat":0,"move":{"kind":"discard","tile":34}},
            {"seat":1,"move":{"kind":"pon","tile":34}},
            {"seat":2,"move":{"kind":"ron","tile":34}}],"result":"ロン","winner":2}
            """))
        {
            var declared=ReplayRecord.Read(robbed.RootElement);
            Require(declared.Frames[2].Melds[1].Length == 0 && !declared.Frames[2].Rivers[0][0].Claimed &&
                declared.Frames[3].Melds[1].Length == 0,"legacy ron overrides a pending call");
        }
        using (var confirmed=JsonDocument.Parse("""
            {"game":"Mahjong","actions":[
            {"seat":0,"move":{"kind":"discard","tile":34}},
            {"seat":1,"move":{"kind":"pon","tile":34}},
            {"seat":1,"move":{"kind":"discard","tile":0}}]}
            """))
        {
            var declared=ReplayRecord.Read(confirmed.RootElement);
            Require(declared.Frames[3].Melds[1].Single().Red && declared.Frames[3].Rivers[0][0].Claimed,"legacy confirmed red call");
        }
        Task.Run(async () =>
        {
            using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(30));
            string[] flags=["UseHandShape","UseRiichi","UseUkeire","UseGenbutsu","KeepRedFives","CallYakuhai","PreferKan","DeclareKyuushu"];
            var options=flags.ToDictionary(id => id,_ => "false"); options["Seed"]="123";
            await using var engine=await EngineClient.Start(EngineSpec.Default() with { Options=options },limit.Token);
            var definition=FormDefinition.Parse(await engine.Command("get_options",limit.Token));
            EngineSelectorForms.Properties(definition.Fields).Validate();
            var form=new FormSession(definition);
            foreach (string id in flags)
            {
                Require(form.GetValue(id) == "true" && form.SetValue(id,"false",out _),"Universal Forms checkbox "+id);
                Require(engine.Participant.Options[id] == "false","effective engine option recorded "+id);
            }
            Require(!form.SetValue("UseHandShape","bad",out _),"form rejects invalid boolean");
            try { await engine.Command("setoption UseHandShape bad",limit.Token); throw new Exception("protocol accepted bad boolean"); }
            catch (InvalidOperationException) { }
            var position=new Table().Observe();
            var chosen=JsonSerializer.Deserialize<Move>(await engine.Command("genmove "+JsonSerializer.Serialize(position,ReplayRecord.Json),limit.Token),ReplayRecord.Json);
            Require(chosen != null && position.Legal.Contains(chosen),"all-off engine returns legal moves");
            Require(!JsonSerializer.Serialize(position,ReplayRecord.Json).Contains("\"hands\""),"engine does not receive replay hands");
        }).GetAwaiter().GetResult();
    }
}
