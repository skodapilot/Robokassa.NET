using Microsoft.Extensions.DependencyInjection;
using Robokassa.NET.Enums;

namespace Robokassa.NET
{
    /// <summary>
    /// Регистрация сервисов Robokassa в контейнере зависимостей.
    /// </summary>
    public static class RobokassaServicesExtension
    {
        /// <summary>
        /// Регистрирует запуск оплаты и проверку ResultURL с алгоритмом MD5.
        /// </summary>
        public static IServiceCollection AddRobokassa(this IServiceCollection services, string shopName,
            string password1, string password2, bool isTestEnv) =>
            services.AddRobokassa(shopName, password1, password2, isTestEnv, RobokassaHashAlgorithm.Md5);

        /// <summary>
        /// Регистрирует запуск оплаты и проверку ResultURL с алгоритмом из настроек магазина.
        /// </summary>
        public static IServiceCollection AddRobokassa(this IServiceCollection services, string shopName,
            string password1, string password2, bool isTestEnv, RobokassaHashAlgorithm hashAlgorithm)
        {
            services.AddTransient(_ => new RobokassaService(
                new RobokassaOptions(shopName, password1, password2) { HashAlgorithm = hashAlgorithm },
                isTestEnv));
            services.AddTransient<IRobokassaService>(provider => provider.GetRequiredService<RobokassaService>());
            services.AddTransient<IRobokassaPaymentFormService>(provider => provider.GetRequiredService<RobokassaService>());
            services.AddTransient<IRobokassaPaymentValidator>(_ => new RobokassaCallbackValidator(password2, hashAlgorithm));
            return services;
        }
    }
}
