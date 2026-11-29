# OrderProject

Учебный проект на ASP.NET Core 10: заказы и доставка. EF Core, PostgreSQL, Ocelot, RabbitMQ, MassTransit 8, FluentValidation и Ardalis.Specification.

Orders сохраняет заказ и событие через Transactional Outbox. Событие отправляется в RabbitMQ, Delivery получает его и сохраняет заявку на доставку в своей БД.

## Запуск через Docker

Нужен запущенный Docker Desktop с Linux-контейнерами. Локально устанавливать .NET для этого запуска не нужно. Все команды выполняются из корня репозитория, рядом с compose.yaml.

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

Первая команда проверяет конфигурацию без вывода значений переменных.

### 3. Дождаться готовности

~~~bash
docker compose ps -a
docker compose logs -f order-service delivery-service api-gateway keycloak
~~~

Миграции применяются автоматически при старте обоих API. В логах Delivery дождаться подключения MassTransit к очередям `delivery-orders` и `delivery-orders-recovery`. Ctrl+C завершает просмотр логов, но не останавливает контейнеры.

Перед первым POST дождаться запуска Delivery и появления очереди delivery-orders в RabbitMQ: события, опубликованные до создания очереди и её привязок, не сохраняются для будущего consumer.

Открыть [настройки realm order-project](http://localhost:8180/realms/order-project/.well-known/openid-configuration). Когда Keycloak готов, страница вернёт JSON с полем `issuer`. Запросы к заказам и доставкам через Gateway без токена вернут `401`.

## Адреса

| Компонент | С компьютера | Внутри Docker |
| --- | --- | --- |
| Gateway | http://localhost:8989 | api-gateway:8080 |
| Keycloak | http://localhost:8180 | keycloak:8080 |
| Orders API | Через gateway | order-service:8080 |
| Delivery API | Через gateway | delivery-service:8080 |
| PostgreSQL | localhost:5433 | db:5432 |
| RabbitMQ AMQP | localhost:5672 | rabbitmq:5672 |
| RabbitMQ Management | http://localhost:15672 | rabbitmq:15672 |

HTTP-порты Orders и Delivery наружу не опубликованы. Оба API доступны через gateway.

На чистом томе PostgreSQL создаёт `db_orders` для заказов и Outbox и `keycloak_db` для Keycloak. Миграции Delivery создают базу `db_delivery` при первом запуске. [Скрипт инициализации](db-init/create-databases.sql)

Вход в [панель RabbitMQ](http://localhost:15672) — RABBITMQ_USERNAME и RABBITMQ_PASSWORD из .env.

## Keycloak и вход через Postman

При первом запуске Keycloak импортирует realm `order-project`, клиент `orders-postman` и двух тестовых пользователей. У `customer1` роль `customer`, у `courier1` — `courier`. Пароль каждого пользователя указан в его записи в `users → credentials → value`. Для входа в админку используются `KEYCLOAK_ADMIN_USERNAME` и `KEYCLOAK_ADMIN_PASSWORD` из `.env`. [Файл realm с тестовыми пользователями](docker/keycloak/order-project-realm.json) · [Админка](http://localhost:8180/admin/)

В Postman открыть запрос, выбрать **Authorization → OAuth 2.0 → Configure New Token** и заполнить поля.

| Поле | Значение |
| --- | --- |
| Grant Type | Authorization Code (With PKCE) |
| Authorize using browser | Снять галочку, чтобы задать Callback URL вручную |
| Callback URL | `https://oauth.pstmn.io/v1/browser-callback` |
| Auth URL | `http://localhost:8180/realms/order-project/protocol/openid-connect/auth` |
| Access Token URL | `http://localhost:8180/realms/order-project/protocol/openid-connect/token` |
| Client ID | `orders-postman` |
| Client Secret | Оставить пустым |
| Code Challenge Method | SHA-256 |
| Scope | `openid` |

Нажать **Get New Access Token**, войти как `customer1` и нажать **Use Token**. Отправить `GET http://localhost:8989/api/orders`. С действующим access token ожидается `200 OK`, с **No Auth** — `401 Unauthorized`. Если Postman показывает `Invalid parameter: redirect_uri`, сверить Callback URL с таблицей целиком, включая окончание `/browser-callback`.

Для проверки роли создать заказ и найти его доставку по инструкции ниже. Отправить `PATCH http://localhost:8989/api/deliveries/{deliveryId}/start` с токеном `customer1` — ожидается `403 Forbidden`. Получить новый токен под `courier1`, нажать **Use Token** и повторить запрос для той же доставки в статусе `Pending` — ожидается `200 OK` и статус `InTransit`. Маршруты `confirm` и `cancel` также требуют роль `courier`.

На существующем томе Keycloak пропускает импорт уже созданного realm. Если после обновления проекта в новом access token отсутствует `app_role`, сверить мапперы клиента `orders-postman` в админке с файлом realm. После изменения мапперов получить новый токен.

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

Ожидается 201 Created. Сохранить orderId из ответа.

Доставка создаётся асинхронно и может появиться чуть позже ответа на POST. В логах delivery-service будет «Создана доставка ... для заказа ...».

~~~http
GET http://localhost:8989/api/deliveries?page=1&pageSize=10
~~~

Для GET тело не нужно. Ответ содержит items, page, pageSize, totalCount и totalPages. Найти запись с orderId созданного заказа и взять её deliveryId:

~~~http
GET http://localhost:8989/api/deliveries/{deliveryId}
~~~

Ожидается 200 с объектом. Для несуществующего корректного GUID — 404. В пути передаётся ID доставки, а не заказа.

Статусы возвращаются числами. Новая доставка получает `Pending` (0). Операция `start` переводит её в `InTransit` (1), затем `confirm` — в `Delivered` (2). Из `Pending` или `InTransit` доставку можно отменить, тогда она получит `Cancelled` (3). Запрещённый переход возвращает `409 Conflict`.

## API

| Метод | Путь | Назначение |
| --- | --- | --- |
| GET | /api/orders?page=1&pageSize=10 | Страница заказов |
| GET | /api/orders/{id} | Заказ по ID |
| POST | /api/orders | Создать заказ |
| PUT | /api/orders/{id} | Изменить заказ |
| DELETE | /api/orders/{id} | Удалить заказ до резервирования доставки |
| GET | /api/deliveries?page=1&pageSize=10 | Страница доставок |
| GET | /api/deliveries/{id} | Доставка по ID |
| PATCH | /api/deliveries/{id}/start | Начать доставку |
| PATCH | /api/deliveries/{id}/confirm | Подтвердить завершение доставки |
| PATCH | /api/deliveries/{id}/cancel | Отменить доставку |

Для обоих списков page начинается с 1, pageSize — от 1 до 100. По умолчанию используются 1 и 10. Запросы с page=0 или pageSize=101 возвращают 400 с описанием ошибок.

Примеры операций с заказами: [docs/stage-1.md](docs/stage-1.md).

### Удаление заказа и резерв доставки

Новый заказ можно удалить, пока Delivery не получил резерв. Перед созданием доставки обработчик `OrderCreated` вызывает внутренний маршрут Orders `PUT /internal/orders/{id}/delivery-reservation`. Резерв и удаление проверяются в одной и той же строке заказа.

- Если удаление прошло первым, `DELETE` вернёт `204`. Когда обработчик получит событие из очереди, Orders ответит на запрос резерва кодом `404`. Обработчик завершится без создания доставки.
- Если резерв установлен первым, `DELETE` вернёт `409`, даже если доставка ещё не появилась в списке. Уже установленный резерв при повторном запросе возвращает `204`, поэтому после сбоя обработчик может продолжить создание доставки.

## RabbitMQ и Outbox

Orders использует EF Core Bus Outbox MassTransit: заказ и исходящее сообщение сохраняются одним SaveChangesAsync в одной транзакции. Фоновый отправитель публикует сообщение в RabbitMQ.

В Delivery также подключён EF Core Bus Outbox. Публикация событий об изменении `DeliveryStatus` запланирована на отдельный этап.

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

## Тесты

Для локального запуска нужен .NET SDK 10:

~~~bash
dotnet test OrderProject.sln
~~~

Отдельно:

~~~bash
dotnet test Orders.Application.Tests
dotnet test Deliveries.Application.Tests
~~~

Тесты используют xUnit, NSubstitute и FluentAssertions. Проверяются сценарии сервисов: создание, чтение, повторное создание доставки и валидация пагинации; в Orders также обновление, удаление и публикация события.

Docker для модульных тестов не нужен. Подмены не проверяют реальные SQL-запросы, транзакции Outbox и доставку RabbitMQ. Сценарии ручной проверки приведены выше.

## Структура

| Проекты | Содержимое |
| --- | --- |
| ApiGateway | Маршрутизация через Ocelot |
| Orders.Api, Deliveries.Api | Контроллеры, DI, запуск и обработка ошибок |
| Orders.Application, Deliveries.Application | Сервисы, модели, спецификации и интерфейсы репозиториев |
| Orders.Domain, Deliveries.Domain | Сущности и статусы |
| Orders.Infrastructure, Deliveries.Infrastructure | EF Core, репозитории, миграции; в Delivery также consumer |
| Orders.Contracts | Контракт OrderCreated |
| Common.Abstractions | Интерфейс публикации событий |
| Common.Messaging | Общий publisher через MassTransit |
| Common.Application | Пагинация и общие валидаторы |
| Orders.Application.Tests, Deliveries.Application.Tests | Модульные тесты |

## Если запуск не получается

- Проверить Docker Desktop и порты 8989, 8180, 5433, 5672, 15672.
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
