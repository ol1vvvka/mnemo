# Mnemo

Личная база знаний с импортом Markdown, поиском по документам и расчётом релевантности. Проект в рамках VK Education.

## Состояние

Разрабатывается обязательный MVP 1.0: загрузка и валидация Markdown, сохранение метаданных и версий, полнотекстовый поиск PostgreSQL FTS с собственным BM25, фильтрация, сортировка, пагинация и безопасные подсвеченные фрагменты, кэширование Redis с ревизией корпуса. Версия 1.0 ещё не опубликована; дополнительные алгоритмы, JWT и рабочий Blazor UI относятся к следующим спринтам.

## Стек

- C# 14 / .NET 10 (SDK 10.0.405 с обновлением патча).
- ASP.NET Core Web API, Blazor Interactive Server (каркас).
- PostgreSQL 18.7, EF Core/Npgsql 10, Markdig, YamlDotNet, Redis 8.4.10.
- Собственный алгоритм BM25 и PostgreSQL FTS с GIN-индексом. Выбран PostgreSQL FTS, поскольку бриф разрешает встроенный полнотекстовый поиск; дополнительный Elasticsearch не требуется.
- xUnit, WebApplicationFactory, Testcontainers, Docker Compose, GitHub Actions.

## Структура

| Проект | Назначение |
|---|---|
| Mnemo.Domain | доменная модель и бизнес-правила |
| Mnemo.Application | сценарии, контракты, нормализация и скоринг |
| Mnemo.Infrastructure | хранилище, Markdown, FTS, Redis |
| Mnemo.Api | REST API, композиция зависимостей (папка `Mnemo/`) |
| Mnemo.Web | каркас Blazor-клиента, отдельно от API |
| Mnemo.UnitTests | модульные тесты ядра |
| Mnemo.IntegrationTests | интеграционные тесты API и инфраструктуры |

## Запуск в Docker

Нужны Docker и Docker Compose. В корне решения:

~~~powershell
Copy-Item .env.example .env
# заполните MNEMO_POSTGRES_PASSWORD и MNEMO_REDIS_PASSWORD случайными паролями
docker compose up -d --build --wait
docker compose ps
Invoke-RestMethod http://127.0.0.1:5080/health
~~~

По умолчанию API слушает только `127.0.0.1:5080`, PostgreSQL — `127.0.0.1:55432`, Redis — `127.0.0.1:56379`. Compose создаёт отдельную сеть и том PostgreSQL. Порты можно изменить в .env. В режиме Development контейнер API автоматически применяет миграции к своей локальной БД. Health endpoint проверяет доступность процесса; запуск API, автоматическая миграция и контейнерные healthchecks PostgreSQL/Redis дают дополнительную проверку.

**Важно:** MVP без JWT предназначен исключительно для локального стенда. Production-запуск блокируется до реализации авторизации. Не публикуйте порты в интернет, не загружайте личные или корпоративные документы.

### Пример API

OpenAPI: http://127.0.0.1:5080/openapi/v1.json. Для импорта файла и поиска используйте PowerShell 7/Bruno, либо документированный сценарий:

~~~powershell
./scripts/demo.ps1 -BaseUrl 'http://127.0.0.1:5080'
~~~

Сценарий импортирует только синтетические документы, подтверждает сохранность предыдущей версии, ранжирование, подсветку, Redis miss/hit и инвалидирование после изменения. По умолчанию он удаляет только созданные им документы.

Примеры маршрутов, форматы и коды ответа: [API](docs/api.md). Формула BM25, выбор FTS, индексация и согласованность кеша: [алгоритмы и архитектура](docs/system-design.md).

### Остановка

~~~powershell
docker compose stop
~~~

Том PostgreSQL сохраняется; не используйте `down --volumes` на данных, которые хотите сохранить. Redis-кэш не сохраняется между перезапусками.

## Локальная разработка в Visual Studio

.NET 10 SDK и PostgreSQL/Redis из Compose:

~~~powershell
dotnet tool restore
dotnet restore Mnemo.slnx
dotnet build Mnemo.slnx -c Release
docker compose up -d postgres redis

# задайте строки подключения для отдельного локального Development-стенда
$env:ConnectionStrings__MnemoDb = 'Host=127.0.0.1;Port=55432;Database=mnemo;Username=mnemo;Password=<локальный пароль>'
$env:ConnectionStrings__Redis = '127.0.0.1:56379,password=<локальный пароль>'
dotnet tool run dotnet-ef database update --project Mnemo.Infrastructure/Mnemo.Infrastructure.csproj --startup-project Mnemo/Mnemo.Api.csproj
dotnet run --project Mnemo/Mnemo.Api.csproj --launch-profile https
~~~

Для HTTPS при необходимости используйте доверенный сертификат разработки .NET. API: `https://localhost:7236`, OpenAPI доступен в Development. Web-каркас: `dotnet run --project Mnemo.Web/Mnemo.Web.csproj --launch-profile https`, адрес `https://localhost:7209`. Реальный интерфейс будет реализован после MVP.

## Проверки

~~~powershell
dotnet test Mnemo.UnitTests/Mnemo.UnitTests.csproj -c Release
dotnet test Mnemo.IntegrationTests/Mnemo.IntegrationTests.csproj -c Release
dotnet list Mnemo.slnx package --vulnerable --include-transitive
~~~

Интеграционные тесты поднимают временные PostgreSQL/Redis Testcontainers; существующая локальная БД не используется. GitHub Actions выполняет сборку, тесты и анализ зависимостей на PR и main.

Для измерений на чистом **временном** локальном стенде:

~~~powershell
./scripts/benchmark.ps1 -BaseUrl 'http://127.0.0.1:5080' -Sizes 100,1000
~~~

Скрипт измеряет HTTP-импорт, перестроение индекса, холодный и тёплый поиск. Он не использует реальные документы и не удаляет чужие записи. Измерения зависят от окружения и не являются обещанием SLA.

## План и документация

[Спринты](https://github.com/ol1vvvka/mnemo/milestones) · [Задачи](https://github.com/ol1vvvka/mnemo/issues) · [Доска проекта](https://github.com/users/ol1vvvka/projects/2) (владелец).

[Исходный бриф](docs/case-brief.md) · [Матрица требований](docs/requirements.md) · [System Design](docs/system-design.md) · [Правила Git](docs/git-workflow.md).

Спринты 0–4 ведут к выпуску обязательного MVP 1.0; спринты 5–6 посвящены дополнительным алгоритмам, авторизации и интерфейсу. Реальные личные или корпоративные документы, токены и пароли не должны попадать в публичный репозиторий.

[Результаты проверки и измерения](docs/verification.md).

[Презентация и демо-видео](docs/defense/README.md).
