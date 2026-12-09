using DataDico.Shared.Catalog;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Catalog.Domains;

public sealed record DomainDto(Guid Id, string Key, string Name, string? Description, string Icon, string Color,
    Guid? ParentId, long Version, int DirectObjectCount, IReadOnlyList<DomainDto> Children);

public sealed record DomainError(string Code, string Message, int Status);

public sealed class DomainsHandler(CatalogDbContext db, TimeProvider time)
{
    public async Task<IReadOnlyList<DomainDto>> ListAsync(CancellationToken ct)
    {
        var domains = await db.CatalogDomains.AsNoTracking().ToListAsync(ct);
        var assignments = await db.CatalogObjectDomains.AsNoTracking()
            .GroupBy(x => x.DomainId)
            .Select(x => new { DomainId = x.Key, Count = x.Count() })
            .ToDictionaryAsync(x => x.DomainId, x => x.Count, ct);
        DomainDto Build(CatalogDomain d) => new(d.Id, d.Key, d.Name, d.Description, d.Icon, d.Color, d.ParentId,
            d.Version, assignments.GetValueOrDefault(d.Id), BuildChildren(d.Id));
        IReadOnlyList<DomainDto> BuildChildren(Guid id) => domains
            .Where(x => x.ParentId == id)
            .OrderBy(x => x.Name, StringComparer.Ordinal)
            .Select(Build)
            .ToList();
        return domains.Where(x => x.ParentId is null)
            .OrderBy(x => x.Name, StringComparer.Ordinal)
            .Select(Build)
            .ToList();
    }

    public async Task<IReadOnlyList<Guid>> GetObjectDomainsAsync(long objectId, CancellationToken ct)
    {
        return await db.CatalogObjectDomains.AsNoTracking()
            .Where(x => x.ObjectId == objectId)
            .Select(x => x.DomainId)
            .ToListAsync(ct);
    }

