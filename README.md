# Robokassa.NET

#### Реализация платежей Robokassa с робочеками (фискализацией) на платформе .NET

[![NuGet Badge](https://buildstats.info/nuget/Robokassa.NET)](https://www.nuget.org/packages/Robokassa.NET/)

### Пример использования

1. Установите пакет `dotnet add package Robokassa.NET`.
2. Зарегистрируйте сервис через `services.AddRobokassa(shopName, password1, password2, isTestEnv: true)`.
3. Внедрите `IRobokassaService` и вызовите `GenerateAuthLink` для получения ссылки на оплату.
4. Реализуйте `ResultURL` и проверьте подпись через `IRobokassaPaymentValidator.CheckResult`. Передайте исходную строку `OutSum` и присутствующие поля `Shp_*`.
5. Сверьте номер и сумму с сохранённым заказом. Подтвердите оплату один раз и верните `OK{InvId}`. На повторное корректное уведомление верните то же подтверждение.

[Документация Robokassa по ResultURL](https://docs.robokassa.ru/ru/notifications-and-redirects.html)

### Пример ASP.NET Core

Установите .NET 10 SDK. Задайте настройки своего тестового магазина через переменные окружения `RobokassaOptions__ShopName`, `RobokassaOptions__Password1` и `RobokassaOptions__Password2`. В технических настройках выберите MD5 и установите следующие адреса на публичном HTTPS-хосте:

| Настройка | Метод | Путь |
| --- | --- | --- |
| ResultURL | POST | `/paymentResult` |
| SuccessURL | GET | `/shop/paymentResult/success` |
| FailURL | GET | `/shop/paymentResult/fail` |

```sh
dotnet run --project Robokassa.NET.Example
```

[Пример](Robokassa.NET.Example/Program.cs) выводит тестовую ссылку для демонстрационного заказа № 123. [Обработчик ResultURL](Robokassa.NET.Example/Controllers/RobokassaTestController.cs) принимает POST-форму. Состояние заказа хранится в памяти одного процесса. В своём магазине сохраняйте состояние в базе данных и подтверждайте уведомление после фиксации транзакции.

### Тесты

```sh
dotnet test Robokassa.NET.sln
```

HTTP-тесты запускают пример ASP.NET Core с фиктивными настройками магазина и проверяют обработку уведомлений без обращения к Robokassa.
