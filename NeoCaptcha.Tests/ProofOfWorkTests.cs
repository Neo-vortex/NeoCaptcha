using NeoCaptcha.AspnetCore;
using NeoCaptcha.AspnetCore.Entities;
using NeoCaptcha.AspnetCore.Enums;
using NUnit.Framework;
using static NUnit.Framework.Assert;

namespace NeoCaptcha.Tests
{
    [TestFixture]
    public class ProofOfWorkTests
    {
        private const int Difficulty = 8;

        private static NeoCaptchaManager CreateManager() => new(TimeSpan.FromMinutes(5), Difficulty);

        private static string FindNonce(Guid id, bool valid) =>
            Enumerable.Range(0, int.MaxValue).Select(i => i.ToString())
                .First(n => ProofOfWork.Verify(id, n, Difficulty) == valid);

        [Test]
        public void Verify_MatchesKnownVector()
        {
            // SHA-256("00000000-0000-0000-0000-000000000000:9208") has 12 leading zero bits; computed independently.
            That(ProofOfWork.Verify(Guid.Empty, "9208", 12), Is.True);
            That(ProofOfWork.Verify(Guid.Empty, "9208", 12 + 1), Is.False);
        }

        [Test]
        public async Task ValidNonceAndText_ReturnsOk_OnlyOnce()
        {
            var manager = CreateManager();
            var captcha = await manager.GenerateNewCaptcha();
            var nonce = FindNonce(captcha.CaptchaId, valid: true);

            That(captcha.ProofOfWorkDifficulty, Is.EqualTo(Difficulty));
            That(await manager.ValidateCaptcha(captcha.CaptchaId, captcha.CaptchaResult, nonce),
                Is.EqualTo(CaptchaValidationResult.OK));
            That(await manager.ValidateCaptcha(captcha.CaptchaId, captcha.CaptchaResult, nonce),
                Is.EqualTo(CaptchaValidationResult.EXPIRED));
        }

        [Test]
        public async Task ValidNonceButWrongText_ReturnsInvalid()
        {
            var manager = CreateManager();
            var captcha = await manager.GenerateNewCaptcha();

            That(await manager.ValidateCaptcha(captcha.CaptchaId, "wrong", FindNonce(captcha.CaptchaId, valid: true)),
                Is.EqualTo(CaptchaValidationResult.INVALID));
        }

        [Test]
        public async Task BadNonce_IsRejected_AndConsumesCaptcha()
        {
            var manager = CreateManager();
            var captcha = await manager.GenerateNewCaptcha();

            That(await manager.ValidateCaptcha(captcha.CaptchaId, captcha.CaptchaResult, FindNonce(captcha.CaptchaId, valid: false)),
                Is.EqualTo(CaptchaValidationResult.PROOF_OF_WORK_FAILED));
            That(await manager.ValidateCaptcha(captcha.CaptchaId, captcha.CaptchaResult, FindNonce(captcha.CaptchaId, valid: true)),
                Is.EqualTo(CaptchaValidationResult.EXPIRED));
        }

        [Test]
        public async Task ValidatingWithoutNonce_CannotBypassProofOfWork()
        {
            var manager = CreateManager();
            var captcha = await manager.GenerateNewCaptcha();

            That(await manager.ValidateCaptcha(captcha.CaptchaId, captcha.CaptchaResult),
                Is.EqualTo(CaptchaValidationResult.PROOF_OF_WORK_FAILED));
        }

        [TestCase(0, CaptchaValidationResult.OK)]
        [TestCase(ProofOfWork.MaxDifficulty, CaptchaValidationResult.PROOF_OF_WORK_FAILED)]
        public async Task PerCaptchaDifficulty_OverridesDefault(int difficulty, CaptchaValidationResult expected)
        {
            var manager = CreateManager();
            var captcha = await manager.GenerateNewCaptcha(new CaptchaOptions(), difficulty);

            That(captcha.ProofOfWorkDifficulty, Is.EqualTo(difficulty));
            That(await manager.ValidateCaptcha(captcha.CaptchaId, captcha.CaptchaResult), Is.EqualTo(expected));
        }

        [Test]
        public void OversizedNonce_IsRejected() =>
            That(ProofOfWork.Verify(Guid.NewGuid(), new string('1', ProofOfWork.MaxNonceLength + 1), 1), Is.False);

        [TestCase(-1)]
        [TestCase(ProofOfWork.MaxDifficulty + 1)]
        public void InvalidDifficulty_Throws(int difficulty) =>
            Throws<ArgumentOutOfRangeException>(() => _ = new NeoCaptchaManager(TimeSpan.FromMinutes(1), difficulty));
    }
}
