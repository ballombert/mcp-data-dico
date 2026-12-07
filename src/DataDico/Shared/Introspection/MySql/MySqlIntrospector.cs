using System.Data.Common;
using DataDico.Shared.Contract;
using MySqlConnector;

namespace DataDico.Shared.Introspection.MySql;

public sealed class MySqlIntrospector : IntrospectorBase
{
    private static readonly string[] SystemSchemas = ["mysql", "information_schema", "performance_schema", "sys"];

    protected override DbConnection CreateConnection(ConnectionSettings s) => new MySqlConnection(new MySqlConnectionStringBuilder
    {
        Server = s.Host,
        Port = (uint)(s.Port ?? 3306),
        Database = s.Database ?? "",
        UserID = s.Username,
        Password = s.Password,
        SslMode = !s.Encrypt ? MySqlSslMode.Preferred : s.TrustServerCertificate ? MySqlSslMode.Required : MySqlSslMode.VerifyFull,
        ConnectionTimeout = (uint)s.ConnectTimeout.TotalSeconds,
        DefaultCommandTimeout = (uint)s.CommandTimeout.TotalSeconds,
        PersistSecurityInfo = false,
        Pooling = false,
        ApplicationName = "DataDico",
    }.ConnectionString);

    protected override async Task<string> ReadServerVersionAsync(DbConnection conn, CancellationToken ct)
    {
        await using var cmd = Command(conn, "SELECT VERSION()");
        return Convert.ToString(await cmd.ExecuteScalarAsync(ct))!;
    }

    protected override async Task<IReadOnlyList<SchemaInfo>> ReadSchemasAsync(DbConnection conn, CancellationToken ct)
    {
        await using var cmd = Command(conn, """
            SELECT SCHEMA_NAME FROM information_schema.SCHEMATA
            WHERE SCHEMA_NAME NOT IN ('mysql', 'information_schema', 'performance_schema', 'sys')
            ORDER BY SCHEMA_NAME
            """);
        var names = await cmd.ReadAllAsync(r => r.Str(0), ct);
        var proof = await ReadSelectGrantsAsync(conn, ct);
        return names.Select(n => new SchemaInfo(n, proof.Global || proof.Schemas.Contains(n))).ToList();
    }

    private sealed record GrantProof(bool Global, HashSet<string> Schemas);

