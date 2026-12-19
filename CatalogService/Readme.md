# CatalogService

Сервис хранения и предоставления каталога объектов (фильмы, аниме, игры, книги и др.).

## Содержание

- [Назначение](#назначение)
- [Авторизация](#авторизация)
- [Публичные эндпоинты](#публичные-эндпоинты)
- [Внутренние эндпоинты](#внутренние-эндпоинты)
- [Взаимодействие с другими сервисами](#взаимодействие-с-другими-сервисами)
- [Известные особенности и замечания](#известные-особенности-и-замечания)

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

Токен проверяется через UserService (introspection). Если токен неактивен или в ответе отсутствует `UserId`, возвращается `401 Unauthorized`.

### Внутренняя

Для взаимодействия между микросервисами используются отдельные токены из `InternalServiceOptions`:

- `CommunityServiceToken`;
- `CollectionServiceToken`;
- `ModerationServiceToken`.

```
Authorization: Bearer <service_token>
```

## Публичные эндпоинты

### 1. Получить список категорий

```
GET /catalog/categories
```

Авторизация не требуется.

**Ответ:** `200 OK`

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

Поля:

- `id` — идентификатор категории;
- `name` — название категории;
- `capabilities.supportsStatus` — поддерживает ли категория пользовательские статусы;
- `capabilities.allowedStatuses` — список допустимых статусов.

### 2. Поиск объектов каталога

```
GET /catalog/objects?q={q}&category_id={category_id}&page={page}
```

Авторизация не требуется.

| Параметр      | Тип    | Обязательный | Описание                         |
| ------------- | ------ | ------------ | -------------------------------- |
| `q`           | string | Нет          | Поисковая строка                 |
| `category_id` | int    | Нет          | Фильтр по категории              |
| `page`        | int    | Нет          | Номер страницы, по умолчанию `1` |

Ограничения:

- `q` и `category_id` нельзя использовать одновременно;
- `category_id` должен быть больше 0;
- `page` должен быть от 1 до 1000;
- поисковая строка после удаления пробелов должна содержать минимум 2 символа.

**Ответ:** `200 OK`

```json
[
  {
    "id": 42,
    "title": "Интерстеллар",
    "categoryId": 1,
    "imageUrl": "https://storage.example/image",
    "ratingSummary": {
      "average": 8.5,
      "count": 120
    },
    "ratingSummaryStatus": "available"
  }
]
```

Поля:

- `id` — ID объекта;
- `title` — название;
- `categoryId` — ID категории;
- `imageUrl` — ссылка на изображение;
- `ratingSummary` — сводка пользовательских оценок;
- `ratingSummaryStatus` — состояние получения рейтинга.

Если CollectionService недоступен, объект всё равно возвращается, но:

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

| HTTP | Код                      | Причина                                   |
| ---- | ------------------------ | ----------------------------------------- |
| 400  | `CONFLICTING_FILTERS`    | Одновременно переданы `q` и `category_id` |
| 400  | `ILLEGAL_ARGUMENT_VALUE` | Некорректный `category_id` или `page`     |
| 400  | `QUERY_TOO_SHORT`        | Поисковая строка короче двух символов     |

### 3. Получить объект по ID

```
GET /catalog/objects/{id}
```

Авторизация не требуется. `id` — ID объекта каталога, должен быть больше 0.

**Ответ:** `200 OK`

```json
{
  "id": 42,
  "title": "Интерстеллар",
  "description": "Фантастический фильм",
  "categoryId": 1,
  "imageUrl": "https://storage.example/image",
  "ratingSummary": {
    "average": 8.5,
    "count": 120
  },
  "ratingSummaryStatus": "available"
}
```

**Возможные ошибки:**

| HTTP | Код                      | Причина          |
| ---- | ------------------------ | ---------------- |
| 400  | `ILLEGAL_ARGUMENT_VALUE` | ID меньше 1      |
| 404  | `NOT_FOUND`              | Объект не найден |

### 4–7. Импорт объектов

Запускают импорт из внешних источников. Авторизация в текущей реализации контроллера не требуется. Ответ: `200 OK` без тела.

| Эндпоинт                           | Сервис импорта        |
| ---------------------------------- | --------------------- |
| `POST /catalog/objects/films/import` | `FilmsImportService`  |
| `POST /catalog/objects/anime/import` | `AnimeImportService`  |
| `POST /catalog/objects/games/import` | `GamesImportService`  |
| `POST /catalog/objects/books/import` | `BooksImportService`  |

### 8. Создать заявку на добавление объекта

```
POST /catalog/submissions
Content-Type: multipart/form-data
Authorization: Bearer <user_access_token>
```

Авторизация обязательна. Принимает `CatalogSubmissionDto`.

| Поле                     | Тип    | Обязательное | Ограничения                         |
| ------------------------ | ------ | ------------ | ----------------------------------- |
| `title`                  | string | Да           | От 1 до 200 символов                |
| `category_id`            | int    | Условно      | ID существующей категории, больше 0 |
| `proposed_category_name` | string | Условно      | От 1 до 100 символов                |
| `decription`             | string | Нет          | До 5000 символов                    |
| `image`                  | file   | Нет          | Файл изображения                    |

Необходимо передать **ровно одно** из полей: `category_id` или `proposed_category_name`.

Пример запроса:

```bash
curl -X POST "http://localhost:5000/catalog/submissions" \
  -H "Authorization: Bearer USER_TOKEN" \
  -F "title=Интерстеллар" \
  -F "category_id=1" \
  -F "decription=Фантастический фильм"
```

Пример с предложением новой категории:

```bash
curl -X POST "http://localhost:5000/catalog/submissions" \
  -H "Authorization: Bearer USER_TOKEN" \
  -F "title=Пример объекта" \
  -F "proposed_category_name=Настольные игры"
```

**Ответ:** `201 Created`

```json
{
  "id": 15,
  "status": "pending",
  "createdAt": "2026-12-19T10:00:00Z"
}
```

Поля: `id` — ID заявки; `status` — статус заявки; `createdAt` — дата создания.

**Возможные ошибки:**

| HTTP | Причина                                   |
| ---- | ----------------------------------------- |
| 400  | Некорректные данные формы                 |
| 401  | Пользовательский токен не прошёл проверку |

> В DTO указано `[FromForm(Name = "decription")]` — это опечатка (см. [замечания](#известные-особенности-и-замечания)).

### 9. Получить свои заявки

```
GET /catalog/submissions/me
Authorization: Bearer <user_access_token>
```

Авторизация обязательна.

**Ответ:** `200 OK`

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
      "imageUrl": "https://storage.example/image",
      "resultObjectId": null,
      "rejectionReason": null
    }
  ]
}
```

Поля:

- `id` — ID заявки;
- `title` — название;
- `description` — описание;
- `categoryId` — ID выбранной категории;
- `proposedCategoryName` — название предложенной категории;
- `status` — статус заявки;
- `createdAt` — дата создания;
- `imageUrl` — временная ссылка на изображение;
- `resultObjectId` — ID созданного объекта после одобрения;
- `rejectionReason` — причина отклонения.

**Возможная ошибка:** `401 Unauthorized`.

## Внутренние эндпоинты

### 1. Получить объекты каталога по ID

```
POST /internal/catalog/objects/resolve
Authorization: Bearer <CommunityServiceToken | CollectionServiceToken>
Content-Type: application/json
```

Используется другими микросервисами для получения информации об объектах каталога.

Тело запроса — `ResolveCatalogObjectsRequestDto`:

```json
{
  "objectIds": [42, 43, 44]
}
```

**Ответ:** `200 OK`

```json
{
  "items": [
    {
      "id": 42,
      "title": "Интерстеллар",
      "categoryId": 1,
      "imageUrl": "https://storage.example/image",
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
- `notFoundIds` — ID объектов, которые не найдены.

### 2. Получить заявки на модерацию

```
GET /internal/catalog/submissions
Authorization: Bearer <ModerationServiceToken>
```

Возвращает заявки со статусом `pending`.

**Ответ:** `200 OK`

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
      "imageUrl": "https://storage.example/image",
      "resultObjectId": null,
      "rejectionReason": null
    }
  ]
}
```

### 3. Принять решение по заявке

```
POST /internal/catalog/submissions/{id}/decision
Authorization: Bearer <ModerationServiceToken>
Content-Type: application/json
```

`id` — ID заявки. Тело запроса — `SubmissionDecisionDto`.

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

При одобрении:

- можно указать `resolvedCategoryId` для существующей категории;
- можно указать `resolvedCategoryName` для новой категории;
- одновременно указывать оба поля нельзя;
- если оба поля отсутствуют, используется категория из исходной заявки.

Если указано название новой категории, сервис сначала ищет категорию с нормализованным названием, и только если её нет — создаёт новую.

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

При отклонении:

- категорию указывать нельзя;
- причина отклонения необязательна;
- максимальная длина причины — 1000 символов.

**Ответ:** `200 OK`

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
- `action` — принятое решение;
- `resultObjectId` — ID созданного объекта;
- `resultCategoryId` — ID категории;
- `createdAt` — дата принятия решения.

**Возможные ошибки:**

| HTTP | Причина                                                    |
| ---- | ---------------------------------------------------------- |
| 400  | Некорректные параметры решения                             |
| 401  | Неверный внутренний токен                                  |
| 404  | Заявка или категория не найдена                            |
| 409  | Заявка уже обработана или `operationId` занят другой заявкой |

**Идемпотентность:** `operationId` гарантирует, что повторный запрос с тем же ID для той же заявки вернёт ранее сохранённое решение.

### 4. Получить результат операции модерации

```
GET /internal/catalog/decision-operations/{operation_id}
Authorization: Bearer <ModerationServiceToken>
```

`operation_id` — GUID операции.

**Ответ:** `200 OK` — `SubmissionDecisionResponseDto`:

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

Если операция не найдена — `404 Not Found`.
