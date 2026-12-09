using DataDico.Shared.Contract;
using DataDico.Shared.Secrets;

namespace DataDico.Features.Sources.DeclareSource;

public static class SourceRequestValidator
{
    public static IReadOnlyList<ValidationIssue> Validate(SourceRequest r)
    {
        var issues = new List<ValidationIssue>();
        void Length(string? value, string path, int min, int max, bool required)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                if (required) issues.Add(new(path, "required", "Champ obligatoire."));
                return;
            }
            if (value.Length < min || value.Length > max)
                issues.Add(new(path, "length", $"Longueur attendue entre {min} et {max}."));
        }

        Length(r.DisplayName, "displayName", 1, 100, true);
        if (r.Description is { Length: > 4000 }) issues.Add(new("description", "length", "4000 caracteres maximum."));
        if (!Engines.IsValid(r.Engine)) issues.Add(new("engine", "invalid-value", "Moteur attendu : mysql ou sqlserver."));
        Length(r.Host, "host", 1, 255, false);
        if (r.Port is < 1 or > 65535) issues.Add(new("port", "range", "Port entre 1 et 65535."));
        Length(r.Database, "database", 0, 128, r.Engine == Engines.SqlServer);
        Length(r.Username, "username", 1, 128, false);
        if (!string.IsNullOrEmpty(r.SecretRef) && !SecretResolver.IsValidRef(r.SecretRef))
            issues.Add(new("secretRef", "pattern", "Reference attendue : ^[A-Za-z0-9._-]{1,64}$."));
        return issues;
    }
}
