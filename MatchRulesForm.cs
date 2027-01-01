using Bakelite;

namespace OasisMahjong;

internal sealed partial class MatchForm
{
    void ConfigureMatch()
    {
        using var dialog = new Form { Text="終局・成績の設定", ClientSize=new(530,325),
            FormBorderStyle=FormBorderStyle.FixedDialog, StartPosition=FormStartPosition.CenterParent,
            MaximizeBox=false, MinimizeBox=false, Font=Font };
        var extend = new CheckBox { Name="extend", Text="30,000点未満なら延長（東風→南場、半荘→西場）", Checked=matchRules.Extend,
            AutoSize=true, Location=new(22,22) };
        var agari = new CheckBox { Name="agari", Text="最終局の親が30,000点以上のトップで和了したら終了", Checked=matchRules.AgariYame,
            AutoSize=true, Location=new(22,62) };
        var returns = new ComboBox { Name="returns", DropDownStyle=ComboBoxStyle.DropDownList, Location=new(140,109), Width=355 };
        returns.Items.AddRange(["25,000点返し（オカなし）","30,000点返し（トップにオカ20）"]);
        returns.SelectedIndex=matchRules.ReturnPoints == 30000 ? 1 : 0;
        var uma = new ComboBox { Name="uma", DropDownStyle=ComboBoxStyle.DropDownList, Location=new(140,151), Width=355 };
        uma.Items.AddRange(["なし","5–10（+10 / +5 / −5 / −10）","10–20（+20 / +10 / −10 / −20）","10–30（+30 / +10 / −10 / −30）"]);
        uma.SelectedIndex=matchRules.UmaFirst switch { 10=>1,20=>2,30=>3,_=>0 };
        dialog.Controls.AddRange([extend,agari,returns,uma,
            new Label { Text="返し点・オカ", AutoSize=true, Location=new(22,113) },
            new Label { Text="順位ウマ", AutoSize=true, Location=new(22,155) },
            new Label { Text="25,000点持ち。100点＝0.1ポイント。東一局の練習には適用しません。\n同点は起家順。テンパイやめなし。マイナス点で終了（0点は続行）。", AutoSize=true, Location=new(22,203) }]);
        var ok = new Button { Text="適用", DialogResult=DialogResult.OK, Location=new(292,275), Size=new(96,32) };
        var cancel = new Button { Text="戻る", DialogResult=DialogResult.Cancel, Location=new(399,275), Size=new(96,32) };
        dialog.Controls.AddRange([ok,cancel]); dialog.AcceptButton=ok; dialog.CancelButton=cancel;
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        (int second,int first) = uma.SelectedIndex switch { 1=>(5,10),2=>(10,20),3=>(10,30),_=>(0,0) };
        matchRules=new(extend.Checked,agari.Checked,returns.SelectedIndex == 1 ? 30000 : 25000,second,first);
        Redraw();
    }

    static string EndName(MatchEndReason? reason) => reason switch
    {
        MatchEndReason.Bankruptcy=>"トビ終了", MatchEndReason.AgariYame=>"アガリやめ",
        MatchEndReason.ExtensionTarget=>"延長戦・30,000点到達", MatchEndReason.ExtensionLimit=>"延長最終局終了",
        _=>"規定局終了"
    };

    void FinalResults(Graphics g, Session s, Standing[] standings)
    {
        var game=s.Game;
        Say(g,new(26,457,1068,34),$"最終成績　{EndName(game.EndReason)}　／　最終局：{game.Result}",22,Gold,true);
        for (int i=0; i<standings.Length; i++)
        {
            var result=standings[i]; int x=24+i*270;
            Fill(g,new(x,497,260,119),PanelInk);
            Say(g,new(x+10,500,240,28),$"{result.Rank}位　{s.PlayerName(result.PlayerIndex)}",18,Paper,true);
            Say(g,new(x+10,530,240,31),$"{result.Points:N0}点　{result.Total:+0.0;-0.0;0.0} pt",21,i==0 ? Gold : Mint,true);
            Say(g,new(x+10,565,240,23),$"素点 {result.Base:+0.0;-0.0;0.0}　ウマ {result.Uma:+0;-0;0}",15,Muted);
            Say(g,new(x+10,588,240,23),$"オカ {result.Oka:+0;-0;0}",15,Muted);
        }
        Say(g,new(28,626,475,52),notice,17,Muted);
        ButtonAt(g,new(643,626,202,52),"卓の設定へ",ResetGame);
        ButtonAt(g,new(865,626,223,52),"再戦",async () => { session=null; Redraw(); await Retire(s); if (!closing) StartGame(); },true);
    }
}
