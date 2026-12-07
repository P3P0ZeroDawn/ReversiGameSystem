using System;
using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Resources;
using System.Threading;
using System.Windows.Data;
using ReversiGameSystem.Properties;

namespace ReversiGameSystem.Localization;

public sealed class LocalizationManager : INotifyPropertyChanged
{
    private const string EnglishCultureName = "en-US";
    private const string SpanishCultureName = "es-MX";

    private CultureInfo _culture = CultureInfo.GetCultureInfo(EnglishCultureName);
    private readonly ResourceManager _resources;

    private LocalizationManager() : this(Resources.ResourceManager)
    {
    }

    internal LocalizationManager(ResourceManager resources)
    {
        _resources = resources ?? throw new ArgumentNullException(nameof(resources));
        string cultureName = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es"
            ? SpanishCultureName
            : EnglishCultureName;

        SetCulture(cultureName);
    }

    public static LocalizationManager Instance { get; } = new LocalizationManager();

    public event PropertyChangedEventHandler? PropertyChanged;

    public string CultureName
    {
        get { return _culture.Name; }
        set
        {
            TrySetCulture(value);
        }
    }

    internal bool IsChangingCulture { get; private set; }

    public string this[string key]
    {
        get { return _resources.GetString(key, _culture) ?? string.Empty; }
    }

    internal LanguageChangeResult TrySetCulture(string cultureName)
    {
        if (!IsSupportedCulture(cultureName))
        {
            return LanguageChangeResult.NotAvailable;
        }

        if (cultureName == CultureName)
        {
            return LanguageChangeResult.Success;
        }

        if (!HasCompleteResources(cultureName))
        {
            return LanguageChangeResult.ResourcesError;
        }

        SetCulture(cultureName);
        IsChangingCulture = true;
        try
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CultureName)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));
        }
        finally
        {
            IsChangingCulture = false;
        }

        return LanguageChangeResult.Success;
    }

    private static bool IsSupportedCulture(string cultureName)
    {
        return cultureName == EnglishCultureName || cultureName == SpanishCultureName;
    }

    private bool HasCompleteResources(string cultureName)
    {
        bool isComplete;
        try
        {
            ResourceManager manager = _resources;
            ResourceSet? source = manager.GetResourceSet(
                CultureInfo.InvariantCulture, true, false);
            CultureInfo requestedCulture = cultureName == EnglishCultureName
                ? CultureInfo.InvariantCulture
                : CultureInfo.GetCultureInfo(cultureName);
            ResourceSet? target = manager.GetResourceSet(requestedCulture, true, false);
            isComplete = source != null
                && target != null
                && ContainsAllResources(source, target);
        }
        catch (Exception exception) when (exception is MissingManifestResourceException
                                            or MissingSatelliteAssemblyException
                                            or IOException
                                            or BadImageFormatException)
        {
            isComplete = false;
        }

        return isComplete;
    }

    private static bool ContainsAllResources(ResourceSet source, ResourceSet target)
    {
        foreach (DictionaryEntry entry in source)
        {
            if (entry.Key is string key && target.GetString(key) == null)
            {
                return false;
            }
        }

        return true;
    }

    private void SetCulture(string cultureName)
    {
        _culture = CultureInfo.GetCultureInfo(cultureName);
        Thread.CurrentThread.CurrentCulture = _culture;
        Thread.CurrentThread.CurrentUICulture = _culture;
        CultureInfo.DefaultThreadCurrentCulture = _culture;
        CultureInfo.DefaultThreadCurrentUICulture = _culture;
    }
}

internal enum LanguageChangeResult
{
    Success,
    NotAvailable,
    ResourcesError
}
