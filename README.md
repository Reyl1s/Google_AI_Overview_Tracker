# Google AI Overview Tracker

Сервис на C#/.NET 10 для массовой проверки Google SERP по списку сайтов и запросов с сохранением результатов в PostgreSQL и выгрузкой отчета в Excel.

## Что поднимается в Docker

`docker compose` запускает только два сервиса:

- `db` — PostgreSQL 16
- `app` — ASP.NET Core API

Поиск в Google идёт через Bright Data SERP API. Отдельный браузерный контейнер больше не нужен.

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

## Локальная сборка и тесты

```bash
dotnet restore
dotnet build
dotnet test
```
