using System.Data;
using MySqlConnector;

namespace Exam.Core;

public sealed record TableInfo(string Name, string Title)
{
    public override string ToString() => Title;
}

public sealed record FieldInfo(string Name, string Type, bool Nullable, bool Key, bool Auto, int? Length, string? Reference);

public sealed class TableService(Database database)
{
    public static readonly TableInfo[] Tables = [
        new("partners","Контрагенты"), new("partner_types","Типы контрагентов"),
        new("items","Номенклатура"), new("units","Единицы измерения"), new("item_codes","Коды номенклатуры"),
        new("specifications","Спецификации"), new("specification_lines","Состав спецификаций"),
        new("customer_orders","Заказы покупателей"), new("order_lines","Строки заказов"),
        new("departments","Подразделения"), new("production_orders","Заказы на производство"),
        new("production_lines","Строки производства"), new("roles","Роли"), new("users","Пользователи")];

    public static string Label(string field) => field switch {
        "id"=>"ID", "name"=>"Наименование", "inn"=>"ИНН", "address"=>"Адрес", "phone"=>"Телефон",
        "type_id"=>"Тип контрагента", "unit_id"=>"Единица измерения", "kind"=>"Вид", "price"=>"Цена",
        "item_id"=>"Номенклатура", "source"=>"Источник", "code"=>"Код", "product_id"=>"Изделие",
        "manufacturer_id"=>"Изготовитель", "specification_id"=>"Спецификация", "component_id"=>"Компонент",
        "quantity"=>"Количество", "time_norm"=>"Норма времени", "order_date"=>"Дата заказа",
        "customer_id"=>"Заказчик", "executor_id"=>"Исполнитель", "order_id"=>"Заказ", "line_no"=>"Номер строки",
        "sale_price"=>"Цена продажи", "discount"=>"Скидка", "launch_date"=>"Дата запуска",
        "department_id"=>"Подразделение", "production_order_id"=>"Производственный заказ",
        "login"=>"Логин", "display_name"=>"Имя", "role_id"=>"Роль", "failed_attempts"=>"Ошибок подряд",
        "blocked"=>"Заблокирован", "unit_cost"=>"Себестоимость единицы", "total_cost"=>"Себестоимость заказа", _=>field };

    public int RequireAccess(Session actor, string table)
    {
        if (!Tables.Any(t=>t.Name==table)) throw new InvalidOperationException("Таблица недоступна.");
        var current=database.Query("SELECT role_id,blocked FROM users WHERE id=@id",("@id",actor.Id));
        if(current.Rows.Count!=1 || Convert.ToBoolean(current.Rows[0][1])) throw new InvalidOperationException("Доступ прекращён. Войдите повторно.");
        int role=Convert.ToInt32(current.Rows[0][0]);
        if(table=="users" && role!=1) throw new InvalidOperationException("Таблица пользователей доступна только администратору.");
        return role;
    }

    public FieldInfo[] Fields(Session actor,string table)
    {
        RequireAccess(actor,table);
        var data=database.Query("""
            SELECT c.COLUMN_NAME,c.DATA_TYPE,c.IS_NULLABLE,c.COLUMN_KEY,c.EXTRA,c.CHARACTER_MAXIMUM_LENGTH,k.REFERENCED_TABLE_NAME
            FROM information_schema.COLUMNS c
            LEFT JOIN information_schema.KEY_COLUMN_USAGE k ON k.TABLE_SCHEMA=c.TABLE_SCHEMA AND k.TABLE_NAME=c.TABLE_NAME
              AND k.COLUMN_NAME=c.COLUMN_NAME AND k.REFERENCED_TABLE_NAME IS NOT NULL
            WHERE c.TABLE_SCHEMA=DATABASE() AND c.TABLE_NAME=@table ORDER BY c.ORDINAL_POSITION
            """,("@table",table));
        return data.Rows.Cast<DataRow>().Select(r=>new FieldInfo((string)r[0],(string)r[1],(string)r[2]=="YES",(string)r[3]=="PRI",
            r[4].ToString()!.Contains("auto_increment"),r[5] is DBNull?null:Convert.ToInt32(r[5]),r[6] as string)).ToArray();
    }

    public DataTable List(Session actor,string table)
    {
        RequireAccess(actor,table);
        return table=="users" ? new UserService(database).List(actor) : database.Query($"SELECT * FROM `{table}`");
    }

