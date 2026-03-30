# Google AI Overview Tracker

API-ориентированный backend-сервис для проверки того, появляется ли указанный домен в Google AI Overviews по заданным поисковым запросам. Сервис принимает JSON со списком сайтов, использует либо переданные запросы, либо запросы, сгенерированные через Gemini, получает SERP-данные через Bright Data, сохраняет результаты запусков в PostgreSQL и возвращает Excel-отчет для анализа или передачи клиенту.

**Ключевые возможности**

- маршрут `POST /run` для запуска полного цикла проверки
- Два режима входных данных: готовые запросы или автоматическая генерация запросов
- Интеграция с Bright Data для получения Google SERP
- Интеграция с Gemini для структурированной генерации запросов
- Сохранение запусков, сайтов, запросов, проверок и артефактов в PostgreSQL
- Экспорт в Excel с детализацией проверок, сводной статистикой и подтвержденными попаданиями
- Развертывание в Docker с автоматическим применением EF Core migrations при старте

**Технологии**

- .NET 10 / ASP.NET Core minimal API
- Entity Framework Core 10 + Npgsql
- PostgreSQL 16
- Gemini Generative Language API
- Bright Data SERP API
- ClosedXML
- Serilog
- Docker / Docker Compose

**Схема работы**

`Input JSON -> provided queries or Gemini generation -> SERP retrieval -> AI Overview analysis -> PostgreSQL -> Excel report`

## Бизнес-задача

Этот проект автоматизирует повторяющийся SEO-процесс: взять список доменов, выполнить Google-поиск для нужного рынка, определить наличие AI Overview, проверить, цитируется ли целевой домен, сохранить историю запусков и сформировать отчет, который можно использовать внутри команды или отправлять клиенту. Это практичный backend-сервис для агентств, SEO-команд и задач, связанных с автоматизацией отчетности.

## Процесс обработки

1. Клиент отправляет запрос `POST /run` с одним или несколькими сайтами.
2. Для каждого сайта сервис либо:
   - использует переданные `queries`, либо
   - получает контент страницы и генерирует запросы через Gemini
3. Каждый запрос проверяется через Bright Data по Google SERP.
4. Сервис определяет:
   - присутствует ли AI Overview
   - встречается ли целевой host в ссылках внутри AI Overview
5. Результаты сохраняются в PostgreSQL.
6. Для подтвержденных попаданий записывается артефакт `meta.json`.
7. API возвращает Excel-книгу.

## Архитектура / Основные компоненты

- **API**
  - Точка входа на minimal API
  - Публикует `POST /run`
  - Применяет EF Core migrations при старте
- **Application**
  - `RunService` координирует валидацию, подготовку запросов, SERP-проверки, сохранение данных и генерацию отчета
- **Infrastructure**
  - `GeminiQueryGenerator` для структурированной генерации запросов
  - `SiteContentExtractor` для извлечения title, description, `h1` и фрагмента body
  - `GoogleSearchRunner` для запросов в Bright Data и определения AI Overview
  - `ArtifactStorageService` для сохранения артефактов
  - `ExcelReportBuilder` для формирования `.xlsx`
- **Persistence**
  - `TrackerDbContext` с таблицами `runs`, `sites`, `queries`, `checks` и `artifacts`

## Формат входных данных

API принимает JSON следующей структуры:

```json
{
  "runParams": {
    "geo": "TH",
    "language": "en",
    "device": "mobile"
  },
  "sites": [
    {
      "url": "https://example.com",
      "topic": "home coffee grinders"
    },
    {
      "url": "https://example.org",
      "queries": [
        "best coffee grinder for espresso",
        "how to choose a burr grinder"
      ]
    }
  ]
}
```

### Поля

- `runParams` — необязательные параметры поиска
- `sites` — обязательный массив минимум с одним сайтом

### `runParams`

- `geo` — необязательный код рынка Google, передается как `gl`
  - значение по умолчанию в текущей реализации: `RU`
