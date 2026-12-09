using DataDico.Shared.Catalog;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Catalog.Domains;

/// <summary>Portable domain definitions, without object assignments.</summary>
public sealed record DomainExchangeDocument(string? FormatVersion, IReadOnlyList<DomainExchangeItem?>? Domains);

/// <summary>Portable definition of a domain and its optional parent.</summary>
public sealed record DomainExchangeItem(
    string? Key, string? Name, string? Description, string? Icon, string? Color, string? ParentKey);

public sealed class DomainExchange(CatalogDbContext db, TimeProvider time)
{
    public const int MaxDocumentBytes = 5_000_000;

    public async Task<DomainExchangeDocument> ExportAsync(CancellationToken ct)
    {
        var domains = await db.CatalogDomains.AsNoTracking().ToListAsync(ct);
        var keys = domains.ToDictionary(d => d.Id, d => d.Key);
        return new("1.0", domains.OrderBy(d => d.Key, StringComparer.Ordinal)
            .Select(d => new DomainExchangeItem(d.Key, d.Name, d.Description, d.Icon, d.Color,
                d.ParentId is { } parent ? keys[parent] : null))
            .ToList());
    }

    public async Task<(int Added, DomainError? Error)> ImportAsync(DomainExchangeDocument document, CancellationToken ct)
    {
        if (document.FormatVersion != "1.0" || document.Domains is null || document.Domains.Count > 10000)
            return (0, Invalid("Format ou liste de domaines invalide (maximum 10000)."));

        var items = new Dictionary<string, DomainExchangeItem>(StringComparer.Ordinal);
        foreach (var item in document.Domains)
        {
            if (item is null || item.Key is null || !Guid.TryParseExact(item.Key, "N", out var key)
                || key.ToString("N") != item.Key
                || string.IsNullOrWhiteSpace(item.Name) || item.Name != item.Name.Trim() || item.Name.Length > 100
                || item.Description is { Length: > 4000 }
                || (item.Description is not null && (string.IsNullOrWhiteSpace(item.Description) || item.Description != item.Description.Trim()))
                || string.IsNullOrWhiteSpace(item.Icon) || item.Icon != item.Icon.Trim() || item.Icon.Length > 100
                || item.Color is null || item.Color.Length != 7 || item.Color[0] != '#'
                || !item.Color.AsSpan(1).ToString().All(Uri.IsHexDigit)
                || (item.ParentKey is null && !DomainColors.IsValid(item.Color))
                || !items.TryAdd(item.Key, item))
                return (0, Invalid("Definition de domaine invalide ou cle en double."));
        }

        var siblingNames = new HashSet<(string?, string)>();
        var validated = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items.Values)
        {
            if (!siblingNames.Add((item.ParentKey, item.Name!)))
                return (0, Invalid($"Nom en double sous le meme parent : {item.Name}."));
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var cursor = item;
            while (!validated.Contains(cursor.Key!))
            {
                if (!visited.Add(cursor.Key!))
                    return (0, Invalid($"Parent absent ou cycle pour le domaine {item.Name}."));
                if (cursor.ParentKey is not { } parentKey) break;
                if (!items.TryGetValue(parentKey, out var parent))
                    return (0, Invalid($"Parent absent ou cycle pour le domaine {item.Name}."));
                cursor = parent;
            }
            validated.UnionWith(visited);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var existing = await db.CatalogDomains.ToListAsync(ct);
        var byKey = existing.ToDictionary(d => d.Key, StringComparer.Ordinal);
        var existingKeysById = existing.ToDictionary(d => d.Id, d => d.Key);
        var existingNames = existing.Select(
            d => (d.ParentId is null ? null : existingKeysById[d.ParentId.Value], d.Name)).ToHashSet();
        foreach (var item in items.Values)
        {
            if (byKey.TryGetValue(item.Key!, out var current))
            {
                var currentParent = current.ParentId is { } id ? existingKeysById[id] : null;
                if (current.Name != item.Name || current.Description != item.Description || current.Icon != item.Icon
                    || current.Color != item.Color || currentParent != item.ParentKey)
                    return (0, Conflict($"Definition differente pour le domaine {item.Name}."));
            }
            else if (existingNames.Contains((item.ParentKey, item.Name!)))
            {
                return (0, Conflict($"Un domaine nomme {item.Name} existe deja sous ce parent avec une autre cle."));
            }
        }

        var now = time.GetUtcNow();
        var added = 0;
        foreach (var item in items.Values)
        {
            if (byKey.ContainsKey(item.Key!)) continue;
            var domain = new CatalogDomain
            {
                Key = item.Key!, Name = item.Name!, Description = item.Description,
                Icon = item.Icon!, Color = item.Color!, CreatedAt = now, UpdatedAt = now,
            };
            byKey.Add(domain.Key, domain);
            db.CatalogDomains.Add(domain);
            added++;
        }
        foreach (var item in items.Values)
        {
            var domain = byKey[item.Key!];
            if (db.Entry(domain).State == EntityState.Added && item.ParentKey is { } parent)
                domain.ParentId = byKey[parent].Id;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (added, null);
    }

    private static DomainError Invalid(string message) => new("invalid-domains-document", message, 400);
    private static DomainError Conflict(string message) => new("domain-import-conflict", message, 409);
}
