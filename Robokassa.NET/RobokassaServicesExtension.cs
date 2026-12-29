using System;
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
            string password1, string password2, bool isTestEnv, RobokassaHashAlgorithm hashAlgorithm) =>
            services.AddRobokassa(new RobokassaOptions(shopName, password1, password2) { HashAlgorithm = hashAlgorithm },
                isTestEnv);

        /// <summary>
        /// Регистрирует запуск оплаты и проверку ResultURL с настройками магазина и дополнительного уведомления.
        /// </summary>
        public static IServiceCollection AddRobokassa(this IServiceCollection services, RobokassaOptions options, bool isTestEnv)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));

            services.AddTransient(_ => new RobokassaService(options, isTestEnv));
            services.AddTransient<IRobokassaService>(provider => provider.GetRequiredService<RobokassaService>());
            services.AddTransient<IRobokassaPaymentFormService>(provider => provider.GetRequiredService<RobokassaService>());
            services.AddTransient(_ => new RobokassaCallbackValidator(options.Password2, options.HashAlgorithm));
            services.AddTransient<IRobokassaPaymentValidator>(provider => provider.GetRequiredService<RobokassaCallbackValidator>());
            return services;
        }
    }
}
