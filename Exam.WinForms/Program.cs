using Exam.Core;
using MySqlConnector;

namespace Exam.WinForms;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.ThreadException += (_, e) => Ui.Error(e.Exception);
        if(args.Contains("--ui-smoke"))
        {
            Ui.SmokeDirectory=Environment.GetEnvironmentVariable("EXAM_SMOKE_OUTPUT")??Path.Combine(AppContext.BaseDirectory,"smoke");
            Directory.CreateDirectory(Ui.SmokeDirectory);
            var db=new Database(Environment.GetEnvironmentVariable("EXAM_SMOKE_CONNECTION")??throw new InvalidOperationException("EXAM_SMOKE_CONNECTION is required"));
            using var form=new LoginForm(db);
            form.Shown+=(_,_)=>form.RunSmoke();
            Application.Run(form);
            return;
        }
        Application.Run(new ConnectionForm());
    }
}

internal static class Ui
{
    public static string? SmokeDirectory {get;set;}
    public static void Capture(Form form,string name)
    {
        if(SmokeDirectory==null) return;
        using var bitmap=new Bitmap(form.Width,form.Height);form.DrawToBitmap(bitmap,new Rectangle(0,0,form.Width,form.Height));
        bitmap.Save(Path.Combine(SmokeDirectory,name+".png"));
    }
    public static void Error(Exception exception)
    {
        if(SmokeDirectory!=null) {File.WriteAllText(Path.Combine(SmokeDirectory,"FAILED.txt"),exception.ToString());Application.Exit();return;}
        MessageBox.Show(
        exception is MySqlException ? "Не удалось выполнить действие в MySQL. Проверьте подключение и наличие базы.\n" + exception.Message : exception.Message,
        "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
    public static void Info(string text)
    {
        if(SmokeDirectory!=null) {File.AppendAllText(Path.Combine(SmokeDirectory,"ui.log"),text+Environment.NewLine);return;}
        MessageBox.Show(text, "Информация", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
    public static void Guard(Action action) { try { action(); } catch(Exception e) { Error(e); } }
    public static Button Button(string text, Action action)
    {
        var button = new Button { Text = text, AutoSize = true, MinimumSize = new Size(120,34), Margin = new Padding(4) };
        button.Click += (_, _) => Guard(action); return button;
    }
    public static FlowLayoutPanel Column() => new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(20) };
    public static TextBox Field(FlowLayoutPanel panel, string caption, string value = "", bool password = false)
    {
        panel.Controls.Add(new Label { Text=caption,AutoSize=true,Margin=new Padding(4,8,4,2) });
        var field = new TextBox { Text=value, Width=340, UseSystemPasswordChar=password }; panel.Controls.Add(field); return field;
    }
}

internal sealed class ConnectionForm : Form
{
    public ConnectionForm()
    {
        Text = "Подключение к базе данных"; ClientSize=new Size(480,490); StartPosition=FormStartPosition.CenterScreen;
        var panel=Ui.Column(); Controls.Add(panel);
        var host=Ui.Field(panel,"Сервер MySQL","127.0.0.1");
        var port=Ui.Field(panel,"Порт",Environment.GetEnvironmentVariable("EXAM_DB_PORT")??"3306");
        var databaseName=Ui.Field(panel,"База данных","exam_training");
        var login=Ui.Field(panel,"Пользователь MySQL","root");
        var password=Ui.Field(panel,"Пароль MySQL","",true);
        Database Connect()
        {
            var builder=new MySqlConnectionStringBuilder { Server=host.Text.Trim(), Port=uint.Parse(port.Text),
                Database=databaseName.Text.Trim(), UserID=login.Text.Trim(), Password=password.Text,
                ConnectionTimeout=5, DefaultCommandTimeout=15 };
            return new Database(builder.ConnectionString);
        }
        panel.Controls.Add(Ui.Button("Подключиться",()=>
        {
            var db=Connect(); db.Query("SELECT id FROM users LIMIT 1");
            Hide(); try {using var form=new LoginForm(db); form.ShowDialog();} finally {Show();}
        }));
    }
}
