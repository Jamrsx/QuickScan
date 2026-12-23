using System.Security.Cryptography;
using System.Text;

namespace QuickScan.Core;

/// <summary>
/// Remembers that the right key was entered on this PC. Only a slow hash of the key is in the code, because the code is public.
/// The entered key is stored encrypted for the current Windows user, so copying the file to another PC doesn't activate it.
/// </summary>
public class Activation(string folder, string salt = Activation.AppSalt, string hash = Activation.AppHash)
{
    const string AppSalt = "vNFnP5BZ5Z3r8wqcIIW7Ow==";
    const string AppHash = "wZYcC+NwXywu6RClITz3jHYUW0E9qJcYkwwxSVEKkHc=";
    const int Iterations = 600_000;

    readonly string file = Path.Combine(folder, "activation.dat");

    public bool IsActivated()
    {
        try
        {
            return File.Exists(file)
                && IsRight(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser)));
        }
        catch (Exception e) when (e is CryptographicException or IOException or UnauthorizedAccessException) { return false; }
    }

    public bool Activate(string key)
    {
        key = key.Trim();
        if (!IsRight(key)) return false;
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(file, ProtectedData.Protect(Encoding.UTF8.GetBytes(key), null, DataProtectionScope.CurrentUser));
        }
        catch (Exception e) when (e is CryptographicException or IOException or UnauthorizedAccessException)
        {
            // The key was right, so let the user work. It's asked for again next time.
        }
        return true;
    }

    bool IsRight(string key) => CryptographicOperations.FixedTimeEquals(
        Rfc2898DeriveBytes.Pbkdf2(key, Convert.FromBase64String(salt), Iterations, HashAlgorithmName.SHA256, 32), Convert.FromBase64String(hash));
}