    public async Task<(DomainDto? Domain, DomainError? Error)> CreateAsync(DomainUpsertRequest request, CancellationToken ct)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 100)
            return (null, new("invalid-name", "Nom obligatoire de 1 a 100 caracteres.", 400));
        if (request.Description?.Trim().Length > 4000)
            return (null, new("invalid-description", "Description limitee a 4000 caracteres.", 400));
        var icon = string.IsNullOrWhiteSpace(request.Icon) ? "mdi-folder-outline" : request.Icon.Trim();
        if (icon.Length > 100)
            return (null, new("invalid-icon", "Icone trop longue.", 400));
        var parent = await ValidateParentAsync(request.ParentId, null, name, ct);
        if (parent.Error is not null) return (null, parent.Error);
        var color = request.ParentId is null
            ? NormalizeRootColor(request.Color)
            : await DerivedColorAsync(request.ParentId.Value, ct);
        if (color is null)
            return (null, new("invalid-color", "Couleur racine invalide.", 400));
        var now = time.GetUtcNow();
        var domain = new CatalogDomain
        {
            Name = name,
            Description = NormalizeDescription(request.Description),
            Icon = icon,
            Color = color,
            ParentId = request.ParentId,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.CatalogDomains.Add(domain);
        await db.SaveChangesAsync(ct);
        return ((await ListAsync(ct)).SelectMany(Flatten).FirstOrDefault(x => x.Id == domain.Id),
            null);
    }

    public async Task<(DomainDto? Domain, DomainError? Error)> UpdateAsync(Guid id, DomainUpsertRequest request, long version, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var domain = await db.CatalogDomains.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (domain is null) return (null, new("domain-not-found", "Domaine introuvable.", 404));
        if (domain.Version != version) return (null, new("domain-conflict", "Le domaine a ete modifie.", 409));
        var name = request.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 100)
            return (null, new("invalid-name", "Nom obligatoire de 1 a 100 caracteres.", 400));
        if (request.Description?.Trim().Length > 4000)
            return (null, new("invalid-description", "Description limitee a 4000 caracteres.", 400));
        if (request.Icon?.Trim().Length > 100)
            return (null, new("invalid-icon", "Icone trop longue.", 400));
        var parentCheck = await ValidateParentAsync(request.ParentId, id, name, ct);
        if (parentCheck.Error is not null) return (null, parentCheck.Error);

        var newParent = request.ParentId;
        domain.Name = name;
        domain.Description = NormalizeDescription(request.Description);
        domain.Icon = string.IsNullOrWhiteSpace(request.Icon) ? "mdi-folder-outline" : request.Icon.Trim();
        domain.ParentId = newParent;
        if (newParent is null)
        {
            var color = NormalizeRootColor(request.Color);
            if (color is null) return (null, new("invalid-color", "Couleur racine invalide.", 400));
            domain.Color = color;
        }
        else
        {
            domain.Color = await DerivedColorAsync(newParent.Value, ct) ?? "#226B66";
        }
        domain.Version++;
        domain.UpdatedAt = time.GetUtcNow();
        await RecalculateDescendantColorsAsync(id, ct);
        db.Entry(domain).Property(x => x.Version).OriginalValue = version;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ((await ListAsync(ct)).SelectMany(Flatten).FirstOrDefault(x => x.Id == id), null);
    }

    public async Task<DomainError?> DeleteAsync(Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var domain = await db.CatalogDomains.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (domain is null) return new("domain-not-found", "Domaine introuvable.", 404);
        var childCount = await db.CatalogDomains.CountAsync(x => x.ParentId == id, ct);
        var assignmentCount = await db.CatalogObjectDomains.CountAsync(x => x.DomainId == id, ct);
        if (childCount > 0 || assignmentCount > 0)
            return new("domain-not-empty", $"{childCount} sous-domaine(s) et {assignmentCount} affectation(s) bloquent la suppression.", 409);
        db.CatalogDomains.Remove(domain);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return null;
    }

    public async Task<DomainError?> SetObjectDomainsAsync(long objectId, List<Guid> domainIds, long version, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var obj = await db.CatalogObjects.FirstOrDefaultAsync(x => x.Id == objectId, ct);
        if (obj is null) return new("object-not-found", "Objet introuvable.", 404);
        if (obj.AnnotationVersion != version) return new("annotation-conflict", "L'objet a ete modifie.", 409);
        var distinctIds = domainIds.Distinct().ToList();
        var existingCount = await db.CatalogDomains.CountAsync(x => distinctIds.Contains(x.Id), ct);
        if (existingCount != distinctIds.Count) return new("domain-not-found", "Un domaine est introuvable.", 404);

        var current = await db.CatalogObjectDomains.Where(x => x.ObjectId == objectId).ToListAsync(ct);
        var desired = distinctIds.ToHashSet();
        db.CatalogObjectDomains.RemoveRange(current.Where(x => !desired.Contains(x.DomainId)));
        foreach (var domainId in desired.Where(id => current.All(x => x.DomainId != id)))
            db.CatalogObjectDomains.Add(new CatalogObjectDomain { ObjectId = objectId, DomainId = domainId });
        obj.AnnotationVersion = version + 1;
        obj.AnnotatedAt = time.GetUtcNow();
        db.Entry(obj).Property(x => x.AnnotationVersion).OriginalValue = version;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return null;
    }

    public async Task<(int Changed, DomainError? Error)> BulkAssignAsync(BulkDomainAssignmentRequest request, bool add, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await db.CatalogDomains.AnyAsync(x => x.Id == request.DomainId, ct))
            return (0, new("domain-not-found", "Domaine introuvable.", 404));
        var ids = request.Objects.Select(x => x.Id).Distinct().ToList();
        var objects = await db.CatalogObjects.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        if (objects.Count != ids.Count) return (0, new("selection-stale", "Un objet selectionne est introuvable.", 409));
        foreach (var item in request.Objects)
            if (objects[item.Id].AnnotationVersion != item.AnnotationVersion)
                return (0, new("annotation-conflict", "Un objet a ete modifie.", 409));

        var changed = 0;
        foreach (var item in request.Objects)
        {
            var obj = objects[item.Id];
            var link = await db.CatalogObjectDomains
                .FirstOrDefaultAsync(x => x.ObjectId == item.Id && x.DomainId == request.DomainId, ct);
            if (add && link is null)
            {
                db.CatalogObjectDomains.Add(new CatalogObjectDomain { ObjectId = item.Id, DomainId = request.DomainId });
                changed++;
            }
            else if (!add && link is not null)
            {
                db.CatalogObjectDomains.Remove(link);
                changed++;
            }
            if (link is null == add)
            {
                obj.AnnotationVersion = item.AnnotationVersion + 1;
                obj.AnnotatedAt = time.GetUtcNow();
                db.Entry(obj).Property(x => x.AnnotationVersion).OriginalValue = item.AnnotationVersion;
            }
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (changed, null);
    }

    public async Task<DomainError?> MergeAsync(DomainMergeRequest request, CancellationToken ct)
    {
        if (request.SourceId == request.TargetId)
            return new("invalid-merge", "La cible doit etre distincte de la source.", 400);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var source = await db.CatalogDomains.FirstOrDefaultAsync(x => x.Id == request.SourceId, ct);
        var target = await db.CatalogDomains.FirstOrDefaultAsync(x => x.Id == request.TargetId, ct);
        if (source is null || target is null) return new("domain-not-found", "Domaine introuvable.", 404);
        if (await IsDescendantAsync(source.Id, target.Id, ct))
            return new("invalid-merge", "La cible ne peut pas etre un descendant de la source.", 400);

        var sourceChildren = await db.CatalogDomains.Where(x => x.ParentId == source.Id).ToListAsync(ct);
        var targetChildren = (await db.CatalogDomains.Where(x => x.ParentId == target.Id).Select(x => x.Name).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);
        var collisions = sourceChildren.Where(x => targetChildren.Contains(x.Name)).Select(x => x.Name).ToList();
        if (collisions.Count > 0)
            return new("merge-name-conflict", $"Collision de noms: {string.Join(", ", collisions)}.", 409);

        var sourceLinks = await db.CatalogObjectDomains.Where(x => x.DomainId == source.Id).ToListAsync(ct);
        foreach (var link in sourceLinks)
        {
            if (!await db.CatalogObjectDomains.AnyAsync(x => x.ObjectId == link.ObjectId && x.DomainId == target.Id, ct))
                db.CatalogObjectDomains.Add(new CatalogObjectDomain { ObjectId = link.ObjectId, DomainId = target.Id });
            var obj = await db.CatalogObjects.FirstAsync(x => x.Id == link.ObjectId, ct);
            obj.AnnotationVersion++;
            obj.AnnotatedAt = time.GetUtcNow();
        }
        db.CatalogObjectDomains.RemoveRange(sourceLinks);
        foreach (var child in sourceChildren) child.ParentId = target.Id;
        db.CatalogDomains.Remove(source);
        await db.SaveChangesAsync(ct);
        await RecalculateDescendantColorsAsync(target.Id, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return null;
    }

    private async Task<(CatalogDomain? Domain, DomainError? Error)> ValidateParentAsync(Guid? parentId, Guid? excludingId, string name, CancellationToken ct)
    {
        if (parentId is null)
        {
            var duplicate = await db.CatalogDomains.AsNoTracking()
                .AnyAsync(x => x.ParentId == null && x.Id != excludingId && x.Name == name, ct);
            return duplicate ? (null, new("duplicate-name", "Ce nom existe deja parmi les racines.", 409)) : (null, null);
        }
        var parent = await db.CatalogDomains.AsNoTracking().FirstOrDefaultAsync(x => x.Id == parentId, ct);
        if (parent is null) return (null, new("domain-not-found", "Domaine parent introuvable.", 404));
        var duplicateChild = await db.CatalogDomains.AsNoTracking()
            .AnyAsync(x => x.ParentId == parentId && x.Id != excludingId && x.Name == name, ct);
        if (duplicateChild) return (null, new("duplicate-name", "Ce nom existe deja sous ce parent.", 409));
        if (excludingId is not null)
        {
            if (await IsDescendantAsync(excludingId.Value, parentId.Value, ct))
                return (null, new("invalid-parent", "Un domaine ne peut pas devenir parent de lui-meme.", 400));
        }
        return (parent, null);
    }

    private async Task<bool> IsDescendantAsync(Guid ancestorId, Guid candidateId, CancellationToken ct)
    {
        var cursor = candidateId;
        while (true)
        {
            var current = await db.CatalogDomains.AsNoTracking().FirstOrDefaultAsync(x => x.Id == cursor, ct);
            if (current is null) return false;
            if (current.Id == ancestorId) return true;
            if (current.ParentId is null) return false;
            cursor = current.ParentId.Value;
        }
    }

    private async Task<string?> DerivedColorAsync(Guid parentId, CancellationToken ct)
    {
        var parent = await db.CatalogDomains.AsNoTracking().FirstOrDefaultAsync(x => x.Id == parentId, ct);
        if (parent is null) return null;
        var depth = 0;
        var cursor = parent.ParentId;
        while (cursor is not null)
        {
            depth++;
            cursor = (await db.CatalogDomains.AsNoTracking().FirstOrDefaultAsync(x => x.Id == cursor, ct))?.ParentId;
        }
        return DomainColors.Derive(parent.Color, depth + 1);
    }

    private async Task RecalculateDescendantColorsAsync(Guid rootId, CancellationToken ct)
    {
        var domains = await db.CatalogDomains.ToListAsync(ct);
        var root = domains.FirstOrDefault(x => x.Id == rootId);
        if (root is null) return;
        if (root.ParentId is null) root.Color = root.Color;
        var queue = new Queue<(CatalogDomain Domain, CatalogDomain Parent)>();
        foreach (var child in domains.Where(x => x.ParentId == rootId))
            queue.Enqueue((child, root));
        while (queue.Count > 0)
        {
            var (domain, parent) = queue.Dequeue();
            domain.Color = DomainColors.Derive(parent.Color, 1) ?? parent.Color;
            foreach (var child in domains.Where(x => x.ParentId == domain.Id))
                queue.Enqueue((child, domain));
        }
    }

    private static string? NormalizeRootColor(string? color)
    {
        if (string.IsNullOrWhiteSpace(color)) return "#226B66";
        var value = color.Trim().ToUpperInvariant();
        return DomainColors.IsValid(value) ? value : null;
    }

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    private static IEnumerable<DomainDto> Flatten(DomainDto domain)
    {
        yield return domain;
        foreach (var child in domain.Children.SelectMany(Flatten)) yield return child;
    }
}

public static class DomainColors
{
    private static readonly HashSet<string> Palette =
    [
        "#226B66", "#2F80ED", "#8E44AD", "#C0392B", "#D35400", "#7D6608", "#1E8449", "#566573",
    ];
    public static bool IsValid(string color) => Palette.Contains(color);

    public static string? Derive(string parent, int depth)
    {
        if (!TryParse(parent, out var r, out var g, out var b)) return null;
        var factor = Math.Clamp(1d - 0.12d * depth, 0.55d, 1d);
        r = (int)Math.Round(r * factor);
        g = (int)Math.Round(g * factor);
        b = (int)Math.Round(b * factor);
        var derived = $"#{r:X2}{g:X2}{b:X2}";
        return derived.Equals(parent, StringComparison.OrdinalIgnoreCase) ? null : derived;
    }

    private static bool TryParse(string color, out int r, out int g, out int b)
    {
        r = g = b = 0;
        if (color.Length != 7 || color[0] != '#') return false;
        return int.TryParse(color[1..3], System.Globalization.NumberStyles.HexNumber,
            System.Globalization.CultureInfo.InvariantCulture, out r)
            && int.TryParse(color[3..5], System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out g)
            && int.TryParse(color[5..7], System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out b);
    }
}
