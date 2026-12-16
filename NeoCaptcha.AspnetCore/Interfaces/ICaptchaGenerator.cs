using NeoCaptcha.AspnetCore.Enums;
using NeoCaptcha.AspnetCore.Entities;

namespace NeoCaptcha.AspnetCore.Interfaces;

public interface ICaptchaGenerator
{
    public Task<CaptchaGeneratorResult> GenerateNewCaptcha(NeoCaptcha.CaptchaOptions captchaOptions);
    public Task<CaptchaGeneratorResult> GenerateNewCaptcha();

    /// <summary>Generates a captcha with its own proof-of-work difficulty instead of the registered one.</summary>
    public Task<CaptchaGeneratorResult> GenerateNewCaptcha(NeoCaptcha.CaptchaOptions captchaOptions, int proofOfWorkDifficulty)
        => throw new NotSupportedException("This captcha generator does not support a per-captcha proof-of-work difficulty.");

    public Task<CaptchaValidationResult> ValidateCaptcha(Guid captchaId, string challenge);

    /// <summary>
    /// Validates the text and the proof of work. The default implementation keeps existing custom
    /// generators working; it ignores the nonce, so override it to support proof of work.
    /// </summary>
    public Task<CaptchaValidationResult> ValidateCaptcha(Guid captchaId, string challenge, string? proofOfWorkNonce)
        => ValidateCaptcha(captchaId, challenge);
}