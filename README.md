# OrderProject

Учебный проект на ASP.NET Core 10: заказы и доставка. EF Core, PostgreSQL, Ocelot, RabbitMQ, MassTransit 8, FluentValidation и Ardalis.Specification.

Клиент обращается к API через Ocelot с токеном Keycloak. Orders сохраняет заказ, Deliveries создаёт доставку по событию из RabbitMQ и сообщает Orders об изменениях её статуса. Каждый сервис ведёт свою базу PostgreSQL. Путь запроса через HTTP, Outbox, RabbitMQ и EF Core виден в Jaeger, а связанные записи JSON-логов можно найти по одному TraceId.

## Запуск через Docker

Нужен Docker с Linux-контейнерами и Compose 2.30 или новее для хука `post_start` RabbitMQ. Локально устанавливать .NET для этого запуска не нужно. Все команды выполняются из корня репозитория, рядом с compose.yaml.

### 1. Создать .env

Если .env ещё нет, скопировать .env.example.

PowerShell:

~~~powershell
Copy-Item .env.example .env
~~~

Git Bash / Linux / macOS:

~~~bash
cp .env.example .env
~~~

Заполнить все шесть значений по примеру для локального запуска.

~~~dotenv
DB_USERNAME=orders_user
DB_PASSWORD=local_orders_password
RABBITMQ_USERNAME=orders_user
RABBITMQ_PASSWORD=local_rabbitmq_password
KEYCLOAK_ADMIN_USERNAME=admin
KEYCLOAK_ADMIN_PASSWORD=local_keycloak_password
~~~

.env не коммитится. Если файл уже есть, проверить его значения, не перезаписывая.

### 2. Собрать и запустить

~~~bash
docker compose config --quiet
docker compose up -d --build
~~~

Первая команда проверяет конфигурацию без вывода значений переменных. При первой сборке Docker скачивает образы .NET SDK и ASP.NET. Для повторного запуска готовых образов достаточно `docker compose up -d`. После изменения кода можно пересобрать отдельный сервис, например `docker compose up -d --build order-service`.

### 3. Дождаться готовности

~~~bash
docker compose ps -a
docker compose logs -f order-service delivery-service api-gateway keycloak
~~~

Миграции применяются автоматически при старте обоих API. В логах Delivery дождаться подключения MassTransit к очередям `delivery-orders` и `delivery-orders-recovery`. Ctrl+C завершает просмотр логов, но не останавливает контейнеры.

Перед первым POST убедиться, что оба сервиса подключились к RabbitMQ и появились очереди `delivery-orders`, `order-state`, `delivery-order-cancellations`, `delivery-order-cancellation-requests`, `order-scheduler` и `delivery-daily-reports`. События, опубликованные до создания очереди и её привязок, не сохраняются для будущего обработчика.

