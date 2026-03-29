# Google AI Overview Tracker

Сервис на C#/.NET 10 для массовой проверки Google SERP по списку сайтов и запросов с сохранением результатов в PostgreSQL и выгрузкой отчета в Excel.

## Что поднимается в Docker

`docker compose` запускает только два сервиса:

- `db` — PostgreSQL 16
- `app` — ASP.NET Core API

Поиск в Google идет через Bright Data SERP API. Отдельный браузерный контейнер больше не нужен.

## Переменные окружения

При запуске через `docker compose` можно создать файл `.env` в корне проекта, если нужно переопределить значения по умолчанию. Этот файл читает именно `docker compose`, а не само приложение.

Поддерживаются такие переменные:

- `BRIGHTDATA_API_KEY` — API key Bright Data. Обязателен для SERP-запросов.
- `BRIGHTDATA_ZONE` — зона Bright Data. Обязательна для SERP-запросов.
- `GEMINI_API_KEY` — ключ Gemini. Нужен только если используется генерация запросов через Gemini.
- `POSTGRES_DB` — имя базы данных. По умолчанию: `ai_overview_tracker`.
- `POSTGRES_USER` — пользователь PostgreSQL. По умолчанию: `postgres`.
- `POSTGRES_PASSWORD` — пароль PostgreSQL. По умолчанию: `postgres`.
- `ARTIFACTS_ROOT` — путь внутри контейнера для артефактов. По умолчанию: `/data/artifacts`.
- `ASPNETCORE_ENVIRONMENT` — окружение ASP.NET Core. По умолчанию: `Production`.
- `TZ` — часовой пояс контейнеров `app` и `db`. По умолчанию: `Europe/Moscow`.

Пример `.env`:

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

Если Gemini не используется, строку можно оставить пустой:

```dotenv
GEMINI_API_KEY=
```

`BRIGHTDATA_API_KEY` и `BRIGHTDATA_ZONE` для SERP-поиска оставлять пустыми нельзя.

## Запуск в Docker

1. Соберите и запустите контейнеры:

```bash
docker compose up --build -d
```

2. Проверьте логи приложения:

```bash
docker compose logs -f app
```

3. После старта сервис доступен по адресу:

```text
http://localhost:8080
```

При запуске приложение автоматически применяет EF Core migrations к базе данных.

## Остановка

Остановить контейнеры:

```bash
docker compose down
```

Остановить контейнеры и удалить тома PostgreSQL и артефактов:

```bash
docker compose down -v
```

## Пример запроса

Файл с примером тела запроса: `sample-request.json`

```bash
curl -X POST "http://localhost:8080/run" \
  -H "Content-Type: application/json" \
  --data @sample-request.json \
  --output report.xlsx
```

API возвращает Excel-файл в HTTP response.

### Параметры входного запроса `/run`

Обязательные поля:

- `sites` — массив сайтов для обработки. Должен содержать минимум один элемент.
- `sites[].url` — абсолютный URL сайта. Это единственное обязательное поле внутри каждого элемента `sites`.

Опциональные поля верхнего уровня:

- `runParams` — общий набор параметров запуска. Его можно не передавать вообще.
- `runParams.geo` — страна Google SERP, передается в параметр `gl`. Если не указан, используется `RU`.
- `runParams.language` — язык Google SERP, передается в параметр `hl`. Если не указан, используется `ru`.
- `runParams.device` — тип устройства для Bright Data. Значение `mobile` приводит к `brd_mobile=1`. Значение `desktop`, `null` или отсутствие поля приводит к `brd_mobile=0`.

Опциональные поля внутри `sites[]`:

- `sites[].topic` — тема сайта. Используется как дополнительный контекст при генерации запросов.
- `sites[].queries` — готовый список поисковых запросов для сайта. Если передан и не пустой, сервис использует эти запросы и не запускает генерацию.

Как это влияет на поведение:

- Если у сайта есть `queries`, сервис ищет по ним как есть.
- Если `queries` не переданы, сервис извлекает контент сайта и генерирует запросы автоматически.
- Если задан `topic`, он помогает точнее сгенерировать релевантные запросы.
- Если `runParams` отсутствует полностью, поиск выполняется с настройками по умолчанию: `gl=RU`, `hl=ru`, `brd_mobile=0`.

Минимальный валидный запрос:

```json
{
  "sites": [
    {
      "url": "https://example.com"
    }
  ]
}
```

Пример запроса со всеми опциональными параметрами:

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

## Локальная сборка и тесты

```bash
dotnet restore
dotnet build
dotnet test
```
