using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Import.ResolveSource;

public static class ResolutionModes
{
    public const string Create = "create";
    public const string Associate = "associate";
}

public static class Matches
{
    public const string Key = "key";
    public const string Alias = "alias";
    public const string Create = "create";
    public const string Associate = "associate";
}

public sealed record SourceCandidate(Guid Id, string DisplayName, string? Database);

public sealed record SourceResolution(
    Source? Source, string? Match, IReadOnlyList<SourceCandidate> Candidates, IReadOnlyList<string> Warnings,
    int ErrorStatus = 0, string? ErrorCode = null, string? ErrorMessage = null)
{
    public bool RequiresResolution => Match is null && ErrorCode is null;
}

/// <summary>Resolution de la source cible d'un document : cle, alias, puis choix explicite. Jamais par libelle.</summary>
public sealed class SourceResolver(CatalogDbContext db)
{
    public async Task<SourceResolution> ResolveAsync(SnapshotSource docSource, string? resolution, Guid? targetSourceId, CancellationToken ct)
    {
        var key = docSource.Key!;
        var warnings = new List<string>();

        var byKey = await db.Sources.FirstOrDefaultAsync(s => s.Key == key, ct);
        var byAlias = byKey is null
            ? await db.SourceAliases.Where(a => a.ExternalKey == key)
                .Join(db.Sources, a => a.SourceId, s => s.Id, (a, s) => s).FirstOrDefaultAsync(ct)
            : null;
        var known = byKey ?? byAlias;
        if (known is not null)
        {
            if (resolution is not null) warnings.Add("resolution-ignored");
            if (known.Engine != docSource.Engine)
                return Error(400, "engine-mismatch", "Le moteur du document differe de celui de la source.");
            return new(known, byKey is not null ? Matches.Key : Matches.Alias, [], warnings);
        }

        switch (resolution)
        {
            case null:
                var candidates = await db.Sources.AsNoTracking().Where(s => s.Engine == docSource.Engine)
                    .OrderBy(s => s.DisplayName)
                    .Select(s => new SourceCandidate(s.Id, s.DisplayName, s.Database)).ToListAsync(ct);
                return new(null, null, candidates, warnings);
            case ResolutionModes.Create:
                return new(null, Matches.Create, [], warnings);
            case ResolutionModes.Associate:
                if (targetSourceId is null)
                    return Error(400, "validation-failed", "targetSourceId est requis pour associer.");
                var target = await db.Sources.FirstOrDefaultAsync(s => s.Id == targetSourceId, ct);
                if (target is null) return Error(404, "source-not-found", "Source cible inconnue.");
                if (target.Engine != docSource.Engine)
                    return Error(400, "engine-mismatch", "La source cible doit avoir le meme moteur que le document.");
                return new(target, Matches.Associate, [], warnings);
            default:
                return Error(400, "validation-failed", "resolution attendue : create ou associate.");
        }
    }

    private static SourceResolution Error(int status, string code, string message) => new(null, null, [], [], status, code, message);
}
