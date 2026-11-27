using Exam.Core;
using MySqlConnector;

string root = Path.GetFullPath(args.Length>0?args[0]:"Solution");
string connectionString=Environment.GetEnvironmentVariable("EXAM_TEST_CONNECTION")??"Server=127.0.0.1;Port=33307;User ID=root;Password=;";
var builder=new MySqlConnectionStringBuilder(connectionString);
builder.Database="";
var server=new Database(builder.ConnectionString);
string name="exam_test_"+DateTime.UtcNow.ToString("yyyyMMddHHmmss");
server.Execute($"CREATE DATABASE `{name}` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_as_cs");
builder.Database=name;
var db=new Database(builder.ConnectionString);
db.Execute(File.ReadAllText(Path.Combine(root,"Sql/01_schema.sql")));
db.Execute(File.ReadAllText(Path.Combine(root,"Sql/02_seed.sql")));
int passed=0;
void Check(string title,bool condition) { if(!condition) throw new Exception("FAIL: "+title);Console.WriteLine("PASS: "+title);passed++; }
void Reject(string title,Action action)
{
    try { action(); } catch(Exception e) when(e is InvalidOperationException or MySqlException) {Check(title,true);return;}
    Check(title,false);
}
int Count(string sql)=>Convert.ToInt32(db.Query(sql).Rows[0][0]);
Check("JSON import: 6 records",CustomerImporter.Import(db,Path.Combine(root,"Data/customers.json"))==6);
CustomerImporter.Import(db,Path.Combine(root,"Data/customers.json"));
Check("Repeat import has no duplicates",Count("SELECT COUNT(*) FROM partners WHERE id LIKE '000%' ")==6);
Check("Leading zero ID and empty INN preserved",Count("SELECT COUNT(*) FROM partners WHERE id='000000001' AND inn='' AND address='г.Пятигорск'")==1);
Check("Cost with time norms = 14374.28",Convert.ToDecimal(db.Query("SELECT total_cost FROM order_costs WHERE order_id=1").Rows[0][0])==14374.28m);
Check("Standalone task 3 query = view",Convert.ToDecimal(db.Query(File.ReadAllText(Path.Combine(root,"Sql/03_order_cost.sql")),("@order_id",1)).Rows[0][1])==14374.28m);
db.Execute("UPDATE items SET price=NULL WHERE id=2");
Check("Missing price is not silently treated as zero",db.Query("SELECT total_cost FROM order_costs WHERE order_id=1").Rows[0][0] is DBNull);
db.Execute("UPDATE items SET price=3250 WHERE id=2");
Reject("Foreign key enforced",()=>db.Execute("INSERT INTO order_lines VALUES(999,1,1,1,0,0)"));
Reject("Negative quantity rejected",()=>db.Execute("INSERT INTO order_lines VALUES(1,2,1,-1,0,0)"));
db.Execute("INSERT INTO users(login,display_name,password_hash,role_id) VALUES('admin','Admin',@hash,1)",("@hash",Passwords.Hash("Admin123!")));
var auth=new AuthService(db);
var admin=auth.Login("admin","Admin123!",[1,2,3,4]).User!;
Check("Admin positive login",admin!=null);
var users=new UserService(db);
users.Save(admin!,null,"user","User","User123!",2,false);
Check("Hash differs from password",db.Query("SELECT password_hash FROM users WHERE login='user'").Rows[0][0].ToString()!="User123!");
Check("Empty fields rejected",auth.Login("user","",[1,2,3,4]).User==null);
Check("Empty fields do not increment failures",Count("SELECT failed_attempts FROM users WHERE login='user'")==0);
Check("Wrong password message",auth.Login("user","bad",[1,2,3,4]).Message==AuthService.Invalid);
Check("Success resets failures",auth.Login("user","User123!",[1,2,3,4]).User!=null&&Count("SELECT failed_attempts FROM users WHERE login='user'")==0);
Check("Wrong puzzle rejected",auth.Login("user","User123!",[2,1,3,4]).User==null);
auth.Login("user","bad",[1,2,3,4]);
Check("Third mixed failure blocks account",auth.Login("user","bad",[2,1,3,4]).Message==AuthService.Blocked);
Check("Block persists across service instances",new AuthService(db).Login("user","User123!",[1,2,3,4]).Message==AuthService.Blocked);
int userId=Count("SELECT id FROM users WHERE login='user'");
users.Save(admin!,userId,"user","User","",2,false);
var normal=auth.Login("user","User123!",[1,2,3,4]).User!;
Check("Admin unblocks and clears counter",normal!=null&&Count("SELECT failed_attempts FROM users WHERE login='user'")==0);
Reject("Normal user cannot administer",()=>users.Save(normal!,null,"intruder","Intruder","pw",1,false));
Reject("Duplicate login rejected",()=>users.Save(admin!,null,"user","Duplicate","pw",2,false));
Reject("Admin self-block forbidden",()=>users.Save(admin!,admin!.Id,"admin","Admin","",1,true));
users.Save(admin!,userId,"renamed","New name","NewPassword!",2,false);
Check("Edited credentials work",auth.Login("renamed","NewPassword!",[1,2,3,4]).User!=null);
Check("Old login does not work",auth.Login("user","User123!",[1,2,3,4]).User==null);
Check("SQL injection login rejected",auth.Login("' OR 1=1 --","x",[1,2,3,4]).User==null);
Check("Search no-results",users.List(admin!,"nothing-found").Rows.Count==0);
var tables=new TableService(db);
Reject("User cannot read users table",()=>tables.List(normal!,"users"));
Reject("User cannot delete another user",()=>tables.Delete(normal!,"users",new Dictionary<string,object?>{{"id",admin!.Id}}));
Reject("Unknown table name rejected",()=>tables.List(admin!,"users; DROP TABLE users"));
Reject("Generic user editor prohibited",()=>tables.Save(admin!,"users",new Dictionary<string,object?>()));
Reject("Self deletion prohibited",()=>tables.Delete(admin!,"users",new Dictionary<string,object?>{{"id",admin!.Id}}));
Dictionary<string,object?> D(params (string,object?)[] entries)=>entries.ToDictionary(p=>p.Item1,p=>p.Item2);
foreach(var actor in new[]{normal!,admin!})
{
    int n=actor.RoleId==1?800:700;
    var fixtures=new (string Table,Dictionary<string,object?> Values,string Change,object Value)[] {
        ("partner_types",D(("id",n),("name","Тип "+n)),"name","Тип изменён "+n),
        ("units",D(("id",n),("name","Единица "+n)),"name","Единица изменена "+n),
        ("departments",D(("id",n),("name","Отдел "+n)),"name","Отдел изменён "+n),
        ("roles",D(("id",n),("name","Роль "+n)),"name","Роль изменена "+n),
        ("partners",D(("id","test"+n),("name","Контрагент "+n),("inn",""),("address",""),("phone",""),("type_id",n)),"name","Контрагент изменён "+n),
        ("items",D(("id",n),("name","Изделие "+n),("kind","product"),("unit_id",n),("price",12m)),"price",15m),
        ("specifications",D(("id",n),("product_id",n),("manufacturer_id","test"+n),("name","Спецификация "+n)),"name","Спецификация изменена "+n),
        ("specification_lines",D(("specification_id",n),("component_id",2),("quantity",1m),("time_norm",1m)),"quantity",2m),
        ("customer_orders",D(("id",n),("order_date",new DateTime(2026,11,27)),("customer_id","test"+n),("executor_id","test"+n)),"order_date",new DateTime(2026,11,28)),
        ("order_lines",D(("order_id",n),("line_no",1),("specification_id",n),("quantity",1m),("sale_price",30m),("discount",0m)),"quantity",2m),
        ("production_orders",D(("id",n),("order_date",new DateTime(2026,11,27)),("launch_date",new DateTime(2026,11,27)),("department_id",n)),"launch_date",new DateTime(2026,11,28)),
        ("production_lines",D(("production_order_id",n),("line_no",1),("specification_id",n),("quantity",1m)),"quantity",2m),
        ("item_codes",D(("item_id",n),("source","Тест "+n),("code","Код")),"item_id",2)
    };
    foreach(var fixture in fixtures)
    {
        tables.Save(actor,fixture.Table,fixture.Values);
        var fields=tables.Fields(actor,fixture.Table);
        var key=fields.Where(f=>f.Key).ToDictionary(f=>f.Name,f=>fixture.Values[f.Name]);
        bool Matches(System.Data.DataRow r)=>key.All(k=>Convert.ToString(r[k.Key])==Convert.ToString(k.Value));
        Check($"Role {actor.RoleId}: insert {fixture.Table}",tables.List(actor,fixture.Table).Rows.Cast<System.Data.DataRow>().Any(Matches));
        fixture.Values[fixture.Change]=fixture.Value;tables.Save(actor,fixture.Table,fixture.Values,key);
        var found=tables.List(actor,fixture.Table).Rows.Cast<System.Data.DataRow>().Single(Matches);
        Check($"Role {actor.RoleId}: update {fixture.Table}",Convert.ToString(found[fixture.Change])==Convert.ToString(fixture.Value) || (found[fixture.Change] is decimal a && Convert.ToDecimal(fixture.Value)==a));
    }
    foreach(var fixture in fixtures.Reverse())
    {
        var key=tables.Fields(actor,fixture.Table).Where(f=>f.Key).ToDictionary(f=>f.Name,f=>fixture.Values[f.Name]);
        tables.Delete(actor,fixture.Table,key);
        Check($"Role {actor.RoleId}: delete {fixture.Table}",!tables.List(actor,fixture.Table).Rows.Cast<System.Data.DataRow>().Any(r=>key.All(k=>Convert.ToString(r[k.Key])==Convert.ToString(k.Value))));
    }
}
Reject("Referenced record deletion explained",()=>tables.Delete(normal!,"units",D(("id",1))));
users.Save(admin!,null,"delete-me","Temporary","Password!",2,false);
int deleteId=Count("SELECT id FROM users WHERE login='delete-me'");
tables.Delete(admin!,"users",D(("id",deleteId)));
Check("Admin deletes another user",Count("SELECT COUNT(*) FROM users WHERE login='delete-me'")==0);
db.Execute("UPDATE users SET blocked=1 WHERE id=@id",("@id",normal!.Id));
Reject("Blocked session cannot edit tables",()=>tables.Save(normal!,"units",D(("id",900),("name","Forbidden"))));
users.Save(admin!,normal!.Id,"user","Пользователь","User123!",2,false);
server.Execute($"CREATE DATABASE `{name}_install` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_as_cs");
var installBuilder=new MySqlConnectionStringBuilder(builder.ConnectionString) { Database=name+"_install" };
var installed=new Database(installBuilder.ConnectionString);
installed.Execute(File.ReadAllText(Path.Combine(root,"Database.sql")));
Check("Standalone Database.sql imports all customers",Convert.ToInt32(installed.Query("SELECT COUNT(*) FROM partners WHERE id LIKE '000%'").Rows[0][0])==6);
Check("Standalone Database.sql admin login",new AuthService(installed).Login("admin","Admin123!",[1,2,3,4]).User?.RoleId==1);
Check("Standalone Database.sql user login",new AuthService(installed).Login("user","User123!",[1,2,3,4]).User?.RoleId==2);
Console.WriteLine($"RESULT: {passed} passed; database={name}");