- `language` — необязательный код языка Google, передается как `hl`
  - значение по умолчанию в текущей реализации: `ru`
- `device` — необязательный режим устройства
  - `mobile` -> `brd_mobile=1`
  - `desktop`, отсутствие поля или `null` -> `brd_mobile=0`

### `sites[]`

- `url` — обязательный абсолютный URL
- `topic` — необязательная подсказка по теме для генерации запросов
- `queries` — необязательный список явных поисковых запросов

### Правила обработки

- Если `queries` передан и не пуст, сервис использует эти запросы напрямую.
- Если `queries` отсутствует, сервис извлекает контент страницы и генерирует запросы через Gemini.
- Запросы нормализуются, дедуплицируются и ограничиваются первыми `100`.

### Минимально валидный запрос

```json
{
  "sites": [
    {
      "url": "https://example.com"
    }
  ]
}
```

## Выходные данные / Результаты

### HTTP-ответ

`POST /run` возвращает Excel-файл:

- content type: `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`
- шаблон имени файла: `report_<runId>.xlsx`

### Excel-книга

Книга содержит три листа:

- `Checks`
  - одна строка на каждую проверку запроса
  - колонки: `SiteUrl`, `Host`, `Query`, `CheckedAtUtc`, `HasAiBlock`, `HasDomainInAiBlock`, `Status`, `ErrorMessage`, `ScreenshotPath`
- `Summary`
  - сводные показатели и проценты по host
- `Hits`
  - только запросы, по которым AI Overview найден и целевой host присутствует

### Сохраняемые данные

Для каждого запуска сохраняются:

- метаданные запуска и сериализованные параметры запуска
- сайты и запросы
- Bright Data request IDs, если они доступны
- результаты проверок по каждому запросу
- записи об артефактах

### Артефакты

Для подтвержденных попаданий сервис записывает артефакт `meta.json` по следующему пути:

```text
<runId>/<host>/<sha256(query)>/meta.json
```

## Быстрый старт

### Предварительные требования

- .NET 10 SDK
- PostgreSQL
- учетные данные Bright Data API
- Gemini API key для автоматической генерации запросов

### Восстановление зависимостей и сборка

```bash
dotnet restore
dotnet build
```

### Настройка переменных окружения

Обязательно для получения SERP:

```bash
export BRIGHTDATA_API_KEY=your_brightdata_api_key
export BRIGHTDATA_ZONE=your_brightdata_zone
```

Требуется только если запросы нужно генерировать автоматически:

```bash
export GEMINI_API_KEY=your_gemini_api_key
```

Для локального запуска без Docker приложение по умолчанию использует такую строку подключения:

```text
Host=localhost;Port=5433;Database=ai_overview_tracker;Username=postgres;Password=postgres
```

При необходимости ее можно переопределить через:

```bash
export ConnectionStrings__Postgres="Host=localhost;Port=5432;Database=ai_overview_tracker;Username=postgres;Password=postgres"
```

Для PowerShell используйте эквивалент в виде `$env:VARIABLE_NAME="value"`.

### Запуск API

```bash
dotnet run --project src/AiOverviewTracker.Api
```

### Отправка запроса

```bash
curl -X POST "http://localhost:8080/run" \
  -H "Content-Type: application/json" \
  --data @sample-request.json \
  --output report.xlsx
```

### Запуск тестов

```bash
dotnet test AiOverviewTracker.sln
```

## Запуск через Docker

В Docker Compose поднимаются:

- `db` -> PostgreSQL 16
- `app` -> ASP.NET Core API

### Старт

```bash
docker compose up --build -d
```

### Логи

```bash
docker compose logs -f app
```

### API

```text
http://localhost:8080
```

### Остановка

```bash
docker compose down
```

### Удаление томов

```bash
docker compose down -v
```

Контейнеризированное приложение автоматически применяет EF Core migrations при старте, сохраняет артефакты в настроенный том для artifacts и пишет логи в `./logs`.

## Конфигурация / Переменные окружения

