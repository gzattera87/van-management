using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Rapportini.Infrastructure.Contesto;

namespace Rapportini.Infrastructure.Persistenza;

/// <summary>Usata solo da `dotnet ef` (migrations e bundle).</summary>
public class RapportiniDbContextFactory : IDesignTimeDbContextFactory<RapportiniDbContext>
{
    public RapportiniDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__Rapportini")
                 ?? "Host=localhost;Database=rapportini;Username=postgres;Password=postgres";
        var opt = new DbContextOptionsBuilder<RapportiniDbContext>().UseNpgsql(cs).Options;
        return new RapportiniDbContext(opt, new ContestoRichiesta());
    }
}
