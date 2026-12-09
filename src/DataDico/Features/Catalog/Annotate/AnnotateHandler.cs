using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Catalog.Annotate;

public sealed class AnnotateHandler(CatalogDbContext db, TimeProvider time)
{
    public async Task<AnnotationResponse?> GetSourceAsync(Guid id, CancellationToken ct)
    {
        var value = await db.Sources.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return value is null ? null : AnnotationResponse.From(value);
    }

    public async Task<AnnotationResponse?> GetObjectAsync(long id, CancellationToken ct)
    {
        var value = await db.CatalogObjects.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return value is null ? null : AnnotationResponse.From(value);
    }

    public async Task<AnnotationResponse?> GetColumnAsync(long id, CancellationToken ct)
    {
        var column = await db.CatalogColumns.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return column is null ? null : await ColumnResponseAsync(column, ct);
    }

    public async Task<AnnotationWriteResult> PutSourceAsync(Guid id, SourceAnnotationRequest request, long version, CancellationToken ct)
    {
        var source = await db.Sources.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (source is null) return AnnotationWriteResult.NotFound("source-not-found");
        if (!IsTransitionAllowed(source.DescriptionStatus, request.DescriptionStatus!))
            return AnnotationWriteResult.InvalidTransition();
        if (version != source.AnnotationVersion)
            return AnnotationWriteResult.Conflict(AnnotationResponse.From(source));
        var description = request.Description?.Trim();
        if (source.DescriptionStatus == request.DescriptionStatus && source.Description == description)
            return AnnotationWriteResult.Success(source.AnnotationVersion, AnnotationResponse.From(source));

        db.Entry(source).Property(x => x.AnnotationVersion).OriginalValue = version;
        source.Description = description;
        source.DescriptionStatus = request.DescriptionStatus!;
        source.AnnotationVersion = version + 1;
        source.AnnotatedAt = time.GetUtcNow();
        return await SaveAsync(() => Task.FromResult<AnnotationResponse?>(AnnotationResponse.From(source)),
            async () =>
            {
                var current = await db.Sources.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                return current is null ? null : AnnotationResponse.From(current);
            }, source.AnnotationVersion, ct);
    }

    public async Task<AnnotationWriteResult> PutObjectAsync(long id, ObjectAnnotationRequest request, long version, CancellationToken ct)
    {
        var obj = await db.CatalogObjects.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (obj is null) return AnnotationWriteResult.NotFound("object-not-found");
        if (!IsTransitionAllowed(obj.DescriptionStatus, request.DescriptionStatus!))
            return AnnotationWriteResult.InvalidTransition();
        if (version != obj.AnnotationVersion)
            return AnnotationWriteResult.Conflict(AnnotationResponse.From(obj));
        var description = request.Description?.Trim();
        var domain = string.IsNullOrWhiteSpace(request.Domain) ? null : request.Domain.Trim();
        if (obj.DescriptionStatus == request.DescriptionStatus
            && obj.Description == description
            && obj.Domain == domain
            && obj.IsIgnored == request.IsIgnored)
            return AnnotationWriteResult.Success(obj.AnnotationVersion, AnnotationResponse.From(obj));

        db.Entry(obj).Property(x => x.AnnotationVersion).OriginalValue = version;
        obj.Description = description;
        obj.DescriptionStatus = request.DescriptionStatus!;
        obj.Domain = domain;
        obj.IsIgnored = request.IsIgnored!.Value;
        obj.AnnotationVersion = version + 1;
        obj.AnnotatedAt = time.GetUtcNow();
        return await SaveAsync(() => Task.FromResult<AnnotationResponse?>(AnnotationResponse.From(obj)),
            async () =>
            {
                var current = await db.CatalogObjects.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                return current is null ? null : AnnotationResponse.From(current);
            }, obj.AnnotationVersion, ct);
    }

    public async Task<AnnotationWriteResult> PutColumnAsync(long id, ColumnAnnotationRequest request, long version, CancellationToken ct)
    {
        var column = await db.CatalogColumns.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (column is null) return AnnotationWriteResult.NotFound("column-not-found");
        if (!IsTransitionAllowed(column.DescriptionStatus, request.DescriptionStatus!))
            return AnnotationWriteResult.InvalidTransition();
        if (version != column.AnnotationVersion)
            return AnnotationWriteResult.Conflict(await ColumnResponseAsync(column, ct));
        var description = request.Description?.Trim();
        var enumValues = request.EnumValues!.Select(x => new EnumValue(x.Value, x.Label.Trim())).ToList();
        if (column.DescriptionStatus == request.DescriptionStatus
            && column.Description == description
            && column.IsSensitive == request.IsSensitive
            && column.EnumValues.SequenceEqual(enumValues))
            return AnnotationWriteResult.Success(column.AnnotationVersion, await ColumnResponseAsync(column, ct));

        db.Entry(column).Property(x => x.AnnotationVersion).OriginalValue = version;
        column.Description = description;
        column.DescriptionStatus = request.DescriptionStatus!;
        column.IsSensitive = request.IsSensitive!.Value;
        column.EnumValues = enumValues;
        column.AnnotationVersion = version + 1;
        column.AnnotatedAt = time.GetUtcNow();
        return await SaveAsync(async () => await ColumnResponseAsync(column, ct),
            () => ColumnReloadedResponseAsync(id, ct), column.AnnotationVersion, ct);
    }

    private static bool IsTransitionAllowed(string from, string to) =>
        to != DescriptionStatus.Undocumented || from == DescriptionStatus.Undocumented;

    private async Task<AnnotationWriteResult> SaveAsync(Func<Task<AnnotationResponse?>> response,
        Func<Task<AnnotationResponse?>> current, long nextVersion, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return AnnotationWriteResult.Success(nextVersion, (await response())!);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return AnnotationWriteResult.Conflict(await current());
        }
    }

    private async Task<AnnotationResponse> ColumnResponseAsync(CatalogColumn column, CancellationToken ct)
    {
        var obj = await db.CatalogObjects.AsNoTracking().FirstAsync(x => x.Id == column.ObjectId, ct);
        return AnnotationResponse.From(column, $"{obj.Schema}.{obj.Name}");
    }

    private async Task<AnnotationResponse?> ColumnReloadedResponseAsync(long id, CancellationToken ct)
    {
        var column = await db.CatalogColumns.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return column is null ? null : await ColumnResponseAsync(column, ct);
    }
}

public sealed record AnnotationWriteResult(string? ErrorCode, int Status, long? Version, AnnotationResponse? Response)
{
    public static AnnotationWriteResult NotFound(string code) => new(code, 404, null, null);
    public static AnnotationWriteResult InvalidTransition() => new("invalid-description-transition", 400, null, null);
    public static AnnotationWriteResult Success(long version, AnnotationResponse response) => new(null, 200, version, response);
    public static AnnotationWriteResult Conflict(AnnotationResponse? current) =>
        new("annotation-conflict", 409, null, current);
}
