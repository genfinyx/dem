using System.Text.Json;

namespace Exam.Core;

public static class CustomerImporter
{
    public static int Import(Database database, string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        using var connection = database.Open(); using var transaction = connection.BeginTransaction();
        int count = 0;
        foreach (var customer in document.RootElement.EnumerateArray())
        {
            string Read(string key) => customer.GetProperty(key).GetString() ?? "";
            int type = Read("type") switch { "Поставщик" => 1, "Покупатель" => 2, _ => throw new InvalidDataException("Неизвестный тип контрагента.") };
            using var command = Database.Command(connection,
                "INSERT INTO partners(id,name,inn,address,phone,type_id) VALUES(@id,@name,@inn,@address,@phone,@type) ON DUPLICATE KEY UPDATE name=@name,inn=@inn,address=@address,phone=@phone,type_id=@type",
                transaction,("@id",Read("id")),("@name",Read("name")),("@inn",Read("inn")),("@address",Read("addres")),("@phone",Read("phone")),("@type",type));
            command.ExecuteNonQuery(); count++;
        }
        transaction.Commit(); return count;
    }
}
