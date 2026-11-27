using System.Data;
using Exam.Core;

namespace Exam.WinForms;

internal sealed class MainForm : Form
{
    readonly Database database;
    readonly Session session;
    readonly TableService tables;
    readonly UserService users;
    readonly ListBox navigation=new() {Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,ItemHeight=30,IntegralHeight=false};
    readonly DataGridView grid=new() {Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
        SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.DisplayedCells,
        BackgroundColor=Color.White,RowHeadersVisible=false,BorderStyle=BorderStyle.None};
    readonly TextBox search=new() {Width=230,PlaceholderText="Поиск по таблице"};
    readonly Label title=new() {AutoSize=true,Font=new Font("Segoe UI",16,FontStyle.Bold),Margin=new Padding(4,12,4,12)};
    readonly Label count=new() {Dock=DockStyle.Bottom,Height=30,TextAlign=ContentAlignment.MiddleLeft};
    readonly Button add,edit,delete,import;
    readonly ToolTip tips=new();
    DataTable? loaded;
    TableInfo? Selected=>navigation.SelectedItem as TableInfo;

    public MainForm(Database database,Session session)
    {
        this.database=database;this.session=session;tables=new(database);users=new(database);
        Text="Информационная система: Версия 2.0";ClientSize=new Size(1240,740);MinimumSize=new Size(1000,650);StartPosition=FormStartPosition.CenterParent;
        Font=new Font("Segoe UI",10);BackColor=Color.White;
        var layout=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Padding=new Padding(16)};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,255));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,64));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(layout);
        layout.Controls.Add(new Label {Text="Панель",Dock=DockStyle.Fill,Font=new Font("Segoe UI",13,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft},0,0);
        var header=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};
        header.Controls.Add(Ui.Button("Выйти",Close));
        header.Controls.Add(Ui.Button("О программе",()=>Ui.Info("Информационная система\nВерсия 2.0\nУправление производством и заказами.")));
        header.Controls.Add(new Label {Text=$"{session.Name} · {(session.RoleId==1?"Администратор":"Пользователь")}",AutoSize=true,Margin=new Padding(8,13,12,0)});
        layout.Controls.Add(header,1,0);layout.Controls.Add(navigation,0,1);
        var content=new Panel {Dock=DockStyle.Fill,Padding=new Padding(14,0,0,0)};layout.Controls.Add(content,1,1);
        var toolbar=new FlowLayoutPanel {Dock=DockStyle.Top,Height=102,WrapContents=true};
        add=Ui.Button("Добавить",()=>EditRecord(null));edit=Ui.Button("Изменить",()=>EditRecord(CurrentRow()));delete=Ui.Button("Удалить",DeleteRecord);
        var refresh=Ui.Button("Обновить",RefreshTable);import=Ui.Button("Импорт JSON",Import);
        toolbar.Controls.AddRange([search,Ui.Button("Найти",()=>Filter(true)),refresh,add,edit,delete,import]);
        tips.SetToolTip(add,"Добавить запись в выбранную таблицу.");tips.SetToolTip(refresh,"Загрузить актуальные данные и пересчитать стоимость заказов.");
        var top=new Panel {Dock=DockStyle.Top,Height=54};top.Controls.Add(title);
        content.Controls.Add(grid);content.Controls.Add(count);content.Controls.Add(toolbar);content.Controls.Add(top);
        foreach(var table in TableService.Tables.Where(t=>t.Name!="users" || session.RoleId==1)) navigation.Items.Add(table);
        navigation.Items.Add(new TableInfo("order_costs","Себестоимость заказов"));navigation.Items.Add(new TableInfo("specification_costs","Себестоимость изделий"));
        navigation.SelectedIndexChanged+=(_,_)=>Ui.Guard(()=>{search.Clear();RefreshTable();});
        search.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Enter) {Ui.Guard(()=>Filter(true));e.SuppressKeyPress=true;}};
        grid.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0 && edit.Enabled) Ui.Guard(()=>EditRecord(CurrentRow()));};
        navigation.SelectedIndex=0;
        if(Ui.SmokeDirectory!=null) Shown+=(_,_)=>BeginInvoke(()=>Ui.Guard(RunSmoke));
    }
    void RefreshTable()
    {
        if(Selected is not {} table) return;
        title.Text=table.Title;bool view=table.Name.EndsWith("_costs",StringComparison.Ordinal);
        if(view) tables.RequireAccess(session,"items");
        loaded=view?database.Query($"SELECT * FROM `{table.Name}`"):tables.List(session,table.Name);
        add.Enabled=edit.Enabled=delete.Enabled=!view;import.Visible=table.Name=="partners";Filter(false);
    }
    void Filter(bool inform)
    {
        if(loaded==null) return;
        string value=search.Text.Trim();var matching=loaded.Clone();
        foreach(DataRow row in loaded.Rows)
            if(value.Length==0 || row.ItemArray.Any(v=>Convert.ToString(v)?.Contains(value,StringComparison.CurrentCultureIgnoreCase)==true)) matching.ImportRow(row);
        grid.DataSource=matching;
        foreach(DataGridViewColumn column in grid.Columns) column.HeaderText=TableService.Label(column.Name);
        count.Text=$"Записей: {grid.Rows.Count}";
        if(inform && grid.Rows.Count==0) Ui.Info("Ничего не найдено. Измените запрос.");
    }
    DataRow CurrentRow() => (grid.CurrentRow?.DataBoundItem as DataRowView)?.Row ?? throw new InvalidOperationException("Выберите запись в таблице.");
    void EditRecord(DataRow? row)
    {
        if(Selected is not {} table) return;
        using Form editor=table.Name=="users" ? new UserEditor(users,tables,session,row) : new RecordEditor(tables,session,table,row);
        if(editor.ShowDialog(this)==DialogResult.OK) RefreshTable();
    }
    void DeleteRecord()
    {
        var row=CurrentRow();
        if(MessageBox.Show(this,"Удалить выбранную запись?","Подтверждение удаления",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes) return;
        var key=tables.Fields(session,Selected!.Name).Where(f=>f.Key).ToDictionary(f=>f.Name,f=>(object?)row[f.Name]);
        tables.Delete(session,Selected.Name,key);RefreshTable();
    }
    void Import()
    {
        tables.RequireAccess(session,"partners");using var dialog=new OpenFileDialog {Filter="JSON (*.json)|*.json"};
        if(dialog.ShowDialog(this)==DialogResult.OK) {Ui.Info($"Импортировано записей: {CustomerImporter.Import(database,dialog.FileName)}.");RefreshTable();}
    }
    void RunSmoke()
    {
        Ui.Capture(this,"main");Ui.Info("PASS: main title = "+Text);
        foreach(var table in navigation.Items.Cast<TableInfo>().ToArray())
        {
            navigation.SelectedItem=table;
            if(grid.DataSource is not DataTable) throw new InvalidOperationException("Table not loaded: "+table.Name);
            if(!table.Name.EndsWith("_costs",StringComparison.Ordinal))
            {
                using Form editor=table.Name=="users"?new UserEditor(users,tables,session,null):new RecordEditor(tables,session,table,null);
                editor.Show(this);Ui.Capture(editor,"editor-"+table.Name);editor.Close();
                if(grid.Rows.Count>0)
                {
                    using Form existing=table.Name=="users"?new UserEditor(users,tables,session,CurrentRow()):new RecordEditor(tables,session,table,CurrentRow());
                    existing.Show(this);Ui.Capture(existing,"edit-"+table.Name);existing.Close();
                }
            }
        }
        navigation.SelectedIndex=0;Ui.Capture(this,"tables");Ui.Info("PASS: all accessible tables and editors opened");
        if(session.RoleId!=1 && navigation.Items.Cast<TableInfo>().Any(t=>t.Name=="users")) throw new InvalidOperationException("Users table visible to normal user");
        Ui.Info("PASS: role navigation checked");Close();
    }
    protected override void Dispose(bool disposing) {if(disposing) tips.Dispose();base.Dispose(disposing);}
}

