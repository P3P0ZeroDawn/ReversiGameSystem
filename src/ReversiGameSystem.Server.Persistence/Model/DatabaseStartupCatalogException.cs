using System;

namespace ReversiGameSystem.Server.Persistence.Model;

/// <summary>
/// Identifies a missing mandatory catalog requirement with a controlled diagnostic.
/// </summary>
public sealed class DatabaseStartupCatalogException : InvalidOperationException
{
    internal DatabaseStartupCatalogException(string requirementDescription)
        : base(requirementDescription)
    {
        RequirementDescription = requirementDescription;
    }

    /// <summary>
    /// Gets the requirement description generated from fixed installation requirements.
    /// </summary>
    public string RequirementDescription { get; }
}
