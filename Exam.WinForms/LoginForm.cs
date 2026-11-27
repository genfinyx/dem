using Exam.Core;

namespace Exam.WinForms;

internal sealed class LoginForm : Form
{
    readonly Database database;
    readonly TextBox login;
    readonly TextBox password;
    readonly int[] order = [1,2,3,4];
    readonly Button[] tiles = new Button[4];
    readonly List<Image> images = [];
    readonly ToolTip tip=new();
    int selected=-1;
    LoginResult? lastResult;

    public LoginForm(Database database)
    {
        this.database=database; Text="Авторизация"; ClientSize=new Size(760,650); StartPosition=FormStartPosition.CenterParent;
        var panel=Ui.Column(); Controls.Add(panel);
        login=Ui.Field(panel,"Логин"); password=Ui.Field(panel,"Пароль","",true);
        panel.Controls.Add(new Label {Text="Соберите изображение: нажмите два фрагмента, чтобы поменять их местами.",AutoSize=true});
        var pictures=new FlowLayoutPanel { Width=700,Height=330,WrapContents=false };
        var puzzle=new TableLayoutPanel {Width=320,Height=320,ColumnCount=2,RowCount=2,Margin=new Padding(0)};
        var reference=new TableLayoutPanel {Width=240,Height=240,ColumnCount=2,RowCount=2,Margin=new Padding(25,25,0,0)};
        for(int i=0;i<2;i++) { puzzle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));puzzle.RowStyles.Add(new RowStyle(SizeType.Percent,50)); reference.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50)); reference.RowStyles.Add(new RowStyle(SizeType.Percent,50)); }
        for(int i=0;i<4;i++)
        {
            using var original=Image.FromFile(Path.Combine(AppContext.BaseDirectory,"Assets",$"{i+1}.png"));
            images.Add(new Bitmap(original, new Size(156,156)));
            int position=i;
            tiles[i]=new Button {Dock=DockStyle.Fill,Margin=new Padding(1),BackgroundImageLayout=ImageLayout.Zoom,BackColor=Color.White,FlatStyle=FlatStyle.Flat};
            tiles[i].Click+=(_,_)=>Swap(position); puzzle.Controls.Add(tiles[i],i%2,i/2);
            reference.Controls.Add(new PictureBox {Image=images[i],SizeMode=PictureBoxSizeMode.Zoom,Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=Color.White},i%2,i/2);
        }
        pictures.Controls.Add(puzzle); pictures.Controls.Add(reference); panel.Controls.Add(pictures);
        panel.Controls.Add(new Label{Text="Слева — ваш пазл. Справа — образец.",AutoSize=true});
        Shuffle();
        var enter=Ui.Button("Войти",EnterAccount); tip.SetToolTip(enter,"Проверьте логин, пароль и пазл. Три ошибочные попытки блокируют учётную запись.");
        panel.Controls.Add(enter); AcceptButton=enter;
    }
    void Swap(int index)
    {
        if(selected<0) selected=index;
        else { (order[selected],order[index])=(order[index],order[selected]);selected=-1; }
        RefreshTiles();
    }
    void RefreshTiles()
    {
        for(int i=0;i<4;i++) { tiles[i].BackgroundImage=images[order[i]-1];tiles[i].FlatAppearance.BorderColor=i==selected?Color.OrangeRed:Color.Gray;tiles[i].FlatAppearance.BorderSize=i==selected?4:1; }
    }
    void Shuffle()
    {
        do { Random.Shared.Shuffle(order); } while(order.SequenceEqual(new[]{1,2,3,4}));
        selected=-1; RefreshTiles();
    }
    void EnterAccount()
    {
        var result=new AuthService(database).Login(login.Text,password.Text,order);
        lastResult=result;
        if(result.User==null) { if(Ui.SmokeDirectory!=null) Ui.Info("REJECTED: "+result.Message); else MessageBox.Show(result.Message,"Ошибка авторизации",MessageBoxButtons.OK,MessageBoxIcon.Warning);return; }
        Ui.Info(result.Message); Hide();
        try {using var main=new MainForm(database,result.User);main.ShowDialog();}
        finally {password.Clear();Shuffle();Show();}
    }
    internal void RunSmoke()
    {
        BeginInvoke(()=>Ui.Guard(()=>
        {
            login.Text=Environment.GetEnvironmentVariable("EXAM_SMOKE_LOGIN")??"admin";
            password.Text=Environment.GetEnvironmentVariable("EXAM_SMOKE_PASSWORD")??"Admin123!";
            for(int i=0;i<4;i++)
            {
                if(order[i]==i+1) continue;
                int other=Array.IndexOf(order,i+1);tiles[i].PerformClick();tiles[other].PerformClick();
            }
            if(!order.SequenceEqual(new[]{1,2,3,4})) throw new InvalidOperationException("Puzzle control test failed");
            if(string.IsNullOrWhiteSpace(tip.GetToolTip((Control)AcceptButton!))) throw new InvalidOperationException("Tooltip is missing");
            RefreshTiles();Ui.Capture(this,"login");
            string correctPassword=password.Text;password.Text="WrongPassword!";
            ((Button)AcceptButton!).PerformClick();password.Text=correctPassword;
            if(lastResult?.User!=null || lastResult?.Message!=AuthService.Invalid) throw new InvalidOperationException("Negative login failed");
            Ui.Info("PASS: negative login through WinForms button completed");
            ((Button)AcceptButton!).PerformClick();
            if(lastResult?.User==null) throw new InvalidOperationException("Positive login failed");
            Ui.Info("PASS: positive login through WinForms button completed without exception");
            Close();
        }));
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing) {tip.Dispose();foreach(var image in images) image.Dispose();} base.Dispose(disposing);
    }
}