internal sealed class UserEditor : Form
{
    public UserEditor(UserService users,TableService tables,Session actor,DataRow? row)
    {
        Text=row==null?"Новый пользователь":"Изменение пользователя";ClientSize=new Size(480,500);StartPosition=FormStartPosition.CenterParent;
        var panel=Ui.Column();Controls.Add(panel);
        var login=Ui.Field(panel,"Логин",row?["login"].ToString()??"");var name=Ui.Field(panel,"Имя",row?["display_name"].ToString()??"");
        var password=Ui.Field(panel,row==null?"Пароль":"Новый пароль (пусто — оставить прежний)","",true);
        panel.Controls.Add(new Label {Text="Роль",AutoSize=true});
        var role=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Width=340,DisplayMember="Caption",ValueMember="Value",DataSource=tables.Choices(actor,"roles")};
        role.SelectedValue=row==null?2:Convert.ToInt32(row["role_id"]);panel.Controls.Add(role);
        var blocked=new CheckBox {Text="Заблокирован",AutoSize=true,Checked=row!=null&&Convert.ToBoolean(row["blocked"])};panel.Controls.Add(blocked);
        panel.Controls.Add(Ui.Button("Сохранить",()=>
        {
            if(role.SelectedValue==null) throw new InvalidOperationException("Выберите роль.");
            users.Save(actor,row==null?null:Convert.ToInt32(row["id"]),login.Text,name.Text,password.Text,Convert.ToInt32(role.SelectedValue),blocked.Checked);
            DialogResult=DialogResult.OK;Close();
        }));
    }
}
