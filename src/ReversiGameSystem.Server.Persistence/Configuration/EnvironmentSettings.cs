using System;
using System.Collections.Generic;
using System.IO;
using System.Security;

namespace ReversiGameSystem.Server.Persistence.Configuration;

public static class EnvironmentSettings
{
    public static string ReadRequired(string name)
    {
        return ReadRequired(name, Environment.GetEnvironmentVariable(name), FindFile);
    }

    internal static string ReadRequired(
        string name,
        string? environmentValue,
        Func<string?> findFile)
    {
        string? value = environmentValue;
        if (value != null && !string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        try
        {
            string? path = findFile();
            if (path != null)
            {
                value = ReadFileValue(path, name);
            }
        }
        catch (Exception exception) when (exception is IOException
            or UnauthorizedAccessException or SecurityException)
        {
            throw new ServerConfigurationException(
                name, "The local configuration file could not be read.", exception);
        }

        if (value == null || string.IsNullOrWhiteSpace(value))
        {
            throw new ServerConfigurationException(name, "A nonempty value is required.");
        }

        return value;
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
            string path = Path.Combine(directory.FullName, ".env.server");
            if (File.Exists(path))
            {
                return path;
            }

            directory = directory.Parent;
        }

        return null;
    }

    private static string? ReadFileValue(string path, string name)
    {
        foreach (string rawLine in File.ReadLines(path))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }

            int separator = line.IndexOf('=');
            if (separator > 0 && string.Equals(line.Substring(0, separator).Trim(),
                name, StringComparison.Ordinal))
            {
                return Unquote(line.Substring(separator + 1).Trim());
            }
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
