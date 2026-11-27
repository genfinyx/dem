using System.Data;
using Exam.Core;

namespace Exam.WinForms;

internal sealed class RecordEditor : Form
{
    readonly Dictionary<string,Func<object?>> readers=[];
    public RecordEditor(TableService service,Session actor,TableInfo table,DataRow? row)
    {
        Text=$"{table.Title} — {(row==null?"добавление":"изменение")}";
        ClientSize=new Size(540,650);MinimumSize=new Size(480,480);StartPosition=FormStartPosition.CenterParent;
        var fields=service.Fields(actor,table.Name);var panel=Ui.Column();Controls.Add(panel);
        foreach(var field in fields.Where(f=>!f.Auto))
        {
            object? current=row?[field.Name];if(current is DBNull) current=null;
            panel.Controls.Add(new Label {Text=TableService.Label(field.Name)+(field.Key?" (ключ)":""),AutoSize=true,Margin=new Padding(4,8,4,2)});
            Control input;Func<object?> read;
            if(field.Reference!=null)
            {
                var combo=new ComboBox {Width=440,DropDownStyle=ComboBoxStyle.DropDownList,DisplayMember="Caption",ValueMember="Value",DataSource=service.Choices(actor,field.Reference)};
                if(current!=null) combo.SelectedValue=current;else combo.SelectedIndex=-1;
                input=combo;read=()=>combo.SelectedValue??throw new InvalidOperationException($"Выберите значение «{TableService.Label(field.Name)}».");
            }
            else if(field.Name=="kind")
            {
                var combo=new ComboBox {Width=440,DropDownStyle=ComboBoxStyle.DropDownList};combo.Items.AddRange(["Изделие","Материал","Операция"]);
                string[] kinds=["product","material","operation"];combo.SelectedIndex=current==null?0:Array.IndexOf(kinds,current.ToString());
                input=combo;read=()=>kinds[combo.SelectedIndex];
            }
            else if(field.Type=="date")
            {
                var date=new DateTimePicker {Width=440,Format=DateTimePickerFormat.Short,Value=current==null?DateTime.Today:Convert.ToDateTime(current)};input=date;read=()=>date.Value.Date;
            }
            else if(field.Type is "int" or "decimal")
            {
                int scale=field.Type=="int"?0:field.Name is "sale_price" or "discount"?2:field.Name=="price"?4:6;
                decimal maximum=field.Type=="int"?int.MaxValue:scale==2?999999999999.99m:scale==4?9999999999.9999m:99999999.999999m;
                var number=new NumericUpDown {Width=440,DecimalPlaces=scale,Maximum=maximum,Minimum=field.Name is "quantity" or "time_norm"?0.000001m:0,ThousandsSeparator=true};
                if(current!=null) number.Value=Convert.ToDecimal(current);else if(field.Name is "quantity" or "time_norm" or "line_no") number.Value=1;
                input=number;read=()=>number.Value;
            }
            else
            {
                var text=new TextBox {Width=440,Text=Convert.ToString(current)??"",MaxLength=field.Length??32767};input=text;read=()=>text.Text;
            }
            input.Enabled=row==null||!field.Key;panel.Controls.Add(input);
            if(field.Nullable)
            {
                var empty=new CheckBox {Text="Не задано",AutoSize=true,Checked=current==null};
                empty.CheckedChanged+=(_,_)=>input.Enabled=!empty.Checked&&(row==null||!field.Key);input.Enabled=!empty.Checked;panel.Controls.Add(empty);
                var original=read;read=()=>empty.Checked?null:original();
            }
            readers[field.Name]=read;
        }
        panel.Controls.Add(Ui.Button("Сохранить",()=>
        {
            var values=readers.ToDictionary(p=>p.Key,p=>p.Value());
            var key=row==null?null:fields.Where(f=>f.Key).ToDictionary(f=>f.Name,f=>(object?)row[f.Name]);
            service.Save(actor,table.Name,values,key);DialogResult=DialogResult.OK;Close();
        }));
        panel.Controls.Add(Ui.Button("Отмена",Close));
    }
}
