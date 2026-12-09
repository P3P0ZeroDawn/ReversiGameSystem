using System;
using System.Security.Cryptography;
using System.Text;

namespace ReversiGameSystem.Server.Application.Accounts;

public static class PasswordHasher
{
    private const string Algorithm = "PBKDF2-SHA256";
    private const int IterationCount = 100000;
    private const int MaximumAcceptedIterationCount = 1000000;
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int EncodedHashPartCount = 4;
    private const int SaltPartIndex = 2;
    private const int HashPartIndex = 3;

    public static string Hash(string password)
    {
        if (password == null)
        {
            throw new ArgumentNullException(nameof(password));
        }

        byte[] salt = new byte[SaltSize];
        using (RandomNumberGenerator random = RandomNumberGenerator.Create())
        {
            random.GetBytes(salt);
        }

        byte[] hash = Derive(password, salt, IterationCount);
        string encodedHash = string.Join(
            "$",
            Algorithm,
            IterationCount.ToString(),
            Convert.ToBase64String(salt),
            Convert.ToBase64String(hash));
        return encodedHash;
    }

    public static bool Verify(string? password, string encodedHash)
    {
        if (password == null || string.IsNullOrWhiteSpace(encodedHash))
        {
            return false;
        }

        string[] parts = encodedHash.Split('$');
        if (!HasValidHeader(parts))
        {
            return false;
        }

        if (!int.TryParse(parts[1], out int iterations)
            || iterations < 1 || iterations > MaximumAcceptedIterationCount)
        {
            return false;
        }

        return VerifyHashContent(password, parts, iterations);
    }

    private static bool HasValidHeader(string[] parts)
    {
        return parts.Length == EncodedHashPartCount
            && string.Equals(parts[0], Algorithm, StringComparison.Ordinal);
    }

    private static bool VerifyHashContent(string password, string[] encodedParts, int iterations)
    {
        byte[] salt;
        byte[] expectedHash;
        try
        {
            salt = Convert.FromBase64String(encodedParts[SaltPartIndex]);
            expectedHash = Convert.FromBase64String(encodedParts[HashPartIndex]);
        }
        catch (FormatException)
        {
            return false;
        }

        if (salt.Length != SaltSize || expectedHash.Length != HashSize)
        {
            return false;
        }

        byte[] actualHash = Derive(password, salt, iterations);
        return FixedTimeEquals(expectedHash, actualHash);
    }

    private static byte[] Derive(string password, byte[] salt, int iterations)
    {
        string normalizedPassword = password.Normalize(NormalizationForm.FormC);
        using (Rfc2898DeriveBytes deriveBytes = new Rfc2898DeriveBytes(
            normalizedPassword,
            salt,
            iterations,
            HashAlgorithmName.SHA256))
        {
            return deriveBytes.GetBytes(HashSize);
        }
    }

    private static bool FixedTimeEquals(byte[] expected, byte[] actual)
    {
        if (expected.Length != actual.Length)
        {
            return false;
        }

        int difference = 0;
        for (int index = 0; index < expected.Length; index++)
        {
            difference |= expected[index] ^ actual[index];
        }

        return difference == 0;
    }
}