Сервис читает настройки из `appsettings.json`, переменных окружения и Docker Compose.

### Основные переменные окружения

- `BRIGHTDATA_API_KEY` - обязательна для запросов в Bright Data
- `BRIGHTDATA_ZONE` - обязательна для запросов в Bright Data
- `GEMINI_API_KEY` - обязательна только в режиме генерации запросов
- `ConnectionStrings__Postgres` - строка подключения к PostgreSQL
- `ARTIFACTS_ROOT` - корневой путь для артефактов, по умолчанию `/data/artifacts`
- `POSTGRES_DB` - имя базы PostgreSQL в Docker Compose, по умолчанию `ai_overview_tracker`
- `POSTGRES_USER` - пользователь PostgreSQL в Docker Compose, по умолчанию `postgres`
- `POSTGRES_PASSWORD` - пароль PostgreSQL в Docker Compose, по умолчанию `postgres`
- `ASPNETCORE_ENVIRONMENT` - окружение ASP.NET Core, по умолчанию `Production`
- `TZ` - таймзона контейнеров в Docker Compose, значение по умолчанию в текущей реализации: `Europe/Moscow`

### Пример `.env`

```dotenv
BRIGHTDATA_API_KEY=your_brightdata_api_key
BRIGHTDATA_ZONE=your_brightdata_zone
GEMINI_API_KEY=your_gemini_api_key
POSTGRES_DB=ai_overview_tracker
POSTGRES_USER=postgres
POSTGRES_PASSWORD=postgres
ARTIFACTS_ROOT=/data/artifacts
ASPNETCORE_ENVIRONMENT=Production
TZ=Europe/Moscow
```

## API / Endpoints

### `POST /run`

Запускает проверку и возвращает сгенерированный Excel-отчет.

#### Пример запроса

```json
{
  "sites": [
    {
      "url": "https://example.com",
      "queries": [
        "best coffee grinder",
        "how to choose burr grinder"
      ]
    }
  ]
}
```

#### Ответы

- `200 OK` - `.xlsx` файл в теле ответа
- `400 Bad Request` - ошибка валидации или некорректный запрос
- `500 Internal Server Error` - необработанная ошибка во время выполнения

В текущем API нет маршрутов для списка запусков, истории или скачивания отчетов.

## Структура репозитория

```text
.
├── src
│   ├── AiOverviewTracker.Api
│   ├── AiOverviewTracker.Application
│   ├── AiOverviewTracker.Domain
│   └── AiOverviewTracker.Infrastructure
├── tests
│   └── AiOverviewTracker.Tests
├── docker-compose.yml
├── Dockerfile
└── sample-request.json
```

- `AiOverviewTracker.Api` - запуск приложения, маршруты API и логирование
- `AiOverviewTracker.Application` - оркестрация и валидация
- `AiOverviewTracker.Domain` - сущности, перечисления, интерфейсы и модели
- `AiOverviewTracker.Infrastructure` - хранение данных, внешние интеграции, артефакты и экспорт в Excel
- `AiOverviewTracker.Tests` - автоматические тесты ключевого поведения

## Примечания / Ограничения

- Сейчас решение использует preview-пакеты `.NET 10`, а не стабильный LTS runtime.
- API намеренно узкий и публикует только `POST /run`.
- Для реальных SERP-проверок обязательны учетные данные Bright Data.
- `GEMINI_API_KEY` нужен только если в запросе не переданы `queries`.
- В отчете есть колонка `ScreenshotPath`, но сохранение скриншотов в текущем процессе не активно.
- Если `geo` и `language` не заданы, текущая реализация использует значения по умолчанию `gl=RU` и `hl=ru`.

## Возможные улучшения

- Добавить маршруты для истории запусков и получения артефактов
- Поддержать структурированный JSON-результат наряду с Excel export
- Повторно включить сохранение скриншотов для подтвержденных попаданий
- Добавить выполнение через фоновые задачи для более крупных пакетов
- Заменить preview-зависимости фреймворка на стабильные релизы
