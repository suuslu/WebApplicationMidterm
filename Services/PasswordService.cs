using System.Security.Cryptography;

namespace KartalClinicAppointmentManagementSystem.Services;

public class PasswordService
{
    private const string HashMarker = "pb1";
    private const int IterationCount = 120_000;
    private const int SaltSize = 12;
    private const int KeySize = 16;

    public string HashPassword(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] key = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            IterationCount,
            HashAlgorithmName.SHA256,
            KeySize);

        return $"{HashMarker}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
    }

    public bool VerifyPassword(string storedPassword, string providedPassword, out bool shouldRehash)
    {
        shouldRehash = false;

        if (TryVerifyHash(storedPassword, providedPassword))
        {
            return true;
        }

        if (string.Equals(storedPassword, providedPassword, StringComparison.Ordinal))
        {
            shouldRehash = true;
            return true;
        }

        return false;
    }

    private static bool TryVerifyHash(string storedPassword, string providedPassword)
    {
        string[] parts = storedPassword.Split('$');

        if (parts.Length != 3 || parts[0] != HashMarker)
        {
            return false;
        }

        try
        {
            byte[] salt = Convert.FromBase64String(parts[1]);
            byte[] expectedKey = Convert.FromBase64String(parts[2]);
            byte[] actualKey = Rfc2898DeriveBytes.Pbkdf2(
                providedPassword,
                salt,
                IterationCount,
                HashAlgorithmName.SHA256,
                expectedKey.Length);

            return CryptographicOperations.FixedTimeEquals(actualKey, expectedKey);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
