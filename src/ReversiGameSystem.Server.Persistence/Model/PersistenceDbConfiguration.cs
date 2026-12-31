using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Data.Entity.SqlServer;

namespace ReversiGameSystem.Server.Persistence.Model;

public sealed class PersistenceDbConfiguration : DbConfiguration
{
    public PersistenceDbConfiguration()
    {
        SetProviderServices("System.Data.SqlClient", SqlProviderServices.Instance);
    }
}

[DbConfigurationType(typeof(PersistenceDbConfiguration))]
public partial class ReversiGameSystemEntities
{
    /// <summary>
    /// Checks mapped database reads and required catalogs before startup changes any data.
    /// </summary>
    public static void WarmUp()
    {
        using (ReversiGameSystemEntities context = new ReversiGameSystemEntities())
        {
            ((IObjectContextAdapter)context).ObjectContext.MetadataWorkspace
                .LoadFromAssembly(typeof(Account).Assembly);
            ValidateStartupSchema(context);
            ValidateStartupCatalogs(context);
        }
    }
}
