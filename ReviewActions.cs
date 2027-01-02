namespace OasisMahjong;

internal sealed partial class MatchForm
{
    void OpenReplay(string? path=null)
    {
        if (path == null)
        {
            using var picker=new OpenFileDialog { Title="麻雀の牌譜を開く",Filter="麻雀の牌譜 (record.json)|*.json",
                InitialDirectory=Directory.Exists(Program.RecordRoot) ? Program.RecordRoot : AppContext.BaseDirectory };
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            path=picker.FileName;
        }
        try { using var review=new ReplayForm(ReplayRecord.Load(path)); review.ShowDialog(this); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException or ArgumentException)
        { MessageBox.Show(this,"牌譜を開けませんでした。\n"+ex.Message,"麻雀の牌譜"); }
    }

    void SavedRecordButton(Graphics g,Session s)
    {
        if (s.LastRecord is { } path) ButtonAt(g,new(24,626,230,52),"この局を検討",()=>OpenReplay(path));
        else Say(g,new(28,626,475,52),notice,17,Muted);
    }
}
