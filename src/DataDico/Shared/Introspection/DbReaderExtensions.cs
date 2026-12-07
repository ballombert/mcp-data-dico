using System.Data.Common;

namespace DataDico.Shared.Introspection;

internal static class DbReaderExtensions
{
    public static string Str(this DbDataReader r, int i) => Convert.ToString(r.GetValue(i))!;
    public static string? NStr(this DbDataReader r, int i) => r.IsDBNull(i) ? null : Convert.ToString(r.GetValue(i));
    public static long? NLong(this DbDataReader r, int i) => r.IsDBNull(i) ? null : Convert.ToInt64(r.GetValue(i));
    public static int? NInt(this DbDataReader r, int i) => r.IsDBNull(i) ? null : Convert.ToInt32(r.GetValue(i));
    public static int Int(this DbDataReader r, int i) => Convert.ToInt32(r.GetValue(i));
    public static bool Bool(this DbDataReader r, int i) => !r.IsDBNull(i) && Convert.ToBoolean(r.GetValue(i));

    public static string InClause(this DbCommand cmd, IReadOnlyList<string> values)
    {
        var names = new List<string>();
        for (var i = 0; i < values.Count; i++)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = $"@s{i}";
            p.Value = values[i];
            cmd.Parameters.Add(p);
            names.Add(p.ParameterName);
        }
        return string.Join(", ", names);
    }

    public static async Task<List<T>> ReadAllAsync<T>(this DbCommand cmd, Func<DbDataReader, T> map, CancellationToken ct)
    {
        var list = new List<T>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) list.Add(map(reader));
        return list;
    }
}
