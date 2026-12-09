namespace DataDico.Shared.Mcp;

public static class QualifiedName
{
    public const int MaxPartLength = 300;
    public const int MaxEscapedPartLength = MaxPartLength * 2 + 2;
    public const int MaxLength = MaxEscapedPartLength * 2 + 1;

    public static string Format(string schema, string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(schema);
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (schema.Length > MaxPartLength)
            throw new ArgumentException(
                $"Le schema ne doit pas depasser {MaxPartLength} caracteres.",
                nameof(schema));
        if (name.Length > MaxPartLength)
            throw new ArgumentException(
                $"Le nom ne doit pas depasser {MaxPartLength} caracteres.",
                nameof(name));

        var qualifiedName = $"{FormatPart(schema)}.{FormatPart(name)}";
        if (qualifiedName.Length > MaxLength)
            throw new ArgumentException(
                $"Le nom qualifie ne doit pas depasser {MaxLength} caracteres.",
                nameof(name));
        return qualifiedName;
    }

    public static bool TryParse(string? value, out string schema, out string name)
    {
        schema = string.Empty;
        name = string.Empty;
        if (string.IsNullOrEmpty(value) || value.Length > MaxLength)
            return false;

        var index = 0;
        if (!TryParsePart(value, ref index, out schema)
            || index >= value.Length
            || value[index] != '.')
            return false;

        index++;
        return TryParsePart(value, ref index, out name)
               && index == value.Length
               && schema.Length > 0
               && name.Length > 0
               && schema.Length <= MaxPartLength
               && name.Length <= MaxPartLength;
    }

    private static string FormatPart(string value) =>
        NeedsQuotes(value)
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;

    private static bool NeedsQuotes(string value) =>
        value[0] is ' '
        || value[^1] is ' '
        || value.Contains('.')
        || value.Contains('"');

    private static bool TryParsePart(string value, ref int index, out string part)
    {
        if (index >= value.Length)
        {
            part = string.Empty;
            return false;
        }

        if (value[index] != '"')
        {
            var start = index;
            while (index < value.Length && value[index] != '.')
            {
                if (value[index] == '"'
                    || index == start && value[index] == ' '
                    || value[index] == ' ' && (index + 1 == value.Length || value[index + 1] == '.'))
                {
                    part = string.Empty;
                    return false;
                }
                index++;
            }

            part = value[start..index];
            return part.Length > 0;
        }

        index++;
        var builder = new System.Text.StringBuilder();
        while (index < value.Length)
        {
            if (value[index] != '"')
            {
                builder.Append(value[index++]);
                continue;
            }

            if (index + 1 < value.Length && value[index + 1] == '"')
            {
                builder.Append('"');
                index += 2;
                continue;
            }

            index++;
            part = builder.ToString();
            return true;
        }

        part = string.Empty;
        return false;
    }
}
