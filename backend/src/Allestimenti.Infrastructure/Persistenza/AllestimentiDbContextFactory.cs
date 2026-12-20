using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Allestimenti.Infrastructure.Contesto;

namespace Allestimenti.Infrastructure.Persistenza;

/// <summary>Usata solo da `dotnet ef` (migrations e bundle).</summary>
public class AllestimentiDbContextFactory : IDesignTimeDbContextFactory<AllestimentiDbContext>
{
    public AllestimentiDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__Allestimenti")
                 ?? "Host=localhost;Database=allestimenti;Username=postgres;Password=postgres";
        var opt = new DbContextOptionsBuilder<AllestimentiDbContext>().UseNpgsql(cs).Options;
        return new AllestimentiDbContext(opt, new ContestoRichiesta());
    }
}
