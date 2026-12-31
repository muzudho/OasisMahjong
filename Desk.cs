using System.Drawing.Drawing2D;
using Bakelite;

namespace OasisMahjong;

internal sealed partial class MatchForm
{
    static readonly Color Ink = Color.FromArgb(18,38,51), Jade = Color.FromArgb(18,82,76),
        PanelInk = Color.FromArgb(21,46,58), Gold = Color.FromArgb(255,203,109),
        Mint = Color.FromArgb(137,230,196), Muted = Color.FromArgb(184,207,210), Paper = Color.FromArgb(253,248,228);

    static void Fill(Graphics g, Rectangle box, Color color)
    {
        using var brush = new SolidBrush(color);
        g.FillRectangle(brush,box);
    }

    static void Say(Graphics g, Rectangle area, string label, float size, Color color, bool bold = false, bool center = false)
    {
        using var font = new Font("Yu Gothic UI",size,bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel);
        using var brush = new SolidBrush(color);
        using var format = new StringFormat { Alignment = center ? StringAlignment.Center : StringAlignment.Near,
            LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(label,font,brush,area,format);
    }

    void ButtonAt(Graphics g, Rectangle area, string label, Action? click, bool primary = false)
    {
        Fill(g,area,click == null ? PanelInk : primary ? Gold : Color.FromArgb(44,80,94));
        Say(g,area,label,18,click == null ? Muted : primary ? Ink : Color.White,true,true);
        if (click != null) targets.Add((area,click));
    }

    void Setup(Graphics g)
    {
        Say(g,new(100,48,880,60),"麻雀　東一局",40,Paper,true);
        Say(g,new(103,111,940,34),"四人打ち  /  東一局　　各席をクリックして、人間か思考エンジンを選んでください。",19,Mint);
        for (int i = 0; i < 4; i++)
        {
            int index = i, y = 175 + i*76;
            Say(g,new(105,y,165,55),Table.Winds[i]+"家" + (i==0 ? "　親" : ""),23,Gold,true);
            var p = choices[selected[i]];
            ButtonAt(g,new(270,y,660,55),(p.Engine == null ? "人間   /   " + (p.Name == "人間" ? Table.Winds[i] + "家" : p.Name) : "CPU   /   " + p.Name),
                () => { selected[index] = (selected[index]+1)%choices.Length; Redraw(); });
            ButtonAt(g,new(940,y,70,55),"◀",() => { selected[index] = (selected[index]+choices.Length-1)%choices.Length; Redraw(); });
        }
        Say(g,new(104,484,930,35),"人間が２人以上のときは交代のたびに手牌を隠します。全席をCPUにすると観戦できます。",18,Paper);
        Say(g,new(104,523,920,34),"一翻しばり・喰いタンあり・頭ハネ。25,000点持ち。ドラ・裏ドラあり、カンなし。",17,Muted);
        if (!folderReported)
            Say(g,new(104,556,958,32),"牌譜の保存先をロビーに登録できませんでした。対局は続けられます。",16,Gold);
        ButtonAt(g,new(104,597,224,60),"遊び方と役",Help);
        ButtonAt(g,new(630,597,380,60),"東一局を始める　▶",StartGame,true);
    }

    void Help()
    {
        MessageBox.Show(this,
            "東→南→西→北の順に１枚引き、１枚捨てます。手牌を選んで［打牌］で確定します。\n" +
            "同じ牌３枚か、同じ種類の連番３枚を１組にして、４組と同じ牌２枚を揃えます。七対子・国士無双でも和了できます。\n\n"+
            "自分で引いて完成ならツモ、相手の捨て牌ならロン。どちらも役が１つ必要です。\n"+
            "鳴いていないときはツモ自体が役です。あと１枚なら［リーチ］で役を付けられます。以後はツモ切りです。\n"+
            "ポンは同じ２枚、チーは左隣（直前の席）の捨て牌で順子を作ります。鳴いたらリーチ不可。食い替え禁止。\n"+
            "鳴くときは、２～８だけで揃える断么九や、三元牌・東・自風の刻子を狙うと安心です。\n"+
            "自分の河に待ち牌があるとロン不可。見逃すと次のツモまで、リーチ後なら終局までロン不可です。\n\n"+
            "東一局のみ。70回のツモで流局。リーチは千点。流局はノーテン罰符3,000点。詳しい採用役はREADME参照。\n"+
            "人間が複数なら、手番や鳴きの確認の前に席名を見て端末を渡し、自分でふたを開けてください。",
            "遊び方　/　四人麻雀");
    }

    void Mask(Graphics g, Session s)
    {
        Fill(g,new(0,0,W,H),Ink);
        Say(g,new(0,115,W,48),"手牌を隠しています",26,Mint,true,true);
        Say(g,new(70,212,980,92),s.Label(s.Game.Seat) + " さんへ",44,Paper,true,true);
        Say(g,new(0,315,W,56),"この席の人に交代してから、下のボタンを押してください。",21,Muted,false,true);
        ButtonAt(g,new(380,426,360,74),"私の手牌を見る　▶",() => { s.Reveal(); Redraw(); },true);
        ButtonAt(g,new(470,603,180,45),"卓の設定へ",ResetGame);
    }

    static void Stone(Graphics g, int t, int x, int y, int width, int height, bool selected = false,
        bool grey = false, bool riichi = false)
    {
        var rect = new Rectangle(x,y,width,height);
        Fill(g,new(x,y+2,width,height),Color.FromArgb(122,145,138));
        Fill(g,rect,selected ? Gold : grey ? Color.FromArgb(130,155,153) : Paper);
        Color paint = t switch
        {
            >= 27 => t switch {31 => Color.SlateGray, 32 => Color.SeaGreen,33=>Color.Firebrick, _=> Ink},
            < 9 => Color.Maroon, < 18 => Color.MidnightBlue, _ => Color.FromArgb(0,103,72)
        };
        if (t < 27)
        {
            Say(g,new(x,y-1,width,height*6/10), (t%9+1).ToString(),height*0.50f,Ink,true,true);
            Say(g,new(x,y+height/2,width,height/2),"萬筒索"[t/9].ToString(),height*0.38f,paint,true,true);
        }
        else Say(g,rect,Tile.Name(t),width*0.75f,paint,true,true);
        if (riichi) Fill(g,new(x,y,width,4),Color.Crimson);
    }

    void Board(Graphics g, Session s)
    {
        var game = s.Game;
        Say(g,new(24,12,117,47),"東一局",25,Paper,true);
        Say(g,new(141,12,236,47),$"ドラ表示 {Tile.Name(game.DoraIndicator)}　供託 {game.Pot:N0}",16,Mint);
        Say(g,new(390,12,340,47),game.Event,21,Gold,true,true);
        Say(g,new(799,12,125,47),$"残り {game.Remaining} 枚",18,Mint);
        ButtonAt(g,new(933,12,74,40),"説明",Help);
        ButtonAt(g,new(1015,12,82,40),"設定",busy ? null : ResetGame);
        for (int i = 0; i < 4; i++)
        {
            int x = 23 + (i%2)*542, y = 67 + (i/2)*194;
            bool active = i == (game.Result == null ? game.Seat : game.Winner);
            Fill(g,new(x,y,531,186),active ? Jade : PanelInk);
            Say(g,new(x+15,y+4,295,34),(active ? "▶ " : "") + s.Label(i),18,active ? Gold : Paper,true);
            string state = game.Tenpai is { } waits ? (waits[i] ? "聴牌" : "ノーテン") : game.Ready(i) ? "リーチ" : "";
            int points = game.Points(i);
            string delta = game.Result == null ? "" : $" ({points-Table.StartingPoints:+#,0;-#,0;±0})";
            Say(g,new(x+294,y+4,234,34),$"{state}　{points:N0}{delta}",16,active ? Gold : Paper,true,true);
            int n = 0;
            foreach (var discard in game.Rivers[i])
            {
                bool last = i == game.LastDiscarder && n == game.Rivers[i].Count-1;
                Stone(g,discard.Tile,x+13+n%11*30,y+40+n/11*36,27,32,last,discard.Claimed,discard.Ready);
                n++;
            }
            n = 0;
            foreach (var set in game.Open[i])
            {
                int k = 0;
                foreach (int t in set.Tiles)
                    Stone(g,t,x+359+(n%2)*85+26*k++,y+49+(n/2)*51,24,31);
                n++;
            }
        }
        if (game.Result != null)
        {
            if (game.Score is { } score)
            {
                string value = score.Yakuman > 0 ? score.Limit : $"{score.Fu}符 {score.Han}翻　{score.Limit}";
                string payment = game.From >= 0 ? Table.Winds[game.From] + "家が支払い"
                    : game.Winner == 0 ? $"{score.ChildPays:N0}点オール"
                    : $"子 {score.ChildPays:N0}点　親 {score.DealerPays:N0}点";
                string sticks = game.Deposits > 0 ? $"　供託 ＋{game.Deposits:N0}点" : "";
                Say(g,new(24,456,1070,43),$"{Table.Winds[game.Winner]}家　{game.Result}　{value}　{score.Points:N0}点　{payment}{sticks}",22,Gold,true);
                string tags = string.Join("　",score.Awards.Select(a => a.Han == 0 ? a.Name : $"{a.Name} {a.Han}翻"));
                Say(g,new(24,499,1070,35),tags,17,Paper,true);
                int k = 0;
                foreach (int t in game.WinningHand) Stone(g,t,30+60*k++,540,54,72);
                if (game.UraIndicator is int ura)
                    Say(g,new(885,548,210,54),$"裏ドラ表示　{Tile.Name(ura)}",18,Mint);
            }
            else
            {
                int count = game.Tenpai!.Count(t => t);
                string transfer = count is 0 or 4 ? "点棒の移動なし" : "ノーテン罰符　合計3,000点";
                Say(g,new(24,460,1070,54),$"流局　　聴牌 {count} 人　　{transfer}",23,Gold,true);
                if (game.Pot > 0) Say(g,new(24,520,1070,40),$"供託 {game.Pot:N0} 点は卓に残ります。「もう一局」で持ち点と供託をリセットします。",18,Paper);
            }
            Say(g,new(28,626,475,52),notice,17,Muted);
            ButtonAt(g,new(643,626,202,52),"卓の設定へ",ResetGame);
            ButtonAt(g,new(865,626,223,52),"もう一局",async () => { session = null; Redraw(); await Retire(s); if (!closing) StartGame(); },true);
            return;
        }
        if (s.Visible is not { } v)
        {
            if (!s.Shared && s.Seats.Any(p => p.Engine == null))
            {
                int human = Array.FindIndex(s.Seats,p => p.Engine == null);
                int pos = 0;
                foreach (int tile in game.HandOf(human)) Stone(g,tile,28 + pos++*72,528,65,84);
            }
            Say(g,new(30,463,1050,51),notice == "" ? s.Label(game.Seat)+"　思考中…" : notice,23,Mint,true,true);
            return;
        }
        if (s.Shared) ButtonAt(g,new(929,458,167,42),"ふたを閉じる",Cover);
        bool reply = v.From >= 0;
        string prompt = reply ? $"{Table.Winds[v.From]}家の {Tile.Name(v.Offered)} に応答" :
            declaring ? "リーチ宣言で捨てる牌を選択" : game.Ready(v.Seat) ? "リーチ中・ツモ切り" : "捨てる牌を選んで打牌";
        Say(g,new(26,459,898,40),$"{s.Label(v.Seat)}　　{prompt}",20,Paper,true);
        int x0 = 28;
        for (int i = 0; i < v.Hand.Length; i++)
        {
            bool draw = v.Drew && i == v.Hand.Length-1;
            int t = v.Hand[i], idx = i, x = x0 + i*72 + (draw ? 20 : 0);
            bool legal = !reply && (!game.Ready(v.Seat) || draw) &&
                v.Legal.Contains(new Move(declaring ? "riichi" : "discard",t));
            Stone(g,t,x,528-(chosen == i ? 13 : 0),65,84,chosen == i,!reply && !legal);
            if (legal) targets.Add((new(x,515,65,100),() => {chosen=idx; Redraw();}));
            if (draw) Say(g,new(x,493,65,24),"ツモ牌",14,Gold,true,true);
        }
        if (reply)
        {
            int x = 24;
            foreach (Move m in v.Legal)
            {
                string label = m.Kind switch
                {
                    "pass" => "見送る", "ron" => "ロン", "pon" => "ポン",
                    _ => "チー " + string.Concat(Enumerable.Range(m.Tile,3).Select(Tile.Name))
                };
                int width = m.Kind == "chi" ? 200 : 134;
                ButtonAt(g,new(x,640,width,56),label,() => Act(m),m.Kind == "ron");
                x += width+10;
            }
        }
        else
        {
            if (chosen >= 0)
            {
                var rest = v.Hand.ToList();
                rest.RemoveAt(chosen);
                var waits = Hand.Waits(rest.ToArray(), v.Open[v.Seat].Length);
                Say(g,new(26,638,560,56),waits.Length > 0 ? "待ち　"+string.Join("  ",waits.Select(Tile.Name)) :
                    Tile.Name(v.Hand[chosen])+" を捨てる",18,Paper);
            }
            else Say(g,new(26,638,560,56),v.Open[v.Seat].Length == 0 ? "４組と雀頭、七対子、国士無双を狙います" : "鳴いたら役が必要です",17,Muted);
            if (v.Legal.Any(m => m.Kind == "tsumo")) ButtonAt(g,new(589,640,136,56),"ツモ",()=>Act(new("tsumo",v.Hand[^1])),true);
            if (v.Legal.Any(m => m.Kind == "riichi"))
                ButtonAt(g,new(737,640,152,56),declaring ? "取り消し" : "リーチ",()=> {declaring=!declaring; chosen=-1; Redraw();});
            ButtonAt(g,new(901,640,193,56),declaring ? "リーチ打牌" : "打牌",chosen < 0 ? null :
                () => Act(new(declaring ? "riichi" : "discard",v.Hand[chosen])),true);
        }
    }
}
