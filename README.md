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

### Алгоритм подписи

Выберите алгоритм, установленный в технических настройках магазина. Поддерживаются `MD5`, `SHA1`, `SHA256`, `SHA384` и `SHA512`. Существующий вызов `AddRobokassa` использует MD5. Чтобы настроить другой алгоритм для запуска оплаты и `ResultURL`, передайте его при регистрации.

```csharp
using Robokassa.NET.Enums;

services.AddRobokassa(shopName, password1, password2,
    isTestEnv: true, hashAlgorithm: RobokassaHashAlgorithm.Sha256);
```

### Чек через POST

Внедрите `IRobokassaPaymentFormService` и вызовите `GeneratePaymentForm(totalAmount, invoiceId, receipt)`. Укажите `ActionUrl` в атрибуте `action` формы, `method="post"` и выведите пары из `Fields` как скрытые поля. HTML-шаблон экранирует имена и значения полей, а браузер кодирует их при отправке. Поле `Receipt` уже содержит URL-кодированный JSON, который участвовал в подписи.

Конструктор `ReceiptOrderItem` принимает `sum`, итог позиции за всё количество. `ReceiptOrderItem.FromCost` принимает `cost`, цену за единицу, и вычисляет итог умножением на `quantity`. В одном чеке можно использовать оба варианта. Если указаны оба поля, `sum` задаёт итог позиции с учётом скидок. `receipt.TotalPrice` складывает суммы позиций.

[Интерфейс оплаты Robokassa](https://docs.robokassa.ru/ru/pay-interface.html) · [Фискализация и формат чека](https://docs.robokassa.ru/ru/fiscalization.html)

### Пример ASP.NET Core

Установите .NET 10 SDK. Задайте настройки своего тестового магазина через переменные окружения `RobokassaOptions__ShopName`, `RobokassaOptions__Password1` и `RobokassaOptions__Password2`. Если магазин подписывает запросы алгоритмом, отличным от MD5, задайте `RobokassaOptions__HashAlgorithm`, например `SHA256`. Установите следующие адреса на публичном HTTPS-хосте:

| Настройка | Метод | Путь |
| --- | --- | --- |
| ResultURL | POST | `/paymentResult` |
| SuccessURL | GET | `/shop/paymentResult/success` |
| FailURL | GET | `/shop/paymentResult/fail` |

```sh
dotnet run --project Robokassa.NET.Example
```

Откройте корневую страницу по HTTPS-адресу из журнала запуска. Кнопка в [примере](Robokassa.NET.Example/Program.cs) отправит POST-форму для тестового заказа № 123 с двумя позициями чека. [Обработчик ResultURL](Robokassa.NET.Example/Controllers/RobokassaTestController.cs) принимает POST-форму. Состояние заказа хранится в памяти одного процесса. В своём магазине сохраняйте состояние в базе данных и подтверждайте уведомление после фиксации транзакции.

### Тесты

```sh
dotnet test Robokassa.NET.sln
```

Тесты проверяют подписи, сериализацию чека, форму ASP.NET Core и обработку уведомлений с фиктивными настройками магазина.
