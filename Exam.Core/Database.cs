using System.Data;
using MySqlConnector;

namespace Exam.Core;

public sealed class Database(string connectionString)
{
    public MySqlConnection Open()
    {
        var connection = new MySqlConnection(connectionString);
        connection.Open();
        return connection;
    }

    public static MySqlCommand Command(MySqlConnection connection, string sql,
        MySqlTransaction? transaction = null, params (string, object?)[] parameters)
    {
        var command = new MySqlCommand(sql, connection, transaction);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    public DataTable Query(string sql, params (string, object?)[] parameters)
    {
        using var connection = Open();
        using var command = Command(connection, sql, null, parameters);
        using var reader = command.ExecuteReader();
        var result = new DataTable(); result.Load(reader); return result;
    }

    public void Execute(string sql, params (string, object?)[] parameters)
    {
        using var connection = Open();
        using var command = Command(connection, sql, null, parameters); command.ExecuteNonQuery();
    }
}
