using DataDico.Shared.Catalog;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Relations.BusinessRelations;

public sealed record RelationWriteResult(int Status, string? ErrorCode, RelationResponse? Response = null, Guid? ExistingId = null,
    bool NoChange = false);

public sealed record RelationQuery(Guid? SourceId, long? ObjectId, string? Status, int Page, int PageSize);

public sealed class BusinessRelationsHandler(CatalogDbContext db, RelationStatusService statuses, TimeProvider time)
{
    public static bool ValidateList(RelationQuery query, out string detail)
    {
        detail = query.Page < 1 ? "page >= 1." : query.PageSize is < 1 or > 100
            ? "pageSize entre 1 et 100." : query.Status is not null and not ("valid" or "orphaned" or "all")
                ? "status doit valoir valid, orphaned ou all." : "";
        return detail.Length == 0;
    }

    public async Task<RelationsPage> ListAsync(RelationQuery query, CancellationToken ct)
    {
        var rows = db.BusinessRelations.AsNoTracking().Where(r => true);
        if (query.SourceId is { } sid) rows = rows.Where(r => r.SourceId == sid);
        if (query.ObjectId is { } oid) rows = rows.Where(r => r.FromObjectId == oid || r.ToObjectId == oid);
        if (query.Status is "valid" or "orphaned") rows = rows.Where(r => r.Status == query.Status);
        var total = await rows.CountAsync(ct);
        var ids = await rows.OrderByDescending(r => r.UpdatedAt).Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize).Select(r => r.Id).ToListAsync(ct);
        var responses = await ResponsesAsync(ids, ct);
        return new(responses, total, query.Page, query.PageSize);
    }

    public async Task<RelationResponse?> GetAsync(Guid id, CancellationToken ct) =>
        (await ResponsesAsync([id], ct)).FirstOrDefault();

    public async Task<RelationWriteResult> CreateAsync(RelationRequest request, RelationValidation validation, CancellationToken ct)
    {
        if (validation.Issues.Count > 0) return new(400, "validation-failed");
        var existing = await FindDuplicateAsync(null, validation, request.ColumnPairs!, ct);
        if (existing is { } existingId) return new(409, "relation-duplicate", ExistingId: existingId);
        var now = time.GetUtcNow();
        var relation = new BusinessRelationEntity
        {
            SourceId = validation.FromObject!.SourceId, FromObjectId = request.FromObjectId!.Value,
            ToObjectId = request.ToObjectId!.Value, Name = request.Name?.Trim(), Description = request.Description!.Trim(),
            CreatedAt = now, UpdatedAt = now,
            ColumnPairs = request.ColumnPairs!.Select((p, i) => new BusinessRelationColumnEntity
            {
                Ordinal = i + 1, FromColumnId = p.FromColumnId!.Value, ToColumnId = p.ToColumnId!.Value,
            }).ToList(),
        };
        db.BusinessRelations.Add(relation);
        relation.UpdateSignature();
        await statuses.RecomputeAsync([relation.Id], ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var duplicateId = await FindDuplicateAsync(null, validation, request.ColumnPairs!, ct);
            if (duplicateId is not null) return new(409, "relation-duplicate", ExistingId: duplicateId);
            throw;
        }
        return new(201, null, (await GetAsync(relation.Id, ct))!);
    }

    public async Task<RelationWriteResult> UpdateAsync(Guid id, RelationRequest request, RelationValidation validation,
        long version, CancellationToken ct)
    {
        var relation = await db.BusinessRelations.Include(r => r.ColumnPairs).FirstOrDefaultAsync(r => r.Id == id, ct);
        if (relation is null) return new(404, "relation-not-found");
        if (validation.Issues.Count > 0) return new(400, "validation-failed");
        if (version != relation.Version) return new(409, "annotation-conflict", await ResponseForConflictAsync(relation, ct));
        var existing = await FindDuplicateAsync(id, validation, request.ColumnPairs!, ct);
        if (existing is { } existingId) return new(409, "relation-duplicate", ExistingId: existingId);
        db.Entry(relation).Property(r => r.Version).OriginalValue = version;
        relation.FromObjectId = request.FromObjectId!.Value;
        relation.ToObjectId = request.ToObjectId!.Value;
        relation.SourceId = validation.FromObject!.SourceId;
        relation.Name = request.Name?.Trim();
        relation.Description = request.Description!.Trim();
        relation.ColumnPairs.Clear();
        relation.ColumnPairs.AddRange(request.ColumnPairs!.Select((p, i) => new BusinessRelationColumnEntity
        {
            Ordinal = i + 1, FromColumnId = p.FromColumnId!.Value, ToColumnId = p.ToColumnId!.Value,
        }));
        relation.UpdateSignature();
        relation.Version++;
        relation.UpdatedAt = time.GetUtcNow();
        await statuses.RecomputeAsync([relation.Id], ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return new(409, "annotation-conflict", await GetAsync(id, ct));
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var duplicateId = await FindDuplicateAsync(id, validation, request.ColumnPairs!, ct);
            if (duplicateId is not null) return new(409, "relation-duplicate", ExistingId: duplicateId);
            throw;
        }
        return new(200, null, (await GetAsync(id, ct))!);
    }

    public async Task<RelationWriteResult> DeleteAsync(Guid id, long version, CancellationToken ct)
    {
        var relation = await db.BusinessRelations.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (relation is null) return new(404, "relation-not-found");
        if (version != relation.Version) return new(409, "annotation-conflict", await ResponseForConflictAsync(relation, ct));
        db.Entry(relation).Property(r => r.Version).OriginalValue = version;
        db.BusinessRelations.Remove(relation);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return new(409, "annotation-conflict", await GetAsync(id, ct));
        }
        return new(204, null);
    }

    private async Task<RelationResponse?> ResponseForConflictAsync(BusinessRelationEntity relation, CancellationToken ct) =>
        (await ResponsesAsync([relation.Id], ct)).FirstOrDefault();

    private async Task<Guid?> FindDuplicateAsync(Guid? excludeId, RelationValidation validation,
        List<RelationPairRequest> pairs, CancellationToken ct)
    {
        var candidates = await db.BusinessRelations.AsNoTracking().Include(r => r.ColumnPairs)
            .Where(r => r.SourceId == validation.FromObject!.SourceId && r.FromObjectId == validation.FromObject.Id
                        && r.ToObjectId == validation.ToObject!.Id && (!excludeId.HasValue || r.Id != excludeId))
            .ToListAsync(ct);
        return candidates.FirstOrDefault(r => r.ColumnPairs.OrderBy(p => p.Ordinal).Select(p => (p.FromColumnId, p.ToColumnId))
                .SequenceEqual(pairs.Select(p => (p.FromColumnId!.Value, p.ToColumnId!.Value))))?.Id;
    }

    private async Task<List<RelationResponse>> ResponsesAsync(IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        var relations = await db.BusinessRelations.AsNoTracking().Include(r => r.ColumnPairs)
            .Where(r => ids.Contains(r.Id)).ToListAsync(ct);
        var objects = await db.CatalogObjects.AsNoTracking()
            .Where(o => relations.Select(r => r.FromObjectId).Contains(o.Id)
                     || relations.Select(r => r.ToObjectId).Contains(o.Id))
            .ToDictionaryAsync(o => o.Id, ct);
        var columnIds = relations.SelectMany(r => r.ColumnPairs.SelectMany(p => new[] { p.FromColumnId, p.ToColumnId })).ToArray();
        var columns = await db.CatalogColumns.AsNoTracking().Where(c => columnIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        var order = ids.Select((id, index) => (id, index)).ToDictionary(x => x.id, x => x.index);
        return relations.Select(r => new RelationResponse(r.Id, r.Key, "business", r.Status, r.OrphanReasons, r.Name,
            r.Description, new(objects[r.FromObjectId].Id, $"{objects[r.FromObjectId].Schema}.{objects[r.FromObjectId].Name}"),
            new(objects[r.ToObjectId].Id, $"{objects[r.ToObjectId].Schema}.{objects[r.ToObjectId].Name}"),
            r.ColumnPairs.OrderBy(p => p.Ordinal).Select(p => new RelationPairResponse(p.Ordinal,
                new(columns[p.FromColumnId].Id, columns[p.FromColumnId].Name),
                new(columns[p.ToColumnId].Id, columns[p.ToColumnId].Name))).ToList(), r.Version, r.CreatedAt, r.UpdatedAt))
            .OrderBy(r => order[r.Id]).ToList();
    }
}
