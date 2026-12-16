using System.Numerics;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace NeoCaptcha.AspnetCore;

/// <summary>
/// Proof of work over a captcha ID: the client must find a nonce for which
/// SHA-256("{captchaId}:{nonce}") starts with at least <c>difficulty</c> zero bits.
/// The captcha ID is random, expiring and single-use, so solutions can't be
/// precomputed or replayed.
/// </summary>
public static class ProofOfWork
{
    public const int MaxDifficulty = 32;
    public const int MaxNonceLength = 32;

    public static bool Verify(Guid captchaId, string? nonce, int difficulty)
    {
        if (difficulty <= 0) return true;
        // The length cap keeps clients from making the server hash large inputs.
        if (string.IsNullOrEmpty(nonce) || nonce.Length > MaxNonceLength) return false;

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{captchaId:D}:{nonce}"));
        return BitOperations.LeadingZeroCount(BinaryPrimitives.ReadUInt64BigEndian(hash)) >= difficulty;
    }
}
