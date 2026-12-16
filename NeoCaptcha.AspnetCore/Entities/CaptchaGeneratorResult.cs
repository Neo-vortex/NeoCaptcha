namespace NeoCaptcha.AspnetCore.Entities;

public record CaptchaGeneratorResult(Guid CaptchaId, byte[] CaptchaImage, string CaptchaResult)
{
    /// <summary>Leading zero bits the client's proof of work must reach; 0 when disabled.</summary>
    public int ProofOfWorkDifficulty { get; init; }
}