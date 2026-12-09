using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Relations.BusinessRelations;

public sealed record RelationValidation(IReadOnlyList<ValidationIssue> Issues, CatalogObject? FromObject, CatalogObject? ToObject,
    IReadOnlyList<CatalogColumn> Columns);

public sealed class RelationValidator(CatalogDbContext db)
{
    public async Task<RelationValidation> ValidateAsync(RelationRequest request, CancellationToken ct)
    {
        var issues = new List<ValidationIssue>();
        if (request.FromObjectId is null or <= 0) issues.Add(new("fromObjectId", "required", "Objet source requis."));
        if (request.ToObjectId is null or <= 0) issues.Add(new("toObjectId", "required", "Objet cible requis."));
        if (request.Name?.Trim().Length > 100) issues.Add(new("name", "too-long", "100 caracteres maximum."));
        if (string.IsNullOrWhiteSpace(request.Description))
            issues.Add(new("description", "required", "Description requise."));
        else if (request.Description.Trim().Length > 2000)
            issues.Add(new("description", "too-long", "2000 caracteres maximum."));
        var pairs = request.ColumnPairs ?? [];
        if (pairs.Count == 0) issues.Add(new("columnPairs", "required", "Au moins une paire est requise."));
        if (pairs.Count > 32) issues.Add(new("columnPairs", "too-many-pairs", "32 paires maximum."));
        for (var i = 0; i < pairs.Count; i++)
        {
            if (pairs[i].FromColumnId is null or <= 0)
                issues.Add(new($"columnPairs[{i}].fromColumnId", "pair-incomplete", "Colonne source requise."));
            if (pairs[i].ToColumnId is null or <= 0)
                issues.Add(new($"columnPairs[{i}].toColumnId", "pair-incomplete", "Colonne cible requise."));
        }
        foreach (var duplicate in pairs.Select((pair, index) => (pair, index))
                     .Where(x => x.pair.FromColumnId > 0 && x.pair.ToColumnId > 0)
                     .GroupBy(x => (x.pair.FromColumnId, x.pair.ToColumnId)).Where(g => g.Count() > 1))
            foreach (var duplicatePair in duplicate)
                issues.Add(new($"columnPairs[{duplicatePair.index}]", "duplicate-pair", "Paire dupliquee."));

        var objectIds = new[] { request.FromObjectId ?? 0, request.ToObjectId ?? 0 }.Where(x => x > 0).Distinct().ToArray();
        var objects = await db.CatalogObjects.Where(o => objectIds.Contains(o.Id)).ToListAsync(ct);
        var from = objects.SingleOrDefault(o => o.Id == request.FromObjectId);
        var to = objects.SingleOrDefault(o => o.Id == request.ToObjectId);
        ValidateObject("fromObjectId", request.FromObjectId, from, issues);
        ValidateObject("toObjectId", request.ToObjectId, to, issues);
        if (from is not null && to is not null && from.SourceId != to.SourceId)
            issues.Add(new("toObjectId", "cross-source-relation", "Les deux objets doivent appartenir a la meme source."));

        var columnIds = pairs.SelectMany(p => new[] { p.FromColumnId ?? 0, p.ToColumnId ?? 0 })
            .Where(x => x > 0).Distinct().ToArray();
        var columns = await db.CatalogColumns.Where(c => columnIds.Contains(c.Id)).ToListAsync(ct);
        var byId = columns.ToDictionary(c => c.Id);
        for (var i = 0; i < pairs.Count; i++)
        {
            ValidateColumn($"columnPairs[{i}].fromColumnId", pairs[i].FromColumnId, from, byId, issues);
            ValidateColumn($"columnPairs[{i}].toColumnId", pairs[i].ToColumnId, to, byId, issues);
        }
        return new(issues, from, to, columns);
    }

    private static void ValidateObject(string path, long? id, CatalogObject? value, List<ValidationIssue> issues)
    {
        if (id is null or <= 0) return;
        if (value is null) issues.Add(new(path, "object-not-found", "Objet inconnu."));
        else if (value.Status != CatalogStatus.Active) issues.Add(new(path, "object-retired", "Objet retire."));
    }

    private static void ValidateColumn(string path, long? id, CatalogObject? expected,
        IReadOnlyDictionary<long, CatalogColumn> columns, List<ValidationIssue> issues)
    {
        if (id is null or <= 0) return;
        if (!columns.TryGetValue(id.Value, out var column))
            issues.Add(new(path, "column-not-found", "Colonne inconnue."));
        else
        {
            if (expected is not null && column.ObjectId != expected.Id)
                issues.Add(new(path, "column-not-in-object", "La colonne n'appartient pas a l'objet."));
            if (column.Status != CatalogStatus.Active)
                issues.Add(new(path, "column-retired", "Colonne retiree."));
        }
    }
}