Открыть [настройки realm order-project](http://localhost:8180/realms/order-project/.well-known/openid-configuration). Когда Keycloak готов, страница вернёт JSON с полем `issuer`. Запросы к заказам и доставкам через Gateway без токена вернут `401`.

## Адреса

| Компонент | С компьютера | Внутри Docker |
| --- | --- | --- |
| Gateway | http://localhost:8989 | api-gateway:8080 |
| Keycloak | http://localhost:8180 | keycloak:8080 |
| Orders API | Через gateway | order-service:8080 |
| Delivery API | Через gateway | delivery-service:8080 |
| PostgreSQL | localhost:5433 | db:5432 |
| Jaeger UI | http://localhost:16686 | jaeger:16686 |
| OTLP | localhost:4317 (gRPC), localhost:4318 (HTTP) | jaeger:4317 (экспортеры API) |
| RabbitMQ AMQP | localhost:5672 | rabbitmq:5672 |
| RabbitMQ Management | http://localhost:15672 | rabbitmq:15672 |

HTTP-порты Orders и Delivery наружу не опубликованы. Оба API доступны через gateway.

На чистом томе PostgreSQL создаёт `db_orders` для заказов и Outbox и `keycloak_db` для Keycloak. Миграции Delivery создают базу `db_delivery` при первом запуске. [Скрипт инициализации](db-init/create-databases.sql)

Вход в [панель RabbitMQ](http://localhost:15672) — RABBITMQ_USERNAME и RABBITMQ_PASSWORD из .env.

## Регистрация и вход через Keycloak

При первом запуске Keycloak импортирует realm `order-project`, клиент `orders-postman` и трёх тестовых пользователей. У `customer1` роль `customer`, у `courier1` — `courier`, у `admin1` — `admin` для дашборда Hangfire. Пароль каждого пользователя указан в его записи в `users → credentials → value`. Для входа в админку используются `KEYCLOAK_ADMIN_USERNAME` и `KEYCLOAK_ADMIN_PASSWORD` из `.env`. [Файл realm с тестовыми пользователями](docker/keycloak/order-project-realm.json) · [Админка](http://localhost:8180/admin/)

### Настройка Postman

В Postman открыть запрос, выбрать **Authorization → OAuth 2.0 → Configure New Token** и заполнить поля.

| Поле | Значение |
| --- | --- |
| Grant Type | Authorization Code (With PKCE) |
| Authorize using browser | Включить для входа через браузер |
| Callback URL | `https://oauth.pstmn.io/v1/browser-callback` |
| Auth URL | `http://localhost:8180/realms/order-project/protocol/openid-connect/auth` |
| Access Token URL | `http://localhost:8180/realms/order-project/protocol/openid-connect/token` |
| Client ID | `orders-postman` |
| Client Secret | Оставить пустым |
| Code Challenge Method | SHA-256 |
| Scope | `openid` |

### Зарегистрировать покупателя

1. Нажать **Get New Access Token**. На странице входа Keycloak выбрать **Register**. Если браузер автоматически входит в прежний аккаунт, сначала выйти из него.
2. Заполнить форму и подтвердить регистрацию. Keycloak добавит пользователя в группу `/customers`. Участники группы наследуют роль `customer`. Роль `courier` назначает администратор.
3. Вернуться в Postman, нажать **Use Token** и отправить `GET http://localhost:8989/api/orders`. С действующим access token ожидается `200 OK`, с **No Auth** — `401 Unauthorized`.

Для входа с готовым аккаунтом на первом шаге ввести логин и пароль `customer1` или `courier1`. Если Postman показывает `Invalid parameter: redirect_uri`, сверить Callback URL с таблицей целиком, включая окончание `/browser-callback`.

### Права и автор заказа

Для проверки роли создать заказ и найти его доставку по инструкции ниже. Отправить `PATCH http://localhost:8989/api/deliveries/{deliveryId}/start` с токеном `customer1` — ожидается `403 Forbidden`. Получить новый токен под `courier1`, нажать **Use Token** и повторить запрос для той же доставки в статусе `Pending` — ожидается `200 OK` и статус `InTransit`. Маршруты `confirm` и `cancel` также требуют роль `courier`.

Gateway проверяет подпись, издателя и аудиторию `orders-api` в access token. Для управления доставкой Ocelot проверяет роль `courier` в поле `app_role`. Операции с заказами доступны и покупателю, и курьеру. Проверки владельца заказа сейчас нет.

При `POST /api/orders` Gateway удаляет присланный клиентом заголовок `X-User-Id` и заполняет его значением `sub` из проверенного токена. Orders сохраняет этот ID в `AuthorId`. Поля `customerName` и `customerEmail` берутся из тела запроса. У двух заказов одного пользователя разные `OrderId` и одинаковый `AuthorId`.

### Если ссылка Register отсутствует

Регистрация, группы, роли и клиент настроены в одном [файле realm](docker/keycloak/order-project-realm.json). Compose подключает его к Keycloak при запуске. Если realm `order-project` уже есть в PostgreSQL, Keycloak пропускает импорт даже после пересборки образов.

Чтобы включить регистрацию в существующем realm и сохранить данные, открыть [админку Keycloak](http://localhost:8180/admin/), выбрать `order-project` и выполнить три шага.

1. В **Realm settings → Login** включить **User registration**.
2. В **Groups** создать группу `customers`, если её ещё нет, и через **Role mapping** назначить ей роль realm `customer`.
3. В **Realm settings → User registration → Default groups** добавить `/customers`.

Если в новом access token отсутствует `app_role`, сверить мапперы клиента `orders-postman` с файлом realm. После изменения ролей или мапперов получить новый токен.

## Проверка заказа и доставки

В Postman выбрать токен покупателя, метод POST и **Body → raw → JSON**.

~~~http
POST http://localhost:8989/api/orders
Content-Type: application/json

{
  "customerName": "Test",
  "customerEmail": "test@example.com",
  "totalAmount": 1500
}
~~~

Ожидается `201 Created`. Поле `authorId` возвращается прямо в JSON-ответе и совпадает с `sub` покупателя в токене (при обращении к `Orders` напрямую без заголовка `X-User-Id` возвращается `401 Unauthorized`). Сохранить `orderId` из ответа. Для дополнительной проверки в базе `db_orders` можно выполнить запрос:

~~~sql
SELECT "OrderId", "AuthorId"
FROM "Orders"
WHERE "OrderId" = '<orderId>';
~~~

Для заказов, созданных до миграции `AddOrderAuthorId`, в этом поле будет нулевой GUID.

Доставка создаётся асинхронно и может появиться чуть позже ответа на POST. В логах delivery-service будет «Создана доставка ... для заказа ...».

~~~http
GET http://localhost:8989/api/deliveries?page=1&pageSize=10
~~~

Для GET тело не нужно. Ответ содержит items, page, pageSize, totalCount и totalPages. Найти запись с orderId созданного заказа и взять её deliveryId:

~~~http
GET http://localhost:8989/api/deliveries/{deliveryId}
~~~

В пути передаётся ID доставки. Deliveries читает доставку, затем по её `OrderId` вызывает `GetOrderById` в Orders по HTTP/2 на внутреннем адресе `http://order-service:8081`. В ответе `200` поле `status` содержит статус доставки, а `orderStatus` и `orderTotalAmount` — статус и сумму заказа строками. Для отсутствующей доставки API возвращает `404`, при ошибке связи `Unavailable` — `503`, при истечении трёхсекундного дедлайна — `504`. [Контракт gRPC](Orders.Contracts/Protos/orders.proto)

Статусы возвращаются числами. Новая доставка получает `Pending` (0). Операция `start` переводит её в `InTransit` (1), затем `confirm` — в `Delivered` (2). Из `Pending` или `InTransit` доставку можно отменить, тогда она получит `Cancelled` (3). Запрещённый переход возвращает `409 Conflict`.

## API

| Метод | Путь | Назначение |
| --- | --- | --- |
| GET | /api/orders?page=1&pageSize=10 | Страница заказов |
| GET | /api/orders/{id} | Заказ по ID |
| POST | /api/orders | Создать заказ |
| PUT | /api/orders/{id} | Изменить заказ (`200`), для `Delivered`/`Cancelled`/`CancellationRequested` — `409` |
| PATCH | /api/orders/{id}/cancel | Отменить заказ: `204` (`Created`/`Cancelled`), `202` (`InDelivery`/`CancellationRequested`), `409` (`Delivered`) |
| GET | /api/deliveries?page=1&pageSize=10 | Страница доставок |
| GET | /api/deliveries/{id} | Доставка по ID |
| PATCH | /api/deliveries/{id}/start | Начать доставку |
| PATCH | /api/deliveries/{id}/confirm | Подтвердить завершение доставки |
| PATCH | /api/deliveries/{id}/cancel | Отменить доставку |

Для обоих списков page начинается с 1, pageSize — от 1 до 100. По умолчанию используются 1 и 10. Запросы с page=0 или pageSize=101 возвращают 400 с описанием ошибок.

Примеры операций с заказами: [docs/stage-1.md](docs/stage-1.md).

## События доставки и статус заказа

Заказ и доставка имеют отдельные статусы. HTTP-ответ подтверждает изменение в сервисе, который обработал запрос. Второй сервис обновляет свою запись после получения события.

| Действие | Событие / команда | Результат в другом сервисе |
| --- | --- | --- |
| Создать заказ в статусе `Created` (0) | `OrderCreated` | Deliveries создаёт доставку в статусе `Pending` (0) |
| Начать доставку | `DeliveryStarted` | Сага переводит заказ в `InDelivery` (1) и снимает таймаут старта |
| Подтвердить доставку в пути | `DeliveryCompleted` | Сага переводит заказ в `Delivered` (2) |
| Отменить доставку | `DeliveryCancelled` | Сага переводит заказ в `Cancelled` (3) |
| Отменить заказ в `Created` | `OrderCancelled` | Заказ сразу становится `Cancelled` (`204`), Deliveries отменяет/запоминает отмену |
| Запросить отмену заказа в `InDelivery` | `OrderCancellationRequested` → `CancelDeliveryForOrder` | Заказ переходит в `CancellationRequested` (4, `202`), сага отправляет `CancelDeliveryForOrder` в Deliveries и ждёт `DeliveryCancelled` (`Cancelled`) или `DeliveryCompleted` (`Delivered`) |

**Проверка завершения доставки**

1. Создать заказ и сохранить его `orderId`. Найти соответствующий `deliveryId` в списке доставок.
2. С токеном `courier1` вызвать `PATCH /api/deliveries/{deliveryId}/start`. Дождаться `status: 1` в ответе на `GET /api/orders/{orderId}`.
3. Вызвать `PATCH /api/deliveries/{deliveryId}/confirm`. После обработки события заказ получит `status: 2`. Попытка отмены или обновления (`PUT`) этого заказа вернёт `409 Conflict`.

**Проверка отмены**

1. **Отмена до старта доставки (`Created`):** создать заказ, дождаться доставки в статусе `Pending` и вызвать `PATCH /api/orders/{orderId}/cancel`. Ответ — `204 No Content`, заказ получает статус `3` (`Cancelled`), затем после обработки `OrderCancelled` доставка также становится `3`. Повторная отмена вернёт `204` без второго события.
2. **Двухфазная отмена в доставке (`InDelivery` через сагу):** на другом заказе перевести доставку в `InTransit`, дождаться `status: 1` у заказа и вызвать `PATCH /api/orders/{orderId}/cancel`. Ответ — `202 Accepted`, заказ и сага переходят в `CancellationRequested` (`status: 4`). Сага отправляет команду `CancelDeliveryForOrder` в Deliveries; Deliveries отменяет доставку и возвращает `DeliveryCancelled`, после чего сага переводит заказ в `Cancelled` (`status: 3`). Если к этому моменту курьер уже успел вручить заказ (`Delivered`), Deliveries отвечает `DeliveryCompleted`, и сага переводит заказ в `Delivered` (`status: 2`).
3. **Гонка и идемпотентность:** если `DeliveryCompleted` пришёл в сагу раньше `OrderCancellationRequested`, сага в состоянии `Delivered` выполняет компенсацию и возвращает статус заказа в `Delivered`. Повторный `PATCH .../cancel` для `CancellationRequested` возвращает `202` без повторного события; для отсутствующего заказа — `404`. Чтобы проверить отмену со стороны курьера, вызвать `PATCH /api/deliveries/{deliveryId}/cancel` и дождаться статуса `3` у заказа.

Если отмена приходит раньше создания доставки, Deliveries запоминает `OrderId` в `CancelledDeliveryOrder` и при получении `OrderCreated` пропускает создание. Сага хранит своё состояние в таблице `OrderStates` базы `db_orders`. При создании заказа она планирует через Hangfire таймаут `DeliveryStartTimeout` на пять минут. Если к этому моменту заказ ещё в `Created`, сага отменяет заказ и публикует `OrderCancelled`. При старте доставки или отмене заказа в `Created` запланированный таймаут снимается через `Unschedule`.

## Hangfire и суточный отчёт

Hangfire хранит задачи в схеме `hangfire` базы `db_orders`. Для доступа к [дашборду через Gateway](http://localhost:8989/hangfire/) передавайте Bearer-токен пользователя `admin1` в запросах страницы и её ресурсов. Токен можно получить по инструкции для Postman выше. Запрос без токена возвращает `401`, с ролью `courier` или `customer` — `403`.

Задача `daily-delivery-report` запускается ежедневно в **00:05 UTC**. Orders отправляет команду `GenerateDailyDeliveryReport` с датой предыдущих суток в RabbitMQ. Deliveries выбирает доставки по `FinishedAt` от начала этих суток включительно до начала следующих и пишет одну запись в структурированный лог.

| Поле лога | Значение |
| --- | --- |
| `ReportDate` | Отчётная дата в UTC |
| `DeliveredCount`, `CancelledCount` | Число вручений и отмен за эти сутки |
| `AverageDeliveryTime` | Среднее время от создания до вручения для доставленных заказов. При отсутствии вручений — `null` |

Для проверки откройте **Recurring Jobs**, выберите `daily-delivery-report` и нажмите **Trigger now**. Дата отчёта при ручном запуске также будет вчерашней. Проверьте результат в Deliveries:

~~~bash
docker compose logs --since 5m delivery-service | rg 'Отчет по'
~~~

Например, два вручения за 20 и 40 минут и одна отмена дадут счётчики `2` и `1` и среднее `00:30:00`. При пустой выборке оба счётчика равны нулю. Исторические строки с пустым `FinishedAt` в выборку не входят. Статус `Succeeded` в Hangfire подтверждает отправку команды из Orders. Запись в логе Deliveries подтверждает расчёт отчёта.

## RabbitMQ и Outbox

Orders использует EF Core Bus Outbox MassTransit: заказ и исходящее сообщение сохраняются одним SaveChangesAsync в одной транзакции. Фоновый отправитель публикует сообщение в RabbitMQ.

В Deliveries изменение статуса через HTTP и исходящее событие сохраняются в одной транзакции через EF Core Bus Outbox. Для входящих сообщений на следующих очередях включён EF Consumer Outbox с Inbox для защиты от повторной обработки.

| Очередь | События / команды |
| --- | --- |
| `order-state` | События заказа и доставки, запросы отмены `OrderCancellationRequested`, таймаут саги |
| `delivery-orders` | `OrderCreated` |
| `delivery-order-cancellations` | `OrderCancelled` |
| `delivery-order-cancellation-requests` | `CancelDeliveryForOrder` (команда от саги на отмену доставки) |
| `delivery-daily-reports` | `GenerateDailyDeliveryReport` |

На всех рабочих очередях (`order-state`, `order-scheduler`, `delivery-orders`, `delivery-order-cancellations`, `delivery-order-cancellation-requests`, `delivery-daily-reports`) включены повторы `UseMessageRetry` с интервалами 1 и 5 секунд. При обработке отмены заказа Deliveries сохраняет отметку об отмене и обновляет активную доставку в транзакции consumer.

Лог «Подготовлено событие OrderCreated» появляется до сохранения. Он не подтверждает коммит или отправку в брокер. Ответ 201 означает сохранение заказа и сообщения Outbox, но не завершение обработки в Delivery.

Delivery получает событие из очереди delivery-orders. Повтор для уже сохранённого OrderId пропускается. Уникальный индекс запрещает две доставки для одного заказа. Отдельная обработка конфликта при одновременном создании пока не реализована.

### Повторная обработка OrderCreated

При запуске Compose загружает описание очереди восстановления и применяет политику RabbitMQ `delivery-orders-retry`. [Описание очереди](docker/rabbitmq/retry.json) · [Настройка политики](compose.yaml)

1. Если обработка в `delivery-orders` завершилась ошибкой, MassTransit повторяет попытку через 1 секунду. При следующей ошибке он ждёт ещё 5 секунд и пробует снова.
2. Если оба повтора завершились ошибкой, MassTransit перемещает сообщение в `delivery-orders_error`. С момента попадания в эту очередь отсчитываются 5 минут (TTL). Затем RabbitMQ пересылает сообщение в `delivery-orders-recovery`.
3. Delivery обрабатывает сообщение из `delivery-orders-recovery` один раз. Если ошибка повторяется, сообщение остаётся в `delivery-orders-recovery_error` для разбора. На этом автоматические попытки заканчиваются.

При проверке с временно недоступной `db_delivery` базу восстановили до истечения TTL. Отложенная попытка создала ровно одну доставку для заказа. Во втором сценарии база была недоступна и во время отложенной попытки. Сообщение с исходным `OrderId` осталось в `delivery-orders-recovery_error`, а доставка не появилась.

### Проверка Outbox

Выполнять после успешного запуска всей системы и создания очереди Delivery.

1. Остановить брокер:

   ~~~bash
   docker compose stop rabbitmq
   ~~~

2. Создать новый заказ. Ожидается 201: заказ сохраняется, доставка пока не создаётся.

3. В SQL-клиенте подключиться к db_orders на localhost:5433:

   ~~~sql
   SELECT "SequenceNumber", "MessageId", "Body"
   FROM "OutboxMessage"
   ORDER BY "SequenceNumber";
   ~~~

4. Вернуть брокер:

   ~~~bash
   docker compose start rabbitmq
   ~~~

5. Дождаться восстановления подключения. Сообщение должно уйти из Outbox, доставка — появиться в Delivery. Повторять POST не нужно.

Пока брокер выключен, ошибки подключения и таймауты отправки ожидаемы. Пустой Outbox при работающем брокере нормален: отправленные сообщения удаляются.

### Проверка накопления сообщений

После того как очередь delivery-orders уже создана:

~~~bash
docker compose stop delivery-service
~~~

Создать заказ и снова запустить Delivery:

~~~bash
docker compose start delivery-service
docker compose logs -f delivery-service
~~~

Ожидается обработка накопленного сообщения и создание доставки.

## Трассировка и JSON-логи

Все три API отправляют трассировки OpenTelemetry в Jaeger по OTLP/gRPC. Инструментация ASP.NET Core и HttpClient записывает HTTP-вызовы, MassTransit — отправку и получение сообщений, EF Core — обращения к PostgreSQL. Serilog выводит в консоль по одному JSON-объекту на запись.

1. Отправить через Gateway авторизованный `POST /api/orders` и сохранить `orderId`. Дождаться создания доставки.
2. Открыть [Jaeger](http://localhost:16686), выбрать сервис `ApiGateway`, нажать **Find Traces** и открыть последний POST. В трассе видны HTTP-запрос в Orders, отправка `OrderCreated` через Outbox, получение в `delivery-orders`, обработка сагой и SQL-команды обеих баз. При необходимости обновить поиск через несколько секунд.
3. Скопировать Trace ID и подставить вместо `TRACE_ID` в команду для своего терминала.

Git Bash / Linux / macOS

~~~bash
docker compose logs --no-log-prefix --since=10m api-gateway order-service delivery-service | grep -F 'TRACE_ID'
~~~

PowerShell

~~~powershell
docker compose logs --no-log-prefix --since=10m api-gateway order-service delivery-service | Select-String -SimpleMatch 'TRACE_ID'
~~~

Поле `@tr` содержит общий идентификатор, а `ServiceName` показывает источник записи. Для одного заказа в выборке должны быть запрос Gateway, обработка в Orders и запись «Создана доставка» в Deliveries с тем же `orderId`.

## Тесты

Для локального запуска нужен .NET SDK 10 (для интеграционных тестов также нужен запущенный Docker):

~~~bash
dotnet test OrderProject.sln
~~~

Отдельно:

~~~bash
dotnet test Orders.Application.Tests
dotnet test Deliveries.Application.Tests
dotnet test OrderProject.IntegrationTests
~~~

- **Модульные тесты** (`Orders.Application.Tests`, `Deliveries.Application.Tests`) используют xUnit, NSubstitute и FluentAssertions и не требуют Docker. Проверяют создание/чтение/пагинацию, `AuthorId`, запрет обновления финальных и отменяемых заказов, немедленную и двухфазную отмену, все разрешённые и запрещённые переходы статусов доставки, `FinishedAt` и обработку запросов отмены.
- **Интеграционные тесты** (`OrderProject.IntegrationTests`) используют xUnit, FluentAssertions, `Testcontainers.PostgreSql` (`postgres:15-alpine`) и MassTransit `TestHarness` с реальными миграциями EF Core, Outbox/Inbox, сагой `OrderStateMachine` и консьюмерами `Deliveries`. Проверяют работу с реальной PostgreSQL (`FOR UPDATE`, `pg_advisory_xact_lock`, `ExecuteUpdateAsync`), доставку сообщений через EF Core Outbox, полный жизненный цикл саги, двухфазную отмену `CancellationRequested`, компенсацию при гонке с `DeliveryCompleted`, таймаут старта доставки и обработку гонок/дублей в `Deliveries`.

## Структура

| Проекты | Содержимое |
| --- | --- |
| ApiGateway | Маршрутизация через Ocelot |
| Orders.Api, Deliveries.Api | Контроллеры, DI, запуск и обработка ошибок |
| Orders.Application, Deliveries.Application | Сервисы, модели, спецификации и интерфейсы репозиториев |
| Orders.Domain, Deliveries.Domain | Сущности и статусы |
| Orders.Infrastructure, Deliveries.Infrastructure | EF Core, репозитории, миграции, сага и обработчики событий |
| Orders.Contracts | Контракты событий и команд (`OrderCreated`, `OrderCancelled`, `OrderCancellationRequested`, `CancelDeliveryForOrder`, события доставки, отчёты, gRPC) |
| Common.Abstractions | Интерфейс публикации событий |
| Common.Messaging | Общий publisher через MassTransit |
| Common.Application | Пагинация и общие валидаторы |
| Orders.Application.Tests, Deliveries.Application.Tests | Модульные тесты |
| OrderProject.IntegrationTests | Интеграционные тесты с PostgreSQL (Testcontainers) и шиной MassTransit |

## Если запуск не получается

- Проверить Docker Desktop и порты 8989, 8180, 5433, 5672, 15672, 16686, 4317 и 4318.
- Проверить наличие .env и заполнение всех шести переменных.
- Если Keycloak сообщает `database "keycloak_db" does not exist`, том PostgreSQL мог быть создан до добавления Keycloak. Создать в нём базу `keycloak_db` командой SQL `CREATE DATABASE keycloak_db;` и выполнить `docker compose up -d keycloak`.
- Посмотреть состояние контейнеров и ошибки:

  ~~~bash
  docker compose ps -a
  docker compose logs --tail 100 order-service delivery-service api-gateway keycloak db rabbitmq
  ~~~

- После изменения переменных Compose выполнить docker compose up -d с нужным именем сервиса. Обычный restart не обновляет окружение контейнера.
- Ошибка ConnectionString property has not been initialized означает отсутствие настройки подключения. Для Orders ключ — ConnectionStrings__OrdersDb, для Delivery — ConnectionStrings__DeliveryDb.
- Изменение паролей в .env не меняет пользователей в уже инициализированных PostgreSQL и RabbitMQ. Для существующих volumes использовать прежние учётные данные.
- Если gateway сразу после старта возвращает ошибку, дождаться готовности обоих API и повторить запрос.
- Если терминал не находит dotnet, проверить установку .NET SDK 10 и PATH. Для запуска через Docker локальный dotnet не нужен.

Остановка:

~~~bash
docker compose down
~~~

Данные сохраняются в Docker volumes. Не добавлять -v, если нужно сохранить заказы, доставки и данные RabbitMQ.