    public DataTable Choices(Session actor,string table)
    {
        var data=List(actor,table);
        var result=new DataTable();result.Columns.Add("Value",data.Columns["id"]!.DataType);result.Columns.Add("Caption",typeof(string));
        foreach(DataRow row in data.Rows)
        {
            string extra=data.Columns.Contains("name")?row["name"].ToString()!:data.Columns.Contains("order_date")?Convert.ToDateTime(row["order_date"]).ToString("dd.MM.yyyy"):"";
            result.Rows.Add(row["id"],$"{row["id"]} — {extra}");
        }
        return result;
    }

    public void Save(Session actor,string table,IReadOnlyDictionary<string,object?> values,IReadOnlyDictionary<string,object?>? key=null)
    {
        var fields=Fields(actor,table);
        if(table=="users") throw new InvalidOperationException("Для пользователей используйте специальную форму.");
        if(values.Keys.Any(k=>!fields.Any(f=>f.Name==k))) throw new InvalidOperationException("Неизвестное поле.");
        var writable=fields.Where(f=>!f.Auto && (key==null || !f.Key)).ToArray();
        foreach(var field in writable)
        {
            if(!values.TryGetValue(field.Name,out var value)) throw new InvalidOperationException($"Заполните поле «{Label(field.Name)}».");
            if(!field.Nullable && value is null or DBNull) throw new InvalidOperationException($"Поле «{Label(field.Name)}» обязательно.");
            if(field.Name is "name" or "id" && value is string required && string.IsNullOrWhiteSpace(required)) throw new InvalidOperationException($"Поле «{Label(field.Name)}» не может быть пустым.");
            if(value is string text && field.Length.HasValue && text.Length>field.Length.Value) throw new InvalidOperationException($"Поле «{Label(field.Name)}»: максимум {field.Length} символов.");
        }
        var parameters=writable.Select((f,i)=>("@v"+i,values[f.Name])).ToList();
        string sql;
        if(key==null)
            sql=$"INSERT INTO `{table}` ({string.Join(",",writable.Select(f=>$"`{f.Name}`"))}) VALUES ({string.Join(",",parameters.Select(p=>p.Item1))})";
        else
        {
            string where=KeyWhere(fields,key,parameters);
            sql=$"UPDATE `{table}` SET {string.Join(",",writable.Select((f,i)=>$"`{f.Name}`=@v{i}"))} WHERE {where}";
        }
        Execute(sql,parameters.ToArray());
    }

    public void Delete(Session actor,string table,IReadOnlyDictionary<string,object?> key)
    {
        var fields=Fields(actor,table);
        if(table=="users" && Convert.ToInt32(key["id"])==actor.Id) throw new InvalidOperationException("Нельзя удалить собственную учётную запись.");
        var parameters=new List<(string,object?)>();
        var where=KeyWhere(fields,key,parameters);
        Execute($"DELETE FROM `{table}` WHERE {where}",parameters.ToArray());
    }

    static string KeyWhere(FieldInfo[] fields,IReadOnlyDictionary<string,object?> key,List<(string,object?)> parameters)
    {
        var keys=fields.Where(f=>f.Key).ToArray();
        if(keys.Length==0 || keys.Any(f=>!key.ContainsKey(f.Name))) throw new InvalidOperationException("Не задан ключ записи.");
        foreach(var field in keys) parameters.Add(("@k_"+field.Name,key[field.Name]));
        return string.Join(" AND ",keys.Select(f=>$"`{f.Name}`=@k_{f.Name}"));
    }

    void Execute(string sql,params (string,object?)[] parameters)
    {
        try { database.Execute(sql,parameters); }
        catch(MySqlException e) when(e.Number==1062) { throw new InvalidOperationException("Запись с таким ключом или наименованием уже существует."); }
        catch(MySqlException e) when(e.Number==1451) { throw new InvalidOperationException("Запись используется в других таблицах. Сначала измените или удалите связанные записи."); }
        catch(MySqlException e) when(e.Number==1452) { throw new InvalidOperationException("Связанная запись не найдена. Обновите список и выберите существующее значение."); }
        catch(MySqlException e) when(e.Number is 3819 or 1048 or 1264 or 1406) { throw new InvalidOperationException("Проверьте обязательные поля, допустимые значения, длину и диапазон чисел."); }
    }
}