    private static async Task<GrantProof> ReadSelectGrantsAsync(DbConnection conn, CancellationToken ct)
    {
        await using var who = Command(conn, "SELECT CURRENT_USER(), @@partial_revokes");
        string current; bool literalGrants;
        await using (var r = await who.ExecuteReaderAsync(ct))
        {
            await r.ReadAsync(ct);
            current = r.Str(0);
            literalGrants = r.Bool(1);
        }
        var at = current.LastIndexOf('@');
        var grantee = $"'{current[..at]}'@'{current[(at + 1)..]}'";

        await using var global = Command(conn,
            "SELECT COUNT(*) FROM information_schema.USER_PRIVILEGES WHERE GRANTEE = @g AND PRIVILEGE_TYPE = 'SELECT'");
        global.Parameters.Add(new MySqlParameter("@g", grantee));
        var hasGlobal = Convert.ToInt64(await global.ExecuteScalarAsync(ct)) > 0;

        await using var schema = Command(conn,
            "SELECT TABLE_SCHEMA FROM information_schema.SCHEMA_PRIVILEGES WHERE GRANTEE = @g AND PRIVILEGE_TYPE = 'SELECT'");
        schema.Parameters.Add(new MySqlParameter("@g", grantee));
        var patterns = await schema.ReadAllAsync(r => r.Str(0), ct);
        var exact = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in patterns)
            if (TryLiteralSchema(p, literalGrants, out var name)) exact.Add(name);
        return new GrantProof(hasGlobal, exact);
    }

    /// <summary>Un motif avec joker non echappe ne prouve pas la completude (sauf partial_revokes actif : jokers litteraux).</summary>
    internal static bool TryLiteralSchema(string pattern, bool wildcardsAreLiteral, out string name)
    {
        var sb = new System.Text.StringBuilder();
        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            if (c == '\\' && i + 1 < pattern.Length && pattern[i + 1] is '_' or '%')
            {
                sb.Append(pattern[++i]);
                continue;
            }
            if (c is '_' or '%' && !wildcardsAreLiteral)
            {
                name = "";
                return false;
            }
            sb.Append(c);
        }
        name = sb.ToString();
        return true;
    }

    protected override async Task<List<ObjectRow>> ReadObjectsAsync(DbConnection conn, IReadOnlyList<string> schemas, CancellationToken ct)
    {
        await using var cmd = Command(conn, "");
        cmd.CommandText = $"""
            SELECT TABLE_SCHEMA, TABLE_NAME, TABLE_TYPE, TABLE_COMMENT FROM information_schema.TABLES
            WHERE TABLE_SCHEMA IN ({cmd.InClause(schemas)}) AND TABLE_TYPE IN ('BASE TABLE', 'VIEW')
            """;
        return await cmd.ReadAllAsync(r =>
        {
            var kind = r.Str(2) == "VIEW" ? ObjectKinds.View : ObjectKinds.Table;
            var comment = r.NStr(3);
            if (kind == ObjectKinds.View && comment == "VIEW") comment = null;
            return new ObjectRow(r.Str(0), r.Str(1), kind, comment);
        }, ct);
    }

    protected override async Task<List<ColumnRow>> ReadColumnsAsync(DbConnection conn, IReadOnlyList<string> schemas, CancellationToken ct)
    {
        await using var cmd = Command(conn, "");
        cmd.CommandText = $"""
            SELECT TABLE_SCHEMA, TABLE_NAME, COLUMN_NAME, ORDINAL_POSITION, DATA_TYPE, COLUMN_TYPE,
                   CHARACTER_MAXIMUM_LENGTH, NUMERIC_PRECISION, NUMERIC_SCALE, IS_NULLABLE, COLUMN_DEFAULT,
                   EXTRA, GENERATION_EXPRESSION, COLUMN_COMMENT
            FROM information_schema.COLUMNS WHERE TABLE_SCHEMA IN ({cmd.InClause(schemas)})
            """;
        return await cmd.ReadAllAsync(r =>
        {
            var dataType = r.Str(4).ToLowerInvariant();
            var extra = (r.NStr(11) ?? "").ToLowerInvariant();
            var isComputed = extra.Contains("virtual generated") || extra.Contains("stored generated");
            var isDecimal = dataType is "decimal" or "numeric";
            var generation = r.NStr(12);
            return new ColumnRow(r.Str(0), r.Str(1), new SnapshotColumn
            {
                Name = r.Str(2),
                Ordinal = r.Int(3),
                DataType = dataType,
                NativeType = r.Str(5),
                MaxLength = r.NLong(6),
                Precision = isDecimal ? r.NInt(7) : null,
                Scale = isDecimal ? r.NInt(8) : null,
                IsNullable = r.Str(9) == "YES",
                DefaultValue = isComputed ? null : r.NStr(10),
                IsIdentity = extra.Contains("auto_increment"),
                IsComputed = isComputed,
                ComputedExpression = isComputed && !string.IsNullOrEmpty(generation) ? generation : null,
                Comment = string.IsNullOrEmpty(r.NStr(13)) ? null : r.NStr(13),
            });
        }, ct);
    }

    protected override async Task<(List<KeyRow>, List<ForeignKeyRow>)> ReadConstraintsAsync(DbConnection conn, IReadOnlyList<string> schemas, CancellationToken ct)
    {
        await using var cmd = Command(conn, "");
        cmd.CommandText = $"""
            SELECT tc.TABLE_SCHEMA, tc.TABLE_NAME, tc.CONSTRAINT_NAME, tc.CONSTRAINT_TYPE, k.COLUMN_NAME, k.ORDINAL_POSITION,
                   k.REFERENCED_TABLE_SCHEMA, k.REFERENCED_TABLE_NAME, k.REFERENCED_COLUMN_NAME, rc.DELETE_RULE, rc.UPDATE_RULE
            FROM information_schema.TABLE_CONSTRAINTS tc
            JOIN information_schema.KEY_COLUMN_USAGE k
              ON k.CONSTRAINT_SCHEMA = tc.CONSTRAINT_SCHEMA AND k.CONSTRAINT_NAME = tc.CONSTRAINT_NAME
             AND k.TABLE_SCHEMA = tc.TABLE_SCHEMA AND k.TABLE_NAME = tc.TABLE_NAME
            LEFT JOIN information_schema.REFERENTIAL_CONSTRAINTS rc
              ON rc.CONSTRAINT_SCHEMA = tc.CONSTRAINT_SCHEMA AND rc.CONSTRAINT_NAME = tc.CONSTRAINT_NAME AND rc.TABLE_NAME = tc.TABLE_NAME
            WHERE tc.TABLE_SCHEMA IN ({cmd.InClause(schemas)}) AND tc.CONSTRAINT_TYPE IN ('PRIMARY KEY', 'UNIQUE', 'FOREIGN KEY')
            """;
        var keys = new List<KeyRow>();
        var fks = new List<ForeignKeyRow>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var type = r.Str(3);
            if (type == "FOREIGN KEY")
                fks.Add(new ForeignKeyRow(r.Str(0), r.Str(1), r.Str(2), r.Str(4), r.Int(5), r.Str(6), r.Str(7), r.Str(8), r.NStr(9), r.NStr(10)));
            else
                keys.Add(new KeyRow(r.Str(0), r.Str(1), r.Str(2), type == "PRIMARY KEY", r.Str(4), r.Int(5)));
        }
        return (keys, fks);
    }

    protected override async Task<List<IndexRow>> ReadIndexesAsync(DbConnection conn, IReadOnlyList<string> schemas, CancellationToken ct)
    {
        await using var cmd = Command(conn, "");
        cmd.CommandText = $"""
            SELECT TABLE_SCHEMA, TABLE_NAME, INDEX_NAME, NON_UNIQUE, INDEX_TYPE, COLUMN_NAME, EXPRESSION, SEQ_IN_INDEX, COLLATION
            FROM information_schema.STATISTICS WHERE TABLE_SCHEMA IN ({cmd.InClause(schemas)})
            """;
        return await cmd.ReadAllAsync(r => new IndexRow(
            r.Str(0), r.Str(1), r.Str(2),
            IsUnique: Convert.ToInt64(r.GetValue(3)) == 0,
            IsPrimaryKey: r.Str(2) == "PRIMARY",
            Type: r.NStr(4)?.ToLowerInvariant(),
            Filter: null,
            Column: r.NStr(5),
            Expression: r.NStr(6),
            Position: r.Int(7),
            IsDescending: r.NStr(8) == "D",
            IsIncluded: false), ct);
    }
}
