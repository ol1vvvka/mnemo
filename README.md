# Mnemo

Личная база знаний с импортом Markdown, поиском по документам и расчётом релевантности. Проект в рамках VK Education.

## Состояние

Sprint 0: сформирован каркас .NET 10, настроены зависимости, REST API и веб-приложение. API поддерживает проверку работоспособности и OpenAPI. Импорт, поиск, кэширование и хранение документов ещё не реализованы.

## Стек

- C# 14 / .NET 10 (SDK 10.0.405 с обновлением патча).
- ASP.NET Core Web API, Blazor Interactive Server.
- PostgreSQL, Entity Framework Core и Npgsql; Markdig для Markdown; Redis для кэша.
- Собственный алгоритм BM25 и PostgreSQL FTS (план).
- xUnit, WebApplicationFactory, Testcontainers, Docker Compose, GitHub Actions (инфраструктура и CI на Sprint 0).

## Структура

| Проект | Назначение |
|---|---|
| Mnemo.Domain | доменная модель и бизнес-правила |
| Mnemo.Application | сценарии, контракты, нормализация и скоринг |
| Mnemo.Infrastructure | хранилище, Markdown, FTS, Redis |
| Mnemo.Api | REST API, композиция зависимостей (папка `Mnemo/`) |
| Mnemo.Web | Blazor-клиент, отдельно от API |
| Mnemo.UnitTests | модульные тесты ядра |
| Mnemo.IntegrationTests | интеграционные тесты API и инфраструктуры |

## Запуск каркаса

Установите .NET 10 SDK. В корне решения:

~~~powershell
dotnet restore Mnemo.slnx
dotnet build Mnemo.slnx -c Release --no-restore
dotnet test Mnemo.IntegrationTests/Mnemo.IntegrationTests.csproj -c Release --no-build
dotnet run --project Mnemo/Mnemo.Api.csproj --launch-profile https
~~~

Для разработки HTTPS при необходимости используйте доверенный сертификат разработки .NET. Адрес API: `https://localhost:7236`; проверка работоспособности: `/health`; OpenAPI: `/openapi/v1.json` в Development. Health endpoint сейчас проверяет только доступность процесса, а не БД или Redis.

Второй терминал:

~~~powershell
dotnet run --project Mnemo.Web/Mnemo.Web.csproj --launch-profile https
~~~

Интерфейс: `https://localhost:7209`. Функциональный веб-интерфейс реализуется после обязательного MVP.

## План разработки

[Спринты GitHub](https://github.com/ol1vvvka/mnemo/milestones) · [Задачи](https://github.com/ol1vvvka/mnemo/issues). Спринты 0–4 ведут к выпуску обязательного MVP 1.0; спринты 5–6 посвящены дополнительным алгоритмам, авторизации и интерфейсу.

Реальные личные или корпоративные документы, токены и пароли не должны попадать в публичный репозиторий. Для демонстрации и тестирования используйте синтетические данные.

## Документация

[Исходный бриф](docs/case-brief.md) · [Матрица требований](docs/requirements.md) · [System Design](docs/system-design.md) · [Правила Git](docs/git-workflow.md)
## Локальный Docker Compose

Скопируйте `.env.example` в `.env` и заполните два случайных пароля (для тестового окружения). Не коммитьте `.env`.

~~~powershell
Copy-Item .env.example .env
# заполните MNEMO_POSTGRES_PASSWORD и MNEMO_REDIS_PASSWORD
docker compose up -d --build --wait
docker compose ps
Invoke-RestMethod http://127.0.0.1:5080/health
docker compose stop
~~~

По умолчанию API доступен только на `127.0.0.1:5080`, PostgreSQL на `127.0.0.1:55432`, Redis на `127.0.0.1:56379`. Compose использует отдельный проект `mnemo-dev`, отдельную сеть и том PostgreSQL. Порты можно изменить в .env. Это локальный Development-стенд: HTTP без HTTPS только для локального контейнера; не предназначен для публичного доступа. При работе через IDE запустите только инфраструктуру командой `docker compose up -d postgres redis` и настройте строки подключения локально.

Миграции будут добавлены в Sprint 1; Redis пока проверяется как инфраструктура. Health endpoint не проверяет готовность БД и Redis до реализации слоя хранения.

## CI

GitHub Actions настроен для восстановления NuGet, сборки Release, unit/integration тестов и проверки известных уязвимостей зависимостей. TestResults сохраняются как артефакты. CI проверяется после отправки ветки в GitHub; результат локальной проверки не подменяет его.
