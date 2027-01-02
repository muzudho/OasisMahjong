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

    static string LengthName(MatchLength mode) => mode switch
    {
        MatchLength.East => "東風戦", MatchLength.Half => "半荘", _ => "東一局"
    };

    void Setup(Graphics g)
    {
        Say(g,new(103,35,320,58),"四人麻雀",38,Paper,true);
        Say(g,new(105,98,780,42),"各席をクリックして、人間か思考エンジンを選んでください。",19,Mint);
        foreach (var (mode,label) in new[] { (MatchLength.Single,"東一局"), (MatchLength.East,"東風戦"), (MatchLength.Half,"半荘") })
        {
            ButtonAt(g,new(449+(int)mode*190,42,181,50),label,() => { length=mode; Redraw(); },length==mode);
        }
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
        Say(g,new(104,523,920,34),$"延長{(matchRules.Extend ? "あり" : "なし")}・アガリやめ{(matchRules.AgariYame ? "あり" : "なし")}　{matchRules.ReturnPoints:N0}点返し　ウマ {matchRules.UmaSecond}–{matchRules.UmaFirst}",17,Muted);
        if (!folderReported)
            Say(g,new(104,556,958,32),"牌譜の保存先をロビーに登録できませんでした。対局は続けられます。",16,Gold);
        ButtonAt(g,new(104,597,224,60),"遊び方と役",Help);
        ButtonAt(g,new(343,597,270,60),"終局・成績の設定",ConfigureMatch);
        ButtonAt(g,new(630,597,380,60),"対局を始める　▶",StartGame,true);
        ButtonAt(g,new(900,98,160,42),"牌譜を開く",()=>OpenReplay());
    }

    void Help()
    {
        MessageBox.Show(this,
            "東→南→西→北の順に１枚引き、１枚捨てます。手牌を選んで［打牌］で確定します。\n" +
            "同じ牌３枚か、同じ種類の連番３枚を１組にして、４組と同じ牌２枚を揃えます。七対子・国士無双でも和了できます。\n\n"+
            "自分で引いて完成ならツモ、相手の捨て牌ならロン。どちらも役が１つ必要です。\n"+
            "鳴いていないときはツモ自体が役です。あと１枚なら［リーチ］で役を付けられます。以後はツモ切りか条件を満たす暗槓です。\n"+
            "ポンは同じ２枚、チーは左隣（直前の席）の捨て牌で順子を作ります。鳴いたらリーチ不可。食い替え禁止。\n"+
            "鳴くときは、２～８だけで揃える断么九や、三元牌・場風・自風の刻子を狙うと安心です。\n"+
            "自分の河に待ち牌があるとロン不可。見逃すと次のツモまで、リーチ後なら終局までロン不可です。\n\n"+
            "暗槓・加槓は手牌の下、大明槓は捨て牌への応答から選びます。赤い５はドラです。\n"+
            "リーチ後の一巡は一発の機会です。鳴きやカンが入ると消えます。親の和了・聴牌で連荘します。\n"+
            "東風戦・半荘の延長、アガリやめ、ウマ・オカは開始前の［終局・成績の設定］で変更できます。東一局は練習用です。\n"+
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

    internal static void Stone(Graphics g, int t, int x, int y, int width, int height, bool selected = false,
        bool grey = false, bool riichi = false)
    {
        var rect = new Rectangle(x,y,width,height);
        Fill(g,new(x,y+2,width,height),Color.FromArgb(122,145,138));
        Fill(g,rect,selected ? Gold : grey ? Color.FromArgb(130,155,153) : Paper);
        bool red = t >= 34;
        t = Tile.Base(t);
        Color paint = t switch
        {
            >= 27 => t switch {31 => Color.SlateGray, 32 => Color.SeaGreen,33=>Color.Firebrick, _=> Ink},
            < 9 => Color.Maroon, < 18 => Color.MidnightBlue, _ => Color.FromArgb(0,103,72)
        };
        if (t < 27)
        {
            Say(g,new(x,y-1,width,height*6/10), (t%9+1).ToString(),height*0.50f,red ? Color.Crimson : Ink,true,true);
            Say(g,new(x,y+height/2,width,height/2),"萬筒索"[t/9].ToString(),height*0.38f,paint,true,true);
        }
        else Say(g,rect,Tile.Name(t),width*0.75f,paint,true,true);
        if (red) Fill(g,new(x+2,y+4,Math.Max(3,width/10),height-8),Color.Crimson);
        if (riichi) Fill(g,new(x,y,width,4),Color.Crimson);
    }

    static void WallStrip(Graphics g, int remaining)
    {
        Say(g,new(26,433,78,25),"残り山",15,Mint,true);
        // 配牌後の最大70枚。２段×２列の４枚ごとに区切る。
        for (int i = 0; i < 70; i++)
        {
            int x = 109 + i/4*30 + i%4/2*12;
            int y = 434 + i%2*12;
            Fill(g,new(x,y,10,10),PanelInk);
            if (i >= remaining) continue;
            Fill(g,new(x,y,10,10),Color.FromArgb(67,128,113));
            Fill(g,new(x,y,10,8),Mint);
        }
        Say(g,new(651,433,105,25),"４枚 ≈ １巡",14,Muted);
        Say(g,new(769,433,90,25),"王牌 14枚",15,Gold,true);
        // 王牌は補充を含め常に14枚。通常のツモ山と分けて表示する。
        for (int i = 0; i < 14; i++)
        {
            int x = 867 + i/2*12, y = 434 + i%2*12;
            Fill(g,new(x,y,10,10),Color.FromArgb(151,112,54));
            Fill(g,new(x,y,10,8),Gold);
        }
        Say(g,new(960,433,137,25),"通常のツモ対象外",13,Muted);
    }

    void Board(Graphics g, Session s)
    {
        var game = s.Game;
        Say(g,new(24,3,216,33),game.Round.Title,21,Paper,true);
        Say(g,new(24,33,218,28),$"{LengthName(game.Round.Length)}　供託 {game.Pot:N0}",15,Mint);
        Say(g,new(247,12,52,42),"表示",16,Muted,true);
        int marker = 0;
        foreach (int tile in game.Indicators) Stone(g,tile,299+33*marker++,10,29,40);
        Say(g,new(469,12,333,47),game.Event,19,Gold,true,true);
        Say(g,new(806,12,122,47),$"残り {game.Remaining} 枚",17,Mint);
        ButtonAt(g,new(933,12,74,40),"説明",Help);
        ButtonAt(g,new(1015,12,82,40),"設定",busy ? null : ResetGame);
        for (int i = 0; i < 4; i++)
        {
            int x = 23 + (i%2)*542, y = 67 + (i/2)*185;
            bool active = i == (game.Result == null ? game.Seat : game.Winner);
            Fill(g,new(x,y,531,177),active ? Jade : PanelInk);
            Say(g,new(x+15,y+4,295,34),(active ? "▶ " : "") + s.Label(i),18,active ? Gold : Paper,true);
            string state = game.NagashiWinners.Contains(i) ? "流し満貫" : !game.Aborted && game.NagashiWinners.Length == 0 && game.Tenpai is { } waits ? (waits[i] ? "聴牌" : "ノーテン") : game.Ready(i) && game.Result == null ? "リーチ" : "";
            int points = game.Points(i);
            string delta = game.Result == null ? "" : $" ({points-game.Round.Initial[i]:+#,0;-#,0;±0})";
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
                int gx = x+354+(n%2)*86, gy = y+53+(n/2)*67;
                foreach (int t in set.Tiles) Stone(g,t,gx+20*k++,gy,19,28);
                if (set.Kan) Say(g,new(gx,gy+30,78,25),set.Concealed ? "暗槓" : "明槓",14,Gold,true,true);
                n++;
            }
        }
        if (game.Result != null)
        {
            if (game.FinalStandings is { } standings) { FinalResults(g,s,standings); return; }
            if (game.Score is { } score)
            {
                string value = score.Yakuman > 0 ? score.Limit : $"{score.Fu}符 {score.Han}翻　{score.Limit}";
                string payment = game.From >= 0 ? Table.Winds[game.From] + "家が支払い"
                    : game.Winner == 0 ? $"{score.ChildPays:N0}点オール"
                    : $"子 {score.ChildPays:N0}点　親 {score.DealerPays:N0}点";
                string sticks = game.Deposits > 0 ? $"　供託 ＋{game.Deposits:N0}点" : "";
                Say(g,new(24,456,1070,43),$"{Table.Winds[game.Winner]}家　{game.Result}　{value}　{score.Points:N0}点　{payment}{sticks}",22,Gold,true);
                string tags = string.Join("　",score.Awards.Select(a => a.Han == 0 ? a.Name : $"{a.Name} {a.Han}翻"));
                Say(g,new(24,499,1070,35),tags,tags.Length > 60 ? 13 : 17,Paper,true);
                int k = 0;
                foreach (int t in game.WinningHand.Concat(game.Open[game.Winner].SelectMany(gp => gp.Tiles)))
                    Stone(g,t,25+47*k++,539,44,56);
                if (game.UraIndicators.Length > 0)
                {
                    Say(g,new(883,532,200,28),"裏ドラ表示",15,Mint);
                    int j = 0;
                    foreach (int t in game.UraIndicators) Stone(g,t,884+36*j++,562,32,42);
                }
            }
            else if (game.NagashiWinners.Length > 0)
            {
                string names = string.Join("・",game.NagashiWinners.Select(i => Table.Winds[i]+"家"));
                Say(g,new(24,460,1070,54),$"流し満貫　{names}　満貫ツモ払い",23,Gold,true);
                Say(g,new(24,520,1070,40),"ノーテン罰符なし。本場を加算し、供託は成立者の東家に近い席へ。",18,Paper);
            }
            else
            {
                int count = game.Tenpai!.Count(t => t);
                string transfer = count is 0 or 4 ? "点棒の移動なし" : "ノーテン罰符　合計3,000点";
                string draw = game.Aborted ? $"{game.AbortReason}　途中流局" : $"流局　　聴牌 {count} 人　　{transfer}";
                Say(g,new(24,460,1070,54),draw,23,Gold,true);
                if (game.FinalSticksSeat >= 0) Say(g,new(24,520,1070,40),$"供託 {game.Deposits:N0} 点は首位の{Table.Winds[game.FinalSticksSeat]}家へ。",18,Paper);
                else if (game.Pot > 0) Say(g,new(24,520,1070,40),$"供託 {game.Pot:N0} 点は卓に残ります。",18,Paper);
            }
            if (game.NextRound is { } next)
                Say(g,new(26,598,1066,29),$"次は {next.Title}　{(next.Number == game.Round.Number ? "連荘" : "親交代")}　供託 {next.Sticks:N0}点",17,Mint,true);
            else if (game.Round.Length != MatchLength.Single)
            {
                string order = string.Join("　",game.Ranking.Select((i,r) => $"{r+1}位 {Table.Winds[i]}家 {s.Seats[i].Name[..Math.Min(6,s.Seats[i].Name.Length)]} {game.Points(i):N0}"));
                Say(g,new(26,598,1066,29),"終局　" + order,17,Mint,true);
            }
            SavedRecordButton(g,s);
            ButtonAt(g,new(643,626,202,52),"卓の設定へ",ResetGame);
            if (game.NextRound != null) ButtonAt(g,new(865,626,223,52),"次局へ　▶",ContinueMatch,true);
            else ButtonAt(g,new(865,626,223,52),length == MatchLength.Single ? "もう一局" : "再戦",async () => { session = null; Redraw(); await Retire(s); if (!closing) StartGame(); },true);
            return;
        }
        WallStrip(g,game.Remaining);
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
        string prompt = v.PendingKan != null ? $"{Table.Winds[v.From]}家のカン　{Tile.Name(v.Offered)} に応答" : reply ? $"{Table.Winds[v.From]}家の {Tile.Name(v.Offered)} に応答" :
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
                    "pass" => "見送る", "ron" => "ロン", "pon" => "ポン", "daiminkan" => "大明槓",
                    _ => "チー " + string.Concat(Enumerable.Range(m.Tile,3).Select(Tile.Name))
                };
                int width = m.Kind == "chi" ? 180 : 116;
                ButtonAt(g,new(x,640,width,56),label,() => Act(m),m.Kind == "ron");
                x += width+10;
            }
        }
        else
        {
            var kans = v.Legal.Where(m => m.Kind is "ankan" or "kakan").ToArray();
            if (!declaring && kans.Length > 0)
            {
                int x = 24;
                foreach (var kan in kans)
                {
                    ButtonAt(g,new(x,640,131,56),(kan.Kind == "ankan" ? "暗槓 " : "加槓 ")+Tile.Name(kan.Tile),()=>Act(kan));
                    x += 138;
                }
            }
            else if (v.Legal.Contains(new Move("kyuushu")))
                ButtonAt(g,new(24,640,180,56),"九種九牌で流局",()=>Act(new("kyuushu")));
            else if (chosen >= 0)
            {
                var rest = v.Hand.ToList();
                rest.RemoveAt(chosen);
                var used = Tile.Count(rest.Concat(v.Open[v.Seat].SelectMany(set => set.Tiles)));
                var waits = Hand.Waits(rest.ToArray(), v.Open[v.Seat].Length).Where(t => used[t] < 4).ToArray();
                Say(g,new(26,638,560,56),waits.Length > 0 ? "待ち　"+string.Join("  ",waits.Select(Tile.Name)) :
                    Tile.Name(v.Hand[chosen])+" を捨てる",18,Paper);
            }
            else Say(g,new(26,638,560,56),v.Open[v.Seat].All(g => g.Concealed) ? "４組と雀頭、七対子、国士無双を狙います" : "鳴いたら役が必要です",17,Muted);
            if (v.Legal.Any(m => m.Kind == "tsumo")) ButtonAt(g,new(589,640,136,56),"ツモ",()=>Act(new("tsumo",v.Hand[^1])),true);
            if (v.Legal.Any(m => m.Kind == "riichi"))
                ButtonAt(g,new(737,640,152,56),declaring ? "取り消し" : "リーチ",()=> {declaring=!declaring; chosen=-1; Redraw();});
            ButtonAt(g,new(901,640,193,56),declaring ? "リーチ打牌" : "打牌",chosen < 0 ? null :
                () => Act(new(declaring ? "riichi" : "discard",v.Hand[chosen])),true);
        }
    }
}
