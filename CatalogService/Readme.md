# CatalogService

Сервис хранения и предоставления каталога объектов (фильмы, аниме, игры, книги и др.).

## Содержание

- [Назначение](#назначение)
- [Авторизация](#авторизация)
- [Формат ошибок](#формат-ошибок)
- [Публичные эндпоинты](#публичные-эндпоинты)
- [Внутренние эндпоинты](#внутренние-эндпоинты)

## Назначение

Основные функции:

- получение списка категорий;
- поиск объектов каталога;
- получение подробной информации об объекте;
- импорт фильмов, аниме, игр и книг из внешних источников;
- приём пользовательских заявок на добавление объектов;
- предоставление объектов другим микросервисам;
- обработка решений модерации.

## Авторизация

Используются два типа авторизации.

### Пользовательская

Для работы с пользовательскими заявками требуется Bearer access token:

```
Authorization: Bearer <user_access_token>
```

Токен проверяется через `UserService` (introspection). Если заголовок отсутствует, имеет неверный формат (схема отлична от `Bearer` или пустой параметр), токен неактивен либо в ответе отсутствует `UserId`, возвращается `401 Unauthorized` с кодом `UNAUTHORIZED`.

### Внутренняя

Для взаимодействия между микросервисами используются отдельные токены из `InternalServiceOptions`:

- `CommunityServiceToken`;
- `CollectionServiceToken`;
- `ModerationServiceToken`.

```
Authorization: Bearer <service_token>
```

Проверка выполняется точным сравнением (`StringComparison.Ordinal`) после проверки схемы `Bearer` (без учёта регистра). При неверном, пустом или отсутствующем служебном токене возвращается `401 Unauthorized` с кодом `UNAUTHORIZED`.

## Формат ошибок

Ошибки контроллеров, автоматической валидации `[ApiController]` (через `InvalidModelStateResponseFactory`) и бизнес-логики (`ErrorResponseFactory` / `ApiException`) возвращаются в едином формате `ErrorResponseDto`:

```json
{
  "error": {
    "code": "ILLEGAL_ARGUMENT_VALUE",
    "message": "Некорректное значение limit",
    "fields": {
      "limit": "Значение должно быть от 1 до 100"
    }
  },
  "request_id": "0HN5..."
}
```

- `error.code` — машинно-читаемый код ошибки;
- `error.message` — текстовое описание ошибки;
- `error.fields` — словарь ошибок по конкретным полям (для ошибок, не привязанных к конкретному полю, равен `null`);
- `request_id` — идентификатор запроса (`HttpContext.TraceIdentifier`).

Пример ответа при ошибке валидации модели (`400 VALIDATION_ERROR`):

```json
{
  "error": {
    "code": "VALIDATION_ERROR",
    "message": "Ошибка валидации входных данных",
    "fields": {
      "category_id": "ID категории должен быть больше нуля"
    }
  },
  "request_id": "0HN5..."
}
```

## Публичные эндпоинты

### 1. Получить список категорий

```
GET /catalog/categories
```

Авторизация не требуется.

**Ответ:** `200 OK` (`CategoriesResponseDto`)

```json
{
  "items": [
    {
      "id": 1,
      "name": "Фильмы",
      "capabilities": {
        "supportsStatus": false,
        "allowedStatuses": []
      }
    },
    {
      "id": 2,
      "name": "Аниме",
      "capabilities": {
        "supportsStatus": true,
        "allowedStatuses": ["planned", "watching", "completed"]
      }
    }
  ]
}
```

Поля элемента `items`:

- `id` — идентификатор категории;
- `name` — название категории;
- `capabilities.supportsStatus` — поддерживает ли категория пользовательские статусы;
- `capabilities.allowedStatuses` — список допустимых статусов.

### 2. Поиск объектов каталога

```
GET /catalog/objects?q={q}&category_id={category_id}&limit={limit}&cursor={cursor}
```

Авторизация не требуется.

| Параметр      | Тип    | Обязательный | Описание                                            |
| ------------- | ------ | ------------ | --------------------------------------------------- |
| `q`           | string | Нет          | Поисковая строка                                    |
| `category_id` | int    | Нет          | Фильтр по категории                                 |
| `limit`       | int    | Нет          | Количество элементов на странице, по умолчанию `20` |
| `cursor`      | int    | Нет          | Смещение (курсор) для пагинации, по умолчанию `0`   |

Ограничения:

- `q` и `category_id` нельзя использовать одновременно;
- `category_id` должен быть больше `0`;
- `limit` должен быть от `1` до `100`;
- `cursor` должен быть не меньше `0`;
- поисковая строка после удаления пробелов должна содержать минимум 2 символа.

**Ответ:** `200 OK` (`ObjectsResponseDto`)

```json
{
  "items": [
    {
      "id": 42,
      "title": "Интерстеллар",
      "categoryId": 1,
      "imageUrl": "[https://storage.example/image](https://storage.example/image)",
      "ratingSummary": {
        "average": 8.5,
        "count": 120
      },
      "ratingSummaryStatus": "available"
    }
  ],
  "nextCursor": 20
}
```

Поля ответа:

- `items` — список превью объектов каталога (`ObjectPreviewDto`);
- `nextCursor` — значение `cursor` для следующей страницы (`cursor + limit`), либо `null`, если элементов больше нет.

Если по запросу ничего не найдено, возвращается `{ "items": [], "nextCursor": null }` без обращения к `CollectionService`.

Поля элемента `items`:

- `id` — ID объекта;
- `title` — название;
- `categoryId` — ID категории;
- `imageUrl` — временная ссылка на изображение (или `null`, если изображения нет);
- `ratingSummary` — сводка пользовательских оценок;
- `ratingSummaryStatus` — состояние получения рейтинга (`available` или `unavailable`).

Если `CollectionService` недоступен (`HttpRequestException` или `TaskCanceledException`), объект всё равно возвращается, но:

```json
{
  "ratingSummary": null,
  "ratingSummaryStatus": "unavailable"
}
```

Если сервис доступен, но оценок нет:

```json
{
  "ratingSummary": {
    "average": null,
    "count": 0
  },
  "ratingSummaryStatus": "available"
}
```

> Ссылки на изображения — временные presigned URL со сроком действия 15 минут.

**Возможные ошибки:**

| HTTP | Код                      | `error.fields`                  | Причина                                                                      |
| ---- | ------------------------ | ------------------------------- | ---------------------------------------------------------------------------- |
| 400  | `VALIDATION_ERROR`       | поля с ошибкой                  | Ошибка привязки типов query-параметров (`category_id`, `limit` или `cursor`) |
| 400  | `CONFLICTING_FILTERS`    | `q`, `category_id`              | Одновременно переданы `q` и `category_id`                                    |
| 400  | `ILLEGAL_ARGUMENT_VALUE` | `category_id`, `limit`, `cursor`| Некорректный `category_id`, `limit` или `cursor`                             |
| 400  | `QUERY_TOO_SHORT`        | `q`                             | Поисковая строка короче двух символов                                        |

### 3. Получить объект по ID

```
GET /catalog/objects/{id}
```

Авторизация не требуется. `id` — ID объекта каталога, должен быть больше `0`.

**Ответ:** `200 OK` (`CatalogObjectDto`)

```json
{
  "id": 42,
  "title": "Интерстеллар",
  "description": "Фантастический фильм",
  "categoryId": 1,
  "imageUrl": "[https://storage.example/image](https://storage.example/image)",
  "ratingSummary": {
    "average": 8.5,
    "count": 120
  },
  "ratingSummaryStatus": "available"
}
```

Поведение `imageUrl`, `ratingSummary` и `ratingSummaryStatus` аналогично `GET /catalog/objects`.

**Возможные ошибки:**

| HTTP | Код                      | `error.fields` | Причина                                  |
| ---- | ------------------------ | -------------- | ---------------------------------------- |
| 400  | `VALIDATION_ERROR`       | `id`           | Некорректный формат `id` (не целое число)|
| 400  | `ILLEGAL_ARGUMENT_VALUE` | `id`           | ID меньше `1`                            |
| 404  | `NOT_FOUND`              | —              | Объект не найден                         |


### 4. Создать заявку на добавление объекта

```
POST /catalog/submissions
Content-Type: multipart/form-data
Authorization: Bearer <user_access_token>
```

Авторизация обязательна. Принимает `CatalogSubmissionDto`.

| Поле                     | Тип    | Обязательное | Ограничения                                        |
| ------------------------ | ------ | ------------ | -------------------------------------------------- |
| `title`                  | string | Да           | От 1 до 200 символов (после обрезки пробелов)      |
| `category_id`            | int    | Условно      | ID существующей категории, больше `0`              |
| `proposed_category_name` | string | Условно      | От 1 до 100 символов (после обрезки пробелов)      |
| `description`            | string | Нет          | До 5000 символов (проверяется до обрезки пробелов) |
| `image`                  | file   | Нет          | Файл изображения                                   |

Необходимо передать **ровно одно** из полей: `category_id` или `proposed_category_name`.

Если указан `category_id`, проверяется существование категории в БД. Если передан файл `image`, он загружается в объектное хранилище под ключом `submissions/{guid}` (без дефисов); при ошибке сохранения заявки загруженный файл удаляется. Значения `title`, `description` и `proposed_category_name` сохраняются после `Trim()`, статус устанавливается в `pending`.

Пример запроса:

```bash
curl -X POST "http://localhost:5000/catalog/submissions" \
  -H "Authorization: Bearer USER_TOKEN" \
  -F "title=Интерстеллар" \
  -F "category_id=1" \
  -F "description=Фантастический фильм"
```

Пример с предложением новой категории:

```bash
curl -X POST "http://localhost:5000/catalog/submissions" \
  -H "Authorization: Bearer USER_TOKEN" \
  -F "title=Пример объекта" \
  -F "proposed_category_name=Настольные игры"
```

**Ответ:** `201 Created` (`CatalogSubmissionCreatedDto`)

```json
{
  "id": 15,
  "status": "pending",
  "createdAt": "2026-12-19T10:00:00Z"
}
```

Поля:

- `id` — ID заявки;
- `status` — статус заявки (`pending`);
- `createdAt` — дата создания (UTC).

**Возможные ошибки:**

| HTTP | Код                  | `error.fields` | Причина                                   |
| ---- | -------------------- | -------------- | ----------------------------------------- |
| 400  | `VALIDATION_ERROR`   | поля с ошибкой | Некорректные данные формы                 |
| 401  | `UNAUTHORIZED`       | —              | Пользовательский токен не прошёл проверку |
| 404  | `CATEGORY_NOT_FOUND` | —              | Указанная категория не найдена            |

### 5. Получить свои заявки

```
GET /catalog/submissions/me
Authorization: Bearer <user_access_token>
```

Авторизация обязательна.

**Ответ:** `200 OK` (`CatalogSubmissionsDto`)

```json
{
  "items": [
    {
      "id": 15,
      "title": "Пример объекта",
      "description": "Описание объекта",
      "categoryId": 1,
      "proposedCategoryName": null,
      "status": "pending",
      "createdAt": "2026-12-19T10:00:00Z",
      "imageUrl": "[https://storage.example/image](https://storage.example/image)",
      "resultObjectId": null,
      "rejectionReason": null
    }
  ]
}
```

Поля элемента `items`:

- `id` — ID заявки;
- `title` — название;
- `description` — описание;
- `categoryId` — ID выбранной категории;
- `proposedCategoryName` — название предложенной категории;
- `status` — статус заявки;
- `createdAt` — дата создания;
- `imageUrl` — временная ссылка на изображение (presigned URL на 15 минут, либо `null`);
- `resultObjectId` — ID созданного объекта после одобрения;
- `rejectionReason` — причина отклонения.

**Возможные ошибки:**

| HTTP | Код            | `error.fields` | Причина                                   |
| ---- | -------------- | -------------- | ----------------------------------------- |
| 401  | `UNAUTHORIZED` | —              | Пользовательский токен не прошёл проверку |

## Внутренние эндпоинты

### 1. Получить объекты каталога по ID

```
POST /internal/catalog/objects/resolve
Authorization: Bearer <CommunityServiceToken CollectionServiceToken |>
Content-Type: application/json
```

Используется другими микросервисами для получения информации об объектах каталога.

Тело запроса — `ResolveCatalogObjectsRequestDto`:

```json
{
  "objectIds": [42, 43, 44]
}
```

**Ответ:** `200 OK` (`ResolveCatalogObjectsResponseDto`)

```json
{
  "items": [
    {
      "id": 42,
      "title": "Интерстеллар",
      "categoryId": 1,
      "imageUrl": "[https://storage.example/image](https://storage.example/image)",
      "capabilities": {
        "supportsStatus": true,
        "allowedStatuses": ["planned", "watching", "completed"]
      },
      "ratingSummary": {
        "average": 8.5,
        "count": 120
      }
    }
  ],
  "notFoundIds": [44]
}
```

- `items` — найденные объекты (`id`, `title`, `categoryId`, `imageUrl`, `capabilities`, `ratingSummary`);
- `notFoundIds` — уникальные ID объектов, которые не найдены.

Если ни один объект не найден, сервис не обращается к `CollectionService` и сразу возвращает пустой `items` и список уникальных `notFoundIds`.

> Если `CollectionService` недоступен или у объекта нет оценок, в `ratingSummary` возвращается `{ "average": null, "count": 0 }`. Поле `ratingSummaryStatus` в этом эндпоинте отсутствует.

**Возможные ошибки:**

| HTTP | Код                | `error.fields` | Причина                                           |
| ---- | ------------------ | -------------- | ------------------------------------------------- |
| 400  | `VALIDATION_ERROR` | поля с ошибкой | Некорректный JSON или неверные типы полей запроса |
| 401  | `UNAUTHORIZED`     | —              | Недействительный служебный токен                  |

### 2. Получить заявки на модерацию

```
GET /internal/catalog/submissions
Authorization: Bearer <ModerationServiceToken>
```

Возвращает заявки со статусом `pending`. Ссылки `imageUrl` формируются как presigned URL на 15 минут (или `null`, если изображения нет).

**Ответ:** `200 OK` (`CatalogSubmissionsDto`)

```json
{
  "items": [
    {
      "id": 15,
      "title": "Пример объекта",
      "description": "Описание",
      "categoryId": null,
      "proposedCategoryName": "Настольные игры",
      "status": "pending",
      "createdAt": "2026-12-19T10:00:00Z",
      "imageUrl": "[https://storage.example/image](https://storage.example/image)",
      "resultObjectId": null,
      "rejectionReason": null
    }
  ]
}
```

**Возможные ошибки:**

| HTTP | Код            | `error.fields` | Причина                          |
| ---- | -------------- | -------------- | -------------------------------- |
| 401  | `UNAUTHORIZED` | —              | Недействительный служебный токен |

### 3. Принять решение по заявке

```
POST /internal/catalog/submissions/{id}/decision
Authorization: Bearer <ModerationServiceToken>
Content-Type: application/json
```

`id` — целочисленный ID заявки (`int`, ограничение маршрута `:int` — нецелочисленное значение вернёт `404` от маршрутизации, а не `400 VALIDATION_ERROR`). Тело запроса — `SubmissionDecisionDto`.

**Одобрение:**

```json
{
  "operationId": "c1b6c8c0-2a7b-4e51-9c2f-4f4e3a8b7b10",
  "action": "approve",
  "resolvedCategoryId": 1,
  "resolvedCategoryName": null,
  "rejectionReason": null
}
```

Правила при одобрении (`approve`):

- `operationId` не должен быть пустым GUID (`00000000-0000-0000-0000-000000000000`);
- можно указать `resolvedCategoryId` (больше `0`) для существующей категории;
- можно указать `resolvedCategoryName` (непустое, от 1 до 100 символов после обрезки пробелов) для выбора/создания категории по имени;
- одновременно указывать `resolvedCategoryId` и `resolvedCategoryName` нельзя;
- если оба поля отсутствуют (`null`), используются `categoryId` и `proposedCategoryName` из исходной заявки;
- `rejectionReason` должен быть `null`.

Если указано название категории, сервис нормализует его (`Trim()`, `ToLowerInvariant()`, замена последовательностей пробельных символов `\s+` на `_`), ищет категорию по нормализованному названию и только при её отсутствии создаёт новую (с `Name = categoryName.Trim()`). При успешном одобрении создаётся объект каталога (с названием, описанием и `ImageKey` заявки), статус заявки меняется на `approved`, заполняется `resultObjectId`.

**Отклонение:**

```json
{
  "operationId": "c1b6c8c0-2a7b-4e51-9c2f-4f4e3a8b7b10",
  "action": "reject",
  "resolvedCategoryId": null,
  "resolvedCategoryName": null,
  "rejectionReason": "Недостаточно информации об объекте"
}
```

Правила при отклонении (`reject`):

- `resolvedCategoryId` и `resolvedCategoryName` должны быть `null`;
- `rejectionReason` необязателен, максимальная длина — 1000 символов (проверяется до обрезки пробелов);
- при сохранении статус заявки меняется на `rejected`; если причина состоит только из пробелов, в заявку записывается `null`, иначе — значение после `Trim()`.

**Ответ:** `200 OK` (`SubmissionDecisionResponseDto`)

```json
{
  "operationId": "c1b6c8c0-2a7b-4e51-9c2f-4f4e3a8b7b10",
  "submissionId": 15,
  "action": "approve",
  "resultObjectId": 42,
  "resultCategoryId": 1,
  "createdAt": "2026-12-19T10:15:00Z"
}
```

Поля:

- `operationId` — уникальный ID операции;
- `submissionId` — ID заявки;
- `action` — принятое решение (`approve` или `reject`);
- `resultObjectId` — ID созданного объекта (или `null` при отклонении);
- `resultCategoryId` — ID категории (или `null` при отклонении);
- `createdAt` — дата принятия решения (UTC).

**Возможные ошибки:**

| HTTP | Код                               | `error.fields`                                     | Причина                                                                              |
| ---- | --------------------------------- | -------------------------------------------------- | ------------------------------------------------------------------------------------ |
| 400  | `VALIDATION_ERROR`                | поля с ошибкой                                     | Некорректный JSON или неверные типы полей запроса                                    |
| 400  | `INVALID_OPERATION_ID`            | `operationId`                                      | `operationId` пустой (`Guid.Empty`)                                                  |
| 400  | `INVALID_ACTION`                  | `action`                                           | Недопустимое значение `action`                                                       |
| 400  | `CONFLICTING_CATEGORY_PARAMETERS` | `resolvedCategoryId`, `resolvedCategoryName`       | При `approve` одновременно указаны `resolvedCategoryId` и `resolvedCategoryName`     |
| 400  | `INVALID_CATEGORY_ID`             | `resolvedCategoryId`                               | При `approve` указан `resolvedCategoryId` меньше или равный `0`                      |
| 400  | `INVALID_CATEGORY_NAME`           | `resolvedCategoryName`                             | При `approve` передан пустой или состоящий только из пробелов `resolvedCategoryName` |
| 400  | `CATEGORY_NAME_TOO_LONG`          | `resolvedCategoryName`                             | При `approve` длина `resolvedCategoryName` после `Trim()` превышает 100 символов     |
| 400  | `INVALID_REJECTION_REASON`        | `rejectionReason`                                  | При `approve` передан `rejectionReason` (не `null`)                                  |
| 400  | `CATEGORY_NOT_ALLOWED`            | `resolvedCategoryId` и/или `resolvedCategoryName`  | При `reject` указаны `resolvedCategoryId` или `resolvedCategoryName`                 |
| 400  | `REJECTION_REASON_TOO_LONG`       | `rejectionReason`                                  | При `reject` длина `rejectionReason` до `Trim()` превышает 1000 символов             |
| 400  | `CATEGORY_REQUIRED`               | `resolvedCategoryId`, `resolvedCategoryName`       | При `approve` категория не задана ни в запросе, ни в исходной заявке                 |
| 401  | `UNAUTHORIZED`                    | —                                                  | Недействительный служебный токен                                                     |
| 404  | `SUBMISSION_NOT_FOUND`            | —                                                  | Заявка не найдена                                                                    |
| 404  | `CATEGORY_NOT_FOUND`              | —                                                  | Указанная категория не найдена                                                       |
| 409  | `OPERATION_ID_CONFLICT`           | —                                                  | `operationId` уже использован для другой заявки или с другими параметрами решения    |
| 409  | `SUBMISSION_ALREADY_PROCESSED`    | —                                                  | Заявка уже обработана другой операцией                                               |

**Идемпотентность:** операция выполняется в транзакции с блокировкой строки заявки (`GetSubmissionForUpdateAsync`). Повторный запрос с тем же `operationId` для той же заявки и совпадающими параметрами вернёт ранее сохранённое решение без повторного создания объекта.

### 4. Получить результат операции модерации

```
GET /internal/catalog/decision-operations/{operation_id}
Authorization: Bearer <ModerationServiceToken>
```

`operation_id` — GUID операции (ограничение маршрута `:guid` — невалидный GUID вернёт `404` от маршрутизации).

**Ответ:** `200 OK` (`SubmissionDecisionResponseDto`)

```json
{
  "operationId": "c1b6c8c0-2a7b-4e51-9c2f-4f4e3a8b7b10",
  "submissionId": 15,
  "action": "approve",
  "resultObjectId": 42,
  "resultCategoryId": 1,
  "createdAt": "2026-12-19T10:15:00Z"
}
```

**Возможные ошибки:**

| HTTP | Код            | `error.fields` | Причина                              |
| ---- | -------------- | -------------- | ------------------------------------ |
| 401  | `UNAUTHORIZED` | —              | Недействительный служебный токен     |
| 404  | `NOT_FOUND`    | —              | Операция принятия решения не найдена |


### Входящие внутренние вызовы

- **CommunityService** и **CollectionService**: `POST /internal/catalog/objects/resolve`.
- **ModerationService**: `GET /internal/catalog/submissions`, `POST /internal/catalog/submissions/{id}/decision`, `GET /internal/catalog/decision-operations/{operation_id}`.
