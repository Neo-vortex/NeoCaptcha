using Jitbit.Utils;
using NeoCaptcha.AspnetCore.Enums;
using NeoCaptcha.AspnetCore.Interfaces;

namespace NeoCaptcha.AspnetCore.Entities;

public class NeoCaptchaManager(TimeSpan expirationTime, int proofOfWorkDifficulty) : ICaptchaGenerator
{
    private readonly int _proofOfWorkDifficulty = EnsureValidDifficulty(proofOfWorkDifficulty);

    private readonly FastCache<Guid, (string Text, int Difficulty)> _captchaResultHolder = new ();

    public NeoCaptchaManager(TimeSpan expirationTime) : this(expirationTime, 0)
    {
    }

    public Task<CaptchaGeneratorResult> GenerateNewCaptcha(CaptchaOptions captchaOptions)
        => GenerateNewCaptcha(captchaOptions, _proofOfWorkDifficulty);

    public Task<CaptchaGeneratorResult> GenerateNewCaptcha()
        => GenerateNewCaptcha(new CaptchaOptions(), _proofOfWorkDifficulty);

    public Task<CaptchaGeneratorResult> GenerateNewCaptcha(CaptchaOptions captchaOptions, int proofOfWorkDifficulty)
    {
        EnsureValidDifficulty(proofOfWorkDifficulty);
        var captcha = new Captcha(captchaOptions);
        var id = Guid.NewGuid();
        _captchaResultHolder.TryAdd(id, (captcha.Text, proofOfWorkDifficulty), expirationTime);
        return Task.FromResult(new CaptchaGeneratorResult(id, captcha.ImageAsByteArray, captcha.Text)
        {
            ProofOfWorkDifficulty = proofOfWorkDifficulty
        });
    }

    public Task<CaptchaValidationResult> ValidateCaptcha(Guid captchaId,  string challenge)
        => ValidateCaptcha(captchaId, challenge, null);

    public Task<CaptchaValidationResult> ValidateCaptcha(Guid captchaId, string challenge, string? proofOfWorkNonce)
    {
        if (!_captchaResultHolder.TryRemove(captchaId, out var expected))
        {
            return Task.FromResult(CaptchaValidationResult.EXPIRED);
        }

        if (!ProofOfWork.Verify(captchaId, proofOfWorkNonce, expected.Difficulty))
        {
            return Task.FromResult(CaptchaValidationResult.PROOF_OF_WORK_FAILED);
        }

        return Task.FromResult( string.Equals(challenge, expected.Text, StringComparison.InvariantCultureIgnoreCase)  ? CaptchaValidationResult.OK : CaptchaValidationResult.INVALID);
    }

    private static int EnsureValidDifficulty(int proofOfWorkDifficulty) =>
        proofOfWorkDifficulty is >= 0 and <= ProofOfWork.MaxDifficulty
            ? proofOfWorkDifficulty
            : throw new ArgumentOutOfRangeException(nameof(proofOfWorkDifficulty),
                $"Proof of work difficulty must be between 0 and {ProofOfWork.MaxDifficulty}.");
}
