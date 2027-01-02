using Bakelite;
using System.Drawing.Drawing2D;

namespace OasisMahjong;

internal sealed class ReplayForm : Form
{
    readonly ReplayRecord record;
    readonly ReplayCanvas canvas;
    readonly TrackBar slider=new() { Dock=DockStyle.Fill, TickStyle=TickStyle.None, SmallChange=1, LargeChange=10 };
    readonly System.Windows.Forms.Timer timer=new() { Interval=750 };
    readonly Button play=new() { Text="▶ 再生", AutoSize=true };
    readonly Label position=new() { AutoSize=true, Padding=new(6,9,0,0) };
    readonly ComboBox seat=new() { DropDownStyle=ComboBoxStyle.DropDownList, Width=200 };

    public ReplayForm(ReplayRecord record)
    {
        this.record=record;
        Text="麻雀　牌譜の再生・検討　／　"+record.Title;
        ClientSize=new(1120,795); MinimumSize=new(850,640); StartPosition=FormStartPosition.CenterParent;
        KeyPreview=true;
        canvas=new ReplayCanvas(record) { Dock=DockStyle.Fill };
        var controls=new FlowLayoutPanel { Dock=DockStyle.Bottom, Height=48, Padding=new(8), WrapContents=false };
        void Button(string text,Action action)
        {
            var button=new Button { Text=text,AutoSize=true };
            button.Click+=(_,_) => { Stop(); action(); }; controls.Controls.Add(button);
        }
        Button("|◀ 最初",()=>Seek(0)); Button("◀ 一手",()=>Seek(slider.Value-1));
        controls.Controls.Add(play); play.Click+=(_,_) =>
        {
            if (timer.Enabled) Stop();
            else { if (slider.Value == slider.Maximum) Seek(0); timer.Start(); play.Text="Ⅱ 停止"; }
        };
        Button("一手 ▶",()=>Seek(slider.Value+1)); Button("最後 ▶|",()=>Seek(slider.Maximum));
        seat.Items.AddRange(record.Names); seat.SelectedIndex=0;
        seat.SelectedIndexChanged+=(_,_) => { canvas.ViewSeat=seat.SelectedIndex; canvas.SelectedTile=-1; canvas.Invalidate(); };
        controls.Controls.Add(seat); controls.Controls.Add(position);
        Button("対局条件",() =>
        {
            using var dialog=new Form { Text="対局・エンジンの設定",ClientSize=new(700,560),StartPosition=FormStartPosition.CenterParent };
            dialog.Controls.Add(new TextBox { Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,
                WordWrap=false,Text=record.Details });
            dialog.ShowDialog(this);
        });
        slider.Maximum=record.Frames.Length-1;
        slider.MouseDown+=(_,_)=>Stop();
        slider.ValueChanged+=(_,_) => { canvas.Index=slider.Value; canvas.SelectedTile=-1;
            position.Text=$"{slider.Value} / {slider.Maximum}"; canvas.Invalidate(); };
        var seekBar=new Panel { Dock=DockStyle.Bottom,Height=35 }; seekBar.Controls.Add(slider);
        Controls.Add(canvas); Controls.Add(seekBar); Controls.Add(controls);
        timer.Tick+=(_,_) => { if (slider.Value == slider.Maximum) Stop(); else Seek(slider.Value+1); };
        KeyDown+=(_,e) =>
        {
            if (e.KeyCode is Keys.Left or Keys.Right or Keys.Home or Keys.End)
            {
                Stop(); Seek(e.KeyCode switch { Keys.Left=>slider.Value-1,Keys.Right=>slider.Value+1,Keys.Home=>0,_=>slider.Maximum });
                e.Handled=true; e.SuppressKeyPress=true;
            }
        };
        Seek(0);
    }

    void Stop() { timer.Stop(); play.Text="▶ 再生"; }
    internal void Seek(int step)
    {
        slider.Value=Math.Clamp(step,0,slider.Maximum);
        canvas.Index=slider.Value; position.Text=$"{slider.Value} / {slider.Maximum}"; canvas.Invalidate();
    }
    internal int Position => slider.Value;
    internal ReplayCanvas Canvas => canvas;
    protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
}

