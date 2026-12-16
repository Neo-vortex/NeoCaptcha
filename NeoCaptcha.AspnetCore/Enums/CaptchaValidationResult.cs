namespace NeoCaptcha.AspnetCore.Enums;

public enum CaptchaValidationResult
{
    OK,
    EXPIRED,
    INVALID,
    PROOF_OF_WORK_FAILED
}