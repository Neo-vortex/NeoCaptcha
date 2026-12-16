using Microsoft.Extensions.DependencyInjection;
using NeoCaptcha.AspnetCore.Entities;
using NeoCaptcha.AspnetCore.Interfaces;

namespace NeoCaptcha.AspnetCore
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddNeoCaptchaGenerator(this IServiceCollection services,
            TimeSpan expirationTime)
            => services.AddNeoCaptchaGenerator(expirationTime, proofOfWorkDifficulty: 0);

        /// <param name="services">The service collection.</param>
        /// <param name="expirationTime">How long a captcha stays valid.</param>
        /// <param name="proofOfWorkDifficulty">
        /// Leading zero bits required from the client's proof of work (0 disables it). Each extra bit doubles the work.
        /// </param>
        public static IServiceCollection AddNeoCaptchaGenerator(this IServiceCollection services,
            TimeSpan expirationTime, int proofOfWorkDifficulty)
        {
            services.AddSingleton<ICaptchaGenerator>(new NeoCaptchaManager(expirationTime, proofOfWorkDifficulty));
            services.AddScoped<VerifyNeoCaptchaFilterFactory>();
            return services;
        }
    }
}