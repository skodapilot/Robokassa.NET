# Robokassa.NET

#### Реализация платежей Robokassa с робочеками (фискализацией) на платформе .NET

Идентификатор NuGet-пакета этого форка [oldhowl/Robokassa.NET](https://github.com/oldhowl/Robokassa.NET) — `skodapilot.Robokassa.NET`.

### Установка

```sh
dotnet add package skodapilot.Robokassa.NET
```

Если проект использует оригинальный пакет `Robokassa.NET`, замените эту зависимость на пакет форка. В коде используйте пространства имён `Robokassa.NET`.

### Пример использования

1. Зарегистрируйте сервис через `services.AddRobokassa(shopName, password1, password2, isTestEnv: true)`.
2. Внедрите `IRobokassaService` и вызовите `GenerateAuthLink` для получения ссылки на оплату.
3. Реализуйте `ResultURL` и проверьте подпись через `IRobokassaPaymentValidator.CheckResult`. Передайте исходную строку `OutSum` и присутствующие поля `Shp_*`.
4. Сверьте номер и сумму с сохранённым заказом. Подтвердите оплату один раз и верните `OK{InvId}`. На повторное корректное уведомление верните то же подтверждение.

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

Если система налогообложения уже настроена в магазине, `new RobokassaReceiptRequest(items)` формирует чек без поля `sno`. Чтобы передать её в запросе, используйте конструктор с `SnoType`.

Для номеров счетов типа `long` используйте `RobokassaService.GeneratePaymentForm` или `GenerateAuthLink`. Адрес оплаты задаётся через `RobokassaOptions.PaymentEndpoint`. Если указать `SuccessUrl2` и `FailUrl2`, сервис включит эти адреса и выбранный для каждого из них метод (`GET` по умолчанию или `POST`) в запрос и подпись. [Документация переадресации](https://docs.robokassa.ru/ru/notifications-and-redirects.html)

Для собственной формы `RobokassaPaymentSignature.CreateStartSignature` принимает сумму, номер счёта, модификаторы и `Shp_*` в представлении для подписи. При проверке `ResultURL` можно передать исходную строку `InvId` в `RobokassaCallbackValidator.CheckResult`. Для браузерного уведомления `SuccessURL` есть `RobokassaCallbackValidator.CheckSuccess`, который использует пароль № 1.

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

Откройте корневую страницу по HTTPS-адресу из журнала запуска. Кнопка в [примере](https://github.com/skodapilot/Robokassa.NET/blob/master/Robokassa.NET.Example/Program.cs) отправит POST-форму для тестового заказа № 123 с двумя позициями чека. [Обработчик ResultURL](https://github.com/skodapilot/Robokassa.NET/blob/master/Robokassa.NET.Example/Controllers/RobokassaTestController.cs) принимает POST-форму. Состояние заказа хранится в памяти одного процесса. В своём магазине сохраняйте состояние в базе данных и подтверждайте уведомление после фиксации транзакции.

### ResultUrl2

В `RobokassaOptions.ResultUrl2` укажите адрес обработчика POST. Передайте настройки в `AddRobokassa(options, isTestEnv)` или в конструктор `RobokassaService`. Адрес участвует в подписи платежа. Robokassa отправляет `ResultUrl2` в рабочем режиме.

Загрузите [сертификат подписи Robokassa](https://docs.robokassa.ru/media/files/jwtsign.cer) из официальной документации и передайте его валидатору. Передавайте содержимое тела POST целиком, в формате compact JWS.

```csharp
var notification = RobokassaResultUrl2Validator.Validate(requestBody, trustedCertificate, shopName);
```

Валидатор проверяет RSA-подпись и идентификатор магазина. Перед сохранением `notification.OpKey` сопоставьте номер счёта, сумму и состояние операции с сохранённым заказом. Подтвердите обработанное уведомление ответом `OK{InvId}`. При ротации сертификата обновите экземпляр `trustedCertificate` в приложении.

При собственном разборе JWS, например для чтения дополнительных подписанных полей, вызовите `VerifySignature(requestBody, trustedCertificate)`. Метод возвращает подписанный текст. Проверку магазина, номера счёта и суммы в таком случае выполняет обработчик.

[Документация ResultUrl2](https://docs.robokassa.ru/ru/notifications-and-redirects.html#дополнительное-оповещение-об-оплате-на-resulturl2)

### Возвраты

Для создания заявки используется отдельный пароль № 3 магазина. Передайте клиенту `HttpClient`, настроенный без автоматических перенаправлений и повторов POST, и `Password3` из конфигурации сервера. JWT подписывается HS256 по умолчанию. Можно явно выбрать HS384 или HS512.

```csharp
var refunds = new RobokassaRefundClient(httpClient, password3);
var requestId = await refunds.CreateRefundAsync(new RobokassaRefundRequest(savedOpKey), cancellationToken);
var status = await refunds.GetStateAsync(requestId, cancellationToken);
```

Для частичного возврата укажите `refundSum`. Если требуется фискальный чек возврата, передайте `invoiceItems`. Сохраняйте `requestId` для проверки заявки. Для проверки статуса можно создать `RobokassaRefundClient` только с `HttpClient`. Отказ шлюза, в том числе с HTTP 200, возвращается как `RobokassaRefundException`. При неопределённом исходе POST сверяйте операцию перед повторной отправкой.

Для аудита методами `CreateRefundWithResponseAsync` и `GetStateWithResponseAsync` можно получить HTTP-статус и исходное тело вместе с проверенным результатом. При отказе API тело доступно в `RobokassaRefundException.ResponseBody`. Для собственного окружения адреса создания заявки и проверки статуса можно передать конструктору `RobokassaRefundClient`.

[Документация API возвратов](https://docs.robokassa.ru/ru/refund-api)

### Тесты

```sh
dotnet test Robokassa.NET.sln
```

Тесты проверяют подписи, сериализацию чека, форму ASP.NET Core, обработку уведомлений и запросы возвратов. Они используют локальный RSA-сертификат и подставной HTTP-обработчик для Refund API.

### Публикация на NuGet

Отправка нового тега `v1.2.0` или `v1.2.0-rc.1` запускает [workflow публикации](https://github.com/skodapilot/Robokassa.NET/actions/workflows/publish_nuget.yml). GitHub Actions собирает решение, прогоняет тесты и упаковывает библиотеку с версией из тега. Задание публикации получает временный ключ через OIDC для окружения `release`.

Перед первым автоматическим выпуском настройте [Trusted Publishing на NuGet.org](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing) под владельцем пакета.

| Поле | Значение |
| --- | --- |
| Владелец политики | `skodapilot` |
| Владелец репозитория | `skodapilot` |
| Репозиторий | `Robokassa.NET` |
| Файл workflow | `publish_nuget.yml` |
| Окружение | `release` |
| Шаблон ID пакета | `skodapilot.Robokassa.NET` |
| Область действия | Публикация новых версий существующего пакета |

NuGet.org отклонит загрузку, если версия из тега уже опубликована.
