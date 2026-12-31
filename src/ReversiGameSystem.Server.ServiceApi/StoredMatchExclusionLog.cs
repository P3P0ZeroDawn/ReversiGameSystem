using System.IO;
using Microsoft.Extensions.Logging;

namespace ReversiGameSystem.Server.ServiceApi;

/// <summary>Records inconsistent matches omitted from otherwise successful queries.</summary>
public static class StoredMatchExclusionLog
{
    /// <summary>
    /// Writes the rejected match diagnostics with the current request correlation.
    /// </summary>
    /// <param name="logger">The logger of the query owner.</param>
    /// <param name="failure">The known stored-match validation failure.</param>
    public static void Write(ILogger logger, InvalidDataException failure)
    {
        logger.LogWarning(failure,
            "An inconsistent stored match was excluded from the query. "
            + "CorrelationId: {CorrelationId}", CorrelationContext.GetOrCreate());
    }
}