internal sealed class ReplayCanvas(ReplayRecord record) : Control
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int Index { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int ViewSeat { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int SelectedTile { get; set; } = -1;
    float scale,left,top;

    protected override void OnPaint(PaintEventArgs e)
    {
        DoubleBuffered=true;
        var g=e.Graphics; g.Clear(Color.FromArgb(13,30,39));
        scale=Math.Min(Width/1120f,Height/710f); if (scale <= 0) return;
        left=(Width-1120*scale)/2; top=(Height-710*scale)/2;
        g.TranslateTransform(left,top); g.ScaleTransform(scale,scale); g.SmoothingMode=SmoothingMode.AntiAlias;
        var frame=record.Frames[Index];
        Color paper=Color.FromArgb(253,248,228), mint=Color.FromArgb(137,230,196),gold=Color.FromArgb(255,203,109);
        void TextAt(string text,int x,int y,int w,int h,float size,Color color,bool bold=false)
        {
            using var font=new Font("Yu Gothic UI",size,bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel);
            using var brush=new SolidBrush(color);
            using var format=new StringFormat { Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap };
            g.DrawString(text,font,brush,new Rectangle(x,y,w,h),format);
        }
        TextAt(record.Title+"　"+frame.Label,22,8,1076,30,21,gold,true);
        TextAt(record.FullHands ? "終局後の検討用手牌　／　下の手牌をクリックすると、捨てた場合の待ちを確認できます" :
            "旧牌譜：途中の手牌・点数やドラは未記録。鳴きの赤牌内訳も一部不明です。",22,40,1076,28,15,mint);
        for (int s=0; s<4; s++)
        {
            int x=22+s%2*542,y=77+s/2*194;
            using var brush=new SolidBrush(s == ViewSeat ? Color.FromArgb(18,82,76) : Color.FromArgb(21,46,58));
            g.FillRectangle(brush,x,y,531,184);
            TextAt(record.Names[s],x+12,y+5,315,29,18,paper,true);
            TextAt(frame.Points == null ? "点数未記録" : $"{frame.Points[s]:N0}点",x+354,y+5,168,29,16,paper);
            for (int n=0; n<frame.Rivers[s].Length; n++)
            {
                var d=frame.Rivers[s][n];
                MatchForm.Stone(g,d.Tile,x+12+n%11*30,y+39+n/11*34,27,30,grey:d.Claimed,riichi:d.Ready);
            }
            for (int n=0; n<frame.Melds[s].Length; n++)
            {
                var set=frame.Melds[s][n]; int gx=x+353+n%2*86,gy=y+44+n/2*65;
                for (int k=0;k<set.Tiles.Length;k++) MatchForm.Stone(g,set.Tiles[k],gx+k*20,gy,19,29);
                if (set.Kan) TextAt(set.Concealed ? "暗槓" : "明槓",gx,gy+31,85,23,13,gold);
            }
        }
        TextAt($"残り {frame.Remaining?.ToString() ?? "—"} 枚　供託 {frame.Pot?.ToString("N0") ?? "—"}点　ドラ表示",24,463,600,29,17,mint);
        for (int i=0;i<frame.Indicators.Length;i++) MatchForm.Stone(g,frame.Indicators[i],640+i*34,458,29,39);
        TextAt(record.Names[ViewSeat]+" の手牌",24,501,1066,29,18,paper,true);
        var hand=frame.Hands?[ViewSeat] ?? (frame.Winner == ViewSeat ? frame.WinningHand : null);
        if (hand == null) TextAt("この牌譜には手牌が保存されていません。",24,553,1050,50,22,paper);
        else
        {
            for (int i=0;i<hand.Length;i++) MatchForm.Stone(g,hand[i],24+i*72,541-(SelectedTile == i ? 8 : 0),65,81,SelectedTile == i);
            if (frame.Drew && frame.Result == null && frame.Seat == ViewSeat && hand.Length > 0)
                TextAt("ツモ牌",24+(hand.Length-1)*72,515,65,23,14,gold);
            TextAt(AnalysisText(frame,ViewSeat,SelectedTile),24,635,1066,33,17,mint);
        }
        if (frame.Result != null) TextAt("結果："+frame.Result+(frame.Score == null ? "" : $"　{frame.Score.Yaku}　{frame.Score.Points:N0}点"),24,675,1066,30,18,gold,true);
    }

    internal static string AnalysisText(ReplayFrame frame,int seat,int selected)
    {
        var knownHand=frame.Hands?[seat] ?? (frame.Winner == seat ? frame.WinningHand : null);
        if (knownHand == null) return "手牌未記録";
        var hand=knownHand.ToList(); int open=frame.Melds[seat].Length;
        string prefix="";
        if (hand.Count+3*open == 14)
        {
            if (selected < 0 || selected >= hand.Count) return "捨てる候補の牌をクリックして、待ちを比較できます。";
            prefix=Tile.Name(hand[selected])+"を捨てる："; hand.RemoveAt(selected);
        }
        if (hand.Count+3*open != 13) return "この時点の手牌では待ちを計算できません。";
        var all=Tile.Count(hand.Concat(frame.Melds[seat].SelectMany(m => m.Tiles)));
        var waits=Hand.Waits(hand.ToArray(),open).Where(t => all[t] < 4).ToArray();
        return prefix+(waits.Length == 0 ? "聴牌していません。" : "形の待ち　"+string.Join("　",waits.Select(Tile.Name))+"（役・フリテンの判定は含みません）");
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (scale <= 0 || e.Button != MouseButtons.Left) return;
        int x=(int)((e.X-left)/scale),y=(int)((e.Y-top)/scale),index=(x-24)/72;
        var frame=record.Frames[Index];
        var hand=frame.Hands?[ViewSeat] ?? (frame.Winner == ViewSeat ? frame.WinningHand : null);
        if (x >= 24 && y is >= 533 and <= 624 && hand != null && index < hand.Length &&
            (x-24)%72 < 65) { SelectedTile=index; Invalidate(); }
    }
}
