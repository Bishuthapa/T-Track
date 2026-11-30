using System.Security.Cryptography;
using System.Text;

namespace TTrack.API.Platform.Household;

/// <summary>
/// One-time household invite codes (AUTH-AND-SETTINGS D4): 8 characters from an alphabet without look-alikes
/// (no 0/O, 1/I/L), shown as XXXX-XXXX, stored only as a SHA-256 hash.
/// </summary>
public static class InviteCodes
{
    public const int Length = 8;
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public static string Generate() => new(RandomNumberGenerator.GetItems<char>(Alphabet, Length));

    public static string Format(string code) => $"{code[..4]}-{code[4..]}";

    /// <summary>Uppercase, strip spaces and dashes — so "abcd-2345", "ABCD 2345" and "abcd2345" all match.</summary>
    public static string Normalize(string code) =>
        new(code.Where(c => c is not ('-' or ' ')).Select(char.ToUpperInvariant).ToArray());

    public static string Hash(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(code))));
}
