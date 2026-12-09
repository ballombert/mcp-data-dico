using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Contract;

namespace DataDico.Features.Catalog.Annotate;

public static class AnnotationValidator
{
    public static IReadOnlyList<ValidationIssue> Validate(SourceAnnotationRequest request)
    {
        var issues = new List<ValidationIssue>();
        if (!DescriptionStatus.IsValid(request.DescriptionStatus))
            issues.Add(new("descriptionStatus", "invalid-value", "undocumented, documented ou cleared attendu."));

        if (request.DescriptionStatus == DescriptionStatus.Documented)
        {
            if (string.IsNullOrWhiteSpace(request.Description))
                issues.Add(new("description", "description-required", "Description requise."));
            else if (request.Description.Trim().Length > 4000)
                issues.Add(new("description", "description-too-long", "4000 caracteres maximum apres Trim."));
        }
        else if (request.Description is not null)
            issues.Add(new("description", "description-not-allowed", "La description doit etre null."));
        return issues;
    }

    public static IReadOnlyList<ValidationIssue> Validate(ObjectAnnotationRequest request)
    {
        var issues = new List<ValidationIssue>(Validate((SourceAnnotationRequest)request));
        if (request.Domain is { } domain && domain.Trim().Length > 100)
            issues.Add(new("domain", "domain-too-long", "100 caracteres maximum apres Trim."));
        if (request.IsIgnored is null)
            issues.Add(new("isIgnored", "required", "Champ obligatoire."));
        return issues;
    }

    public static IReadOnlyList<ValidationIssue> Validate(ColumnAnnotationRequest request)
    {
        var issues = new List<ValidationIssue>(Validate((SourceAnnotationRequest)request));
        if (request.IsSensitive is null)
            issues.Add(new("isSensitive", "required", "Champ obligatoire."));
        if (request.EnumValues is null)
        {
            issues.Add(new("enumValues", "required", "Champ obligatoire."));
            return issues;
        }
        if (request.EnumValues.Count > 500)
            issues.Add(new("enumValues", "too-many-enum-values", "500 valeurs maximum."));
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < request.EnumValues.Count; i++)
        {
            var item = request.EnumValues[i];
            if (item.Value is null || item.Value.Length == 0)
                issues.Add(new($"enumValues[{i}].value", "enum-value-empty", "Valeur non vide requise."));
            else if (item.Value.Length > 200)
                issues.Add(new($"enumValues[{i}].value", "enum-value-too-long", "200 caracteres maximum."));
            else if (!seen.Add(item.Value))
                issues.Add(new($"enumValues[{i}].value", "duplicate-enum-value", "Valeur deja presente."));
            if (string.IsNullOrWhiteSpace(item.Label))
                issues.Add(new($"enumValues[{i}].label", "enum-label-required", "Libelle requis."));
            else if (item.Label.Trim().Length > 500)
                issues.Add(new($"enumValues[{i}].label", "enum-label-too-long", "500 caracteres maximum apres Trim."));
        }
        return issues;
    }
}
