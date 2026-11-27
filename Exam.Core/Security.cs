using System.Security.Cryptography;
using MySqlConnector;

namespace Exam.Core;

public static class Passwords
{
    public static string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 210000, HashAlgorithmName.SHA256, 32);
        return $"210000:{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
    }
    public static bool Verify(string password, string encoded)
    {
        try
        {
            var parts = encoded.Split(':');
            var expected = Convert.FromBase64String(parts[2]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, Convert.FromBase64String(parts[1]),
                int.Parse(parts[0]), HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (Exception e) when (e is FormatException or IndexOutOfRangeException or ArgumentException) { return false; }
    }
}

public sealed record Session(int Id, string Login, string Name, int RoleId);
public sealed record LoginResult(Session? User, string Message);

public sealed class AuthService(Database database)
{
    public const string Invalid = "Вы ввели неверный логин или пароль. Пожалуйста проверьте ещё раз введенные данные";
    public const string Blocked = "Вы заблокированы. Обратитесь к администратору";
    public const string Success = "Вы успешно авторизовались";

    public LoginResult Login(string login, string password, IReadOnlyList<int> puzzle)
    {
        login = login.Trim();
        if (login.Length == 0 || password.Length == 0)
            return new(null, "Заполните обязательные поля «Логин» и «Пароль».");
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
        using var command = Database.Command(connection,
            "SELECT id,login,display_name,role_id,password_hash,failed_attempts,blocked FROM users WHERE login=@login FOR UPDATE",
            transaction, ("@login", login));
        using var reader = command.ExecuteReader();
        if (!reader.Read()) { reader.Close(); transaction.Commit(); return new(null, Invalid); }
        var user = new Session(reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3));
        string hash = reader.GetString(4); int attempts = reader.GetInt32(5); bool blocked = reader.GetBoolean(6);
        reader.Close();
        if (blocked) { transaction.Commit(); return new(null, Blocked); }
        bool puzzleCorrect = puzzle.SequenceEqual(new[] { 1, 2, 3, 4 });
        bool passwordCorrect = Passwords.Verify(password, hash);
        if (!puzzleCorrect || !passwordCorrect)
        {
            attempts = Math.Min(3, attempts + 1);
            using var update = Database.Command(connection,
                "UPDATE users SET failed_attempts=@attempts,blocked=@blocked WHERE id=@id", transaction,
                ("@attempts", attempts), ("@blocked", attempts >= 3), ("@id", user.Id));
            update.ExecuteNonQuery(); transaction.Commit();
            return new(null, attempts >= 3 ? Blocked : !passwordCorrect ? Invalid :
                $"Пазл собран неверно. Поменяйте фрагменты местами. Осталось попыток: {3 - attempts}.");
        }
        using var reset = Database.Command(connection, "UPDATE users SET failed_attempts=0 WHERE id=@id", transaction, ("@id", user.Id));
        reset.ExecuteNonQuery(); transaction.Commit(); return new(user, Success);
    }
}

public sealed class UserService(Database database)
{
    public void RequireAdmin(Session actor)
    {
        var current = database.Query("SELECT role_id,blocked FROM users WHERE id=@id", ("@id", actor.Id));
        if (current.Rows.Count != 1 || Convert.ToInt32(current.Rows[0][0]) != 1 || Convert.ToBoolean(current.Rows[0][1]))
            throw new InvalidOperationException("Действие доступно только незаблокированному администратору.");
    }
    public System.Data.DataTable List(Session actor, string search = "")
    {
        RequireAdmin(actor);
        return database.Query("SELECT id,login,display_name,role_id,failed_attempts,blocked FROM users WHERE LOCATE(@search,login)>0 OR LOCATE(@search,display_name)>0 ORDER BY id", ("@search",search));
    }
    public void Save(Session actor, int? id, string login, string name, string password, int role, bool blocked)
    {
        RequireAdmin(actor); login = login.Trim(); name = name.Trim();
        if (login.Length is 0 or > 80 || name.Length is 0 or > 160 || role < 1 || database.Query("SELECT id FROM roles WHERE id=@id",("@id",role)).Rows.Count==0)
            throw new InvalidOperationException("Укажите логин (до 80 символов), имя (до 160 символов) и роль.");
        if (id == null && string.IsNullOrWhiteSpace(password)) throw new InvalidOperationException("Укажите пароль нового пользователя.");
        if (id == actor.Id && (blocked || role != 1)) throw new InvalidOperationException("Нельзя заблокировать себя или снять у себя роль администратора.");
        try
        {
            if (id == null)
                database.Execute("INSERT INTO users(login,display_name,password_hash,role_id,blocked) VALUES(@login,@name,@hash,@role,@blocked)",
                    ("@login",login),("@name",name),("@hash",Passwords.Hash(password)),("@role",role),("@blocked",blocked));
            else
                database.Execute("UPDATE users SET login=@login,display_name=@name,role_id=@role,blocked=@blocked,failed_attempts=IF(@blocked,failed_attempts,0),password_hash=COALESCE(@hash,password_hash) WHERE id=@id",
                    ("@login",login),("@name",name),("@role",role),("@blocked",blocked),("@hash",password.Length==0?null:Passwords.Hash(password)),("@id",id));
        }
        catch(MySqlException e) when(e.Number==1062) { throw new InvalidOperationException("Пользователь с указанным логином уже существует. Выберите другой логин.",e); }
    }
}
