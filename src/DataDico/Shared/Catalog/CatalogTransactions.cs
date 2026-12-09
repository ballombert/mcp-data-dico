using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DataDico.Shared.Catalog;

public static class CatalogTransactions
{
    public static Task<IDbContextTransaction> BeginReadAsync(
        CatalogDbContext db,
        CancellationToken cancellationToken) =>
        db.Database.BeginTransactionAsync(IsolationLevel.ReadUncommitted, cancellationToken);
}
