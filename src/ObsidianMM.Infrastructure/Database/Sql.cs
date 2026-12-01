using System.Globalization;
using Microsoft.Data.Sqlite;

namespace ObsidianMM.Infrastructure.Database;

/// <summary>
/// Small helpers shared by the SQLite stores: parameterised commands, scalars and the timestamp format. Parameters are
/// always bound, never formatted into SQL. A <c>null</c> value is stored as SQL NULL.
/// </summary>
internal static class Sql
{
    public static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? tx, string sql, params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = tx;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }

    /// <summary>Runs a statement and returns the number of rows changed.</summary>
    public static int Execute(SqliteConnection connection, SqliteTransaction? tx, string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(connection, tx, sql, parameters);
        return command.ExecuteNonQuery();
    }

    /// <summary>The first column of the first row, or <c>null</c> when there is no row or the value is SQL NULL.</summary>
    public static object? Scalar(SqliteConnection connection, SqliteTransaction? tx, string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(connection, tx, sql, parameters);
        var result = command.ExecuteScalar();
        return result is DBNull ? null : result;
    }

    public static long Id(object? value) => Convert.ToInt64(value, CultureInfo.InvariantCulture);

    /// <summary>The single timestamp format used in every table: round-trip ISO 8601 (UTC).</summary>
    public static string Timestamp(DateTimeOffset value) => value.ToString("O", CultureInfo.InvariantCulture);
}
