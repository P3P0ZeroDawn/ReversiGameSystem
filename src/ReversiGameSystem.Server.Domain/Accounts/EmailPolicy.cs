using System;
using System.Globalization;

namespace ReversiGameSystem.Server.Domain.Accounts;

public static class EmailPolicy
{
    private const int MaximumAddressLength = 254;
    private const int MaximumLocalPartLength = 64;
    private const int MaximumDomainLength = 253;
    private const int MaximumDomainLabelLength = 63;
    private const int MinimumDomainLabelCount = 2;
    private const int MinimumTopLevelDomainLength = 2;
    private const string AllowedLocalSymbols = "!#$%&'*+-/=?^_`{|}~";

    public static EmailValidationStatus Validate(string email)
    {
        if (email.Length > MaximumAddressLength)
        {
            return EmailValidationStatus.TooLong;
        }

        int atSignIndex = email.IndexOf('@');
        if (atSignIndex < 1 || atSignIndex != email.LastIndexOf('@'))
        {
            return EmailValidationStatus.InvalidStructure;
        }

        string localPart = email.Substring(0, atSignIndex);
        if (!IsValidLocalPart(localPart))
        {
            return EmailValidationStatus.InvalidLocalPart;
        }

        string domain = email.Substring(atSignIndex + 1);
        return ValidateDomain(domain, localPart.Length);
    }

    private static bool IsValidLocalPart(string localPart)
    {
        if (localPart.Length == 0 || localPart.Length > MaximumLocalPartLength)
        {
            return false;
        }

        for (int index = 0; index < localPart.Length; index++)
        {
            char character = localPart[index];
            if (character == '.')
            {
                if (index == 0 || index == localPart.Length - 1 || localPart[index - 1] == '.')
                {
                    return false;
                }
            }
            else if (!IsAsciiLetterOrDigit(character) && AllowedLocalSymbols.IndexOf(character) < 0)
            {
                return false;
            }
        }

        return true;
    }

    private static EmailValidationStatus ValidateDomain(string domain, int localPartLength)
    {
        if (domain.Length == 0 || domain.IndexOf('@') >= 0)
        {
            return EmailValidationStatus.InvalidDomain;
        }

        string asciiDomain;
        try
        {
            asciiDomain = new IdnMapping().GetAscii(domain);
        }
        catch (ArgumentException)
        {
            return EmailValidationStatus.InvalidDomain;
        }

        if (asciiDomain.Length > MaximumDomainLength)
        {
            return EmailValidationStatus.InvalidDomain;
        }

        string[] labels = asciiDomain.Split('.');
        if (labels.Length < MinimumDomainLabelCount
            || labels[labels.Length - 1].Length < MinimumTopLevelDomainLength)
        {
            return EmailValidationStatus.InvalidDomain;
        }

        foreach (string label in labels)
        {
            if (!IsValidDomainLabel(label))
            {
                return EmailValidationStatus.InvalidDomain;
            }
        }

        return localPartLength + 1 + asciiDomain.Length <= MaximumAddressLength
            ? EmailValidationStatus.Success
            : EmailValidationStatus.TooLong;
    }

    private static bool IsValidDomainLabel(string label)
    {
        if (label.Length == 0 || label.Length > MaximumDomainLabelLength
            || label[0] == '-' || label[label.Length - 1] == '-')
        {
            return false;
        }

        foreach (char character in label)
        {
            if (!IsAsciiLetterOrDigit(character) && character != '-')
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsAsciiLetterOrDigit(char character)
    {
        return (character >= 'a' && character <= 'z')
            || (character >= 'A' && character <= 'Z')
            || (character >= '0' && character <= '9');
    }
}

public enum EmailValidationStatus
{
    Success,
    TooLong,
    InvalidStructure,
    InvalidLocalPart,
    InvalidDomain
}
