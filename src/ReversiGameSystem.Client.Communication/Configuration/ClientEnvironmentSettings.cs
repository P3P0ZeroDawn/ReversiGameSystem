using System;
using System.Collections.Generic;
using System.IO;
using System.Security;

namespace ReversiGameSystem.Configuration;

internal static class ClientEnvironmentSettings
{
    private static readonly Lazy<IReadOnlyDictionary<string, string>> CachedFileValues =
        new Lazy<IReadOnlyDictionary<string, string>>(LoadFileValues);

    internal static (string Value, bool IsFallback) ReadOptional(
        string name,
        string defaultValue,
        bool includeEnvironmentFile = true)
    {
        return ReadOptional(name, defaultValue, Environment.GetEnvironmentVariable(name), ReadFile);

        IReadOnlyDictionary<string, string> ReadFile()
        {
            return includeEnvironmentFile
                ? CachedFileValues.Value
                : new Dictionary<string, string>();
        }
    }

    internal static (string Value, bool IsFallback) ReadOptional(
        string name,
        string defaultValue,
        string? environmentValue,
        Func<IReadOnlyDictionary<string, string>> readFileValues)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException(
                "Variable name cannot be null or whitespace.",
                nameof(name));
        }

        if (environmentValue != null)
        {
            return (environmentValue, false);
        }

        try
        {
            if (readFileValues().TryGetValue(name, out string? fileValue))
            {
                return (fileValue, false);
            }
        }
        catch (Exception exception) when (exception is IOException
            or UnauthorizedAccessException or SecurityException)
        {
            throw new ClientConfigurationException(
                name, ClientConfigurationFailure.UnreadableSettingsFile, exception);
        }

        return (defaultValue, true);
    }

    private static IReadOnlyDictionary<string, string> LoadFileValues()
    {
        return LoadFileValues(FindFile());
    }

    internal static IReadOnlyDictionary<string, string> LoadFileValues(string? path)
    {
        Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (path == null)
        {
            return values;
        }

        foreach (string rawLine in File.ReadLines(path))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }

            int separator = line.IndexOf('=');
            if (separator > 0)
            {
                string key = line.Substring(0, separator).Trim();
                if (!values.ContainsKey(key))
                {
                    values[key] = Unquote(line.Substring(separator + 1).Trim());
                }
            }
        }

        return values;
    }

    private static string? FindFile()
    {
        HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return FindFrom(AppDomain.CurrentDomain.BaseDirectory, visited)
            ?? FindFrom(Environment.CurrentDirectory, visited);
    }

    private static string? FindFrom(string start, ISet<string> visited)
    {
        DirectoryInfo? directory = new DirectoryInfo(start);
        while (directory != null && visited.Add(directory.FullName))
        {
            string path = Path.Combine(directory.FullName, ".env.client");
            if (File.Exists(path))
            {
                return path;
            }

            directory = directory.Parent;
        }

        return null;
    }

    private static string Unquote(string value)
    {
        if (value.Length >= 2 && ((value[0] == '"' && value[value.Length - 1] == '"')
            || (value[0] == '\'' && value[value.Length - 1] == '\'')))
        {
            return value.Substring(1, value.Length - 2);
        }

        return value;
    }
}
