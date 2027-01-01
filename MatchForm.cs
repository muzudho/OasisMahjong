using Bakelite;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace OasisMahjong;

internal sealed partial class MatchForm : Form
{
    readonly Player[] choices;
    readonly bool folderReported;
    readonly int[] selected = new int[4];
    readonly System.Windows.Forms.Timer timer = new() { Interval = 360 };
    readonly CancellationTokenSource lifetime = new();
    Session? session;
    bool busy, closing, declaring, changing;
    int chosen = -1;
    string notice = "";
    readonly List<(Rectangle Area, Action Click)> targets = [];
    float scale, left, top;
    const int W = 1120, H = 720;

    public MatchForm(List<EngineSpec> engines, List<string> humans, bool reported = true)
    {
        var version = typeof(MatchForm).Assembly.GetName().Version!;
        Text = $"ゲームオアシス   /   麻雀   •   OasisMahjong   v{version.ToString(3)}";
        folderReported = reported;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new(1120,720);
        MinimumSize = new(820,560);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.FromArgb(13,30,39);
        var people = humans.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => new Player(n)).ToList();
        people.Insert(0, new("人間"));
        choices = [..people, ..engines.Select(e => new Player(e.Name,e))];
        Array.Fill(selected, choices.Length-1);
        selected[0] = people.Count == 1 ? 0 : 1;
        timer.Tick += async (_,_) => await Advance();
        Deactivate += (_,_) => Cover();
        Resize += (_,_) => { if (WindowState == FormWindowState.Minimized) Cover(); };
    }

    void Cover()
    {
        if (session is not { Shared:true } s) return;
        s.Hide();
        ResetChoice();
        Redraw();
    }

    void ResetChoice() { chosen = -1; declaring = false; }

    void Redraw()
    {
        targets.Clear();
        Invalidate();
        Update();
    }

    MatchLength length = MatchLength.Single;
    MatchRules matchRules = new(true,true,30000,10,20);

    void ContinueMatch()
    {
        session!.NextHand();
        notice = "";
        ResetChoice();
        Redraw();
        Schedule();
    }

    void StartGame()
    {
        // 連荘・親交代の後でも同じ人に端末を渡せるよう、開始時の席を名札に残す。
        var players = selected.Select((index,i) =>
        {
            var player = choices[index];
            return player.Name == "人間" ? player with { Name = $"人間{ i+1 }" } : player;
        }).ToArray();
        session = new Session(players,length,rules:matchRules);
        notice = "";
        ResetChoice();
        Redraw();
        Schedule();
    }

    void Schedule()
    {
        if (closing || session == null) return;
        if (session.Game.Result != null)
        {
            try { session.Save(); notice = "対局記録を保存しました"; }
            catch (Exception) { notice = "対局記録を保存できませんでした"; }
            Redraw();
        }
        else if (!session.Human) timer.Start();
    }

    async Task Advance()
    {
        timer.Stop();
        if (session == null || closing || busy || session.Human || session.Game.Result != null) return;
        busy = true;
        try
        {
            await session.Think(lifetime.Token);
            if (!closing) { ResetChoice(); Redraw(); Schedule(); }
        }
        catch (Exception)
        {
            if (!closing) { notice = "思考エンジンと対局できません。配備先と動作を確認してください。"; busy = false; Redraw(); }
        }
        finally { busy = false; if (closing) Close(); }
    }

    void Act(Move move)
    {
        session!.Play(move);
        ResetChoice();
        Redraw();
        Schedule();
    }

    async void ResetGame()
    {
        timer.Stop();
        var old = session;
        if (old == null || busy) return;
        old.Hide();
        ResetChoice();
        Redraw();
        if (old.Game.Result == null && MessageBox.Show(this,"この対局を中断して卓の設定へ戻りますか？","麻雀",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) { Schedule(); return; }
        session = null;
        notice = "";
        Redraw();
        await Retire(old);
    }

    async Task Retire(Session old)
    {
        changing = true;
        try { await old.DisposeAsync(); }
        catch (Exception) { if (!closing) MessageBox.Show(this, "エンジンの終了を確認できませんでした。","麻雀"); }
        finally { changing = false; if (closing) Close(); }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        closing = true;
        timer.Stop();
        lifetime.Cancel();
        if (busy || changing) { e.Cancel = true; return; }
        if (session is { } current)
        {
            // Keep asynchronous engine shutdown independent of the closing UI thread.
            try { Task.Run(async () => await current.DisposeAsync()).GetAwaiter().GetResult(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.GetType().Name); }
            session = null;
        }
        timer.Dispose();
        lifetime.Dispose();
        base.OnFormClosing(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (changing || e.Button != MouseButtons.Left || scale <= 0 || closing) return;
        var hit = targets.LastOrDefault(t => t.Area.Contains((int)((e.X-left)/scale),(int)((e.Y-top)/scale)));
        hit.Click?.Invoke();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && session?.Shared == true) { Cover(); return true; }
        return base.ProcessCmdKey(ref msg,keyData);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        scale = Math.Min(ClientSize.Width/(float)W,ClientSize.Height/(float)H);
        if (scale <= 0) return;
        left = (ClientSize.Width-W*scale)/2;
        top = (ClientSize.Height-H*scale)/2;
        g.TranslateTransform(left,top);
        g.ScaleTransform(scale,scale);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        targets.Clear();
        if (session == null) Setup(g);
        else if (session.Covered) Mask(g,session);
        else Board(g,session);
    }
}
