# Mnemo — System Design (проектное решение, Sprint 0)

Статус: Sprint 1–2. Импорт, версии, хранение, PostgreSQL GIN и BM25 реализованы; поисковый API проверяется. Redis и расширенные возможности остаются в плане Sprint 3 и следующих этапов.

## 1. Архитектурные решения

Модульный монолит, Clean Architecture, C# 14/.NET 10. PostgreSQL хранит исходный Markdown, метаданные, версии, поисковый индекс и статистику; BM25 считается в прикладном ядре. Redis — ускорение, не источник истины. Blazor Web обращается к API, но не напрямую в БД. На MVP API предназначен только для локального стенда; открывать его публично до JWT и изоляции нельзя.

~~~mermaid
flowchart LR
  Client[Bruno / REST client] --> API[Mnemo.Api]
  Web[Mnemo.Web - v2] --> API
  API --> App[Mnemo.Application]
  App --> Domain[Mnemo.Domain]
  App --> Ports[Repository / parser / search / cache contracts]
  Infra[Mnemo.Infrastructure] --> Ports
  Infra --> Domain
  Infra --> PG[(PostgreSQL)]
  Infra --> Redis[(Redis)]
  Infra --> MD[Markdig]
~~~

### Межпроектные зависимости

~~~mermaid
flowchart TD
  API[Mnemo.Api] --> APP[Mnemo.Application]
  API --> INF[Mnemo.Infrastructure]
  APP --> DOM[Mnemo.Domain]
  INF --> APP
  INF --> DOM
  UT[Mnemo.UnitTests] --> APP
  UT --> DOM
  UT --> INF
  IT[Mnemo.IntegrationTests] --> API
  IT --> INF
  WEB[Mnemo.Web] -. REST HTTP .-> API
~~~

Стрелки сплошных линий — ProjectReference. Domain не зависит от библиотек инфраструктуры; Application зависит только от Domain. Infra реализует контракты Application. Веб-клиент не имеет ProjectReference на сервер и не использует ORM.

## 2. Данные и формат импорта

Решение v1.0: Markdown UTF-8, ограничение загрузки по конфигурации (начальное предложение 1 МиБ на документ), непустое содержимое и заголовок. YAML front matter необязателен: title, author, category, tags. Отсутствующий title берётся из первого заголовка или безопасного имени файла. Метаданные валидируются отдельно; имя файла используется только как метаданные, не как доверенный путь. Raw Markdown сохраняется; AST Markdig извлекает текст, заголовки и кодовые блоки с явно описанными правилами. HTML не исполняется, вывод фрагментов экранируется.

Таблицы текущей модели:

~~~mermaid
erDiagram
  DOCUMENT ||--o{ DOCUMENT_VERSION : contains
  CATEGORY ||--o{ DOCUMENT_VERSION : categorizes
  DOCUMENT_VERSION ||--o{ VERSION_TAG : has
  TAG ||--o{ VERSION_TAG : labels
  DOCUMENT_VERSION ||--o| SEARCH_INDEX : indexes
  SEARCH_INDEX ||--o{ SEARCH_TERM : counts
  DOCUMENT {
    uuid id PK
    uuid current_version_id FK
    timestamptz created_at
    timestamptz updated_at
  }
  DOCUMENT_VERSION {
    uuid id PK
    uuid document_id FK
    int version_number
    string title
    string author
    uuid category_id FK
    text markdown
    text plain_text
    timestamptz created_at
  }
  CATEGORY {
    uuid id PK
    string normalized_name
    string display_name
  }
  TAG {
    uuid id PK
    string normalized_name
    string display_name
  }
  VERSION_TAG {
    uuid version_id FK
    uuid tag_id FK
  }
  SEARCH_INDEX {
    uuid version_id PK
    int token_count
    string_array lexemes
    tsvector search_vector
  }
  SEARCH_TERM {
    uuid version_id FK
    string term
    int frequency
  }
  CORPUS_STATE {
    int id PK
    bigint revision
    int index_version
  }
~~~

Версии неизменяемы: редакция текста или метаданных создаёт новую версию. Уникальность пары (document_id, version_number), составное ограничение, подтверждающее принадлежность current_version_id данному документу. Первая версия, метаданные и смена указателя пишутся атомарно; промежуточный пустой указатель может существовать только внутри транзакции создания. Отдельное чтение истории разрешено; поиск и статистика только по текущим версиям. Категории/теги нормализуются; их сопоставления версионные. При удалении документа записи истории и связи удаляются согласно явно определённой политике, а статистика активного корпуса обновляется. Решение об авторизованном восстановлении/мягком удалении относится к последующей реализации. Для v2 вводится область доступа пользователя, с уникальностью и статистикой внутри разрешённого корпуса.

## 3. Индексация и собственный BM25

Принять единую нормализацию Unicode NFKC, нижний регистр инвариантно, токены букв/цифр, фильтрация пустых токенов. MVP не обещает полноценную морфологию, синонимы или семантический поиск: отдельные правила для русского/английского языка и технических терминов фиксируются эталонными тестами. Один и тот же поток нормализованных токенов формирует частоты и индекс PostgreSQL с конфигурацией simple. Проверить совпадение лексем PostgreSQL и C#; несовместимые правила корректируются до релиза. GIN-индекс по search_vector используется для отбора кандидатов. Запрос строится безопасно из нормализованных терминов с OR, чтобы не потерять частично совпадающие документы. Не использовать произвольный SQL из пользовательского запроса.

Для текущей версии хранится отдельная производная запись search_indexes с длиной и уникальными лексемами; search_terms хранит частоту каждого термина. DF — число актуальных документов с термином. N — количество актуальных документов, avgdl — сумма их длин / N, а не средняя длина текущих кандидатов или страницы. Статистика вычисляется SQL-запросами по всему актуальному корпусу в едином snapshot; отдельная материализованная таблица DF пока не нужна. Title и plain text участвуют в токенизации; GIN-вектор строится из массива лексем.

Определение:

~~~text
IDF(t) = ln(1 + (N - df(t) + 0.5) / (df(t) + 0.5))
BM25(D,Q) = Σ[t ∈ unique(Q)] IDF(t) *
  (tf(t,D) * (k1 + 1)) /
  (tf(t,D) + k1 * (1 - b + b * |D| / avgdl))
~~~

Начальные параметры k1=1.2, b=0.75. При пустом корпусе/запросе результат пуст; нулевая длина и отсутствующий термин не дают деления на ноль. Параметры валидируются. Прежде чем применять pagination, рассчитать score всех подходящих кандидатов (не сортировать уже обрезанную страницу), затем фильтровать разрешённым способом и стабилизировать порядок по score DESC и id. Фильтры применяются к выдаче; статистика остаётся по всему доступному корпусу, а не текущему фильтру. Отдельно ограничить длину запроса и количество токенов для предсказуемого времени работы. На MVP оценка вычисляется в C#; оптимизация после измерений, без скрытой потери полноты.

IScorer принимает запрос, частоты и статистику корпуса; результат не зависит от HTTP и БД. Замена/добавление TF-IDF и гибридного скоринга в v2 не меняет интерфейс импорта. Обязательные тесты содержат эталонный ручной BM25, пустые коллекции, сохранение статистики после новой версии, удаления и повторного индексирования; устойчивый порядок при одинаковых score.

## 4. Индекс и кэш, согласованность

~~~mermaid
sequenceDiagram
    participant C as Client
    participant A as API
    participant S as Application
    participant P as PostgreSQL
    participant R as Redis
    C->>A: Import / update
    A->>S: Validate and parse
    S->>P: Transaction: version + index + term stats + revision
    P-->>S: Commit
    S-->>C: Success
    C->>A: Search with filters
    A->>S: Normalized query
    S->>P: Read corpus revision
    S->>R: Cache key includes revision
    alt Cache hit
      R-->>S: Results
    else Cache miss
      S->>P: Candidates and stats in one snapshot
      P-->>S: Terms and corpus data
      S->>S: BM25, stable sort, page, highlight
      S->>R: Cache with TTL and captured revision
    end
    S-->>C: Results
~~~

Единая транзакция изменений актуальной версии, поискового индекса, частот терминов и ревизии корпуса. Старый индекс удаляется при создании новой версии; содержимое старой версии остаётся доступным. При смене схемы индекса производные данные перестраиваются на первом поисковом запросе или через локальный POST /api/search/reindex. Чтение кандидатного набора и статистики — согласованный snapshot (например, RepeatableRead); ключ кэша учитывает ревизию, алгоритм/параметры, нормализованный запрос, фильтры, сортировку, страницу, формат результата и область доступа. При вычислении miss сохранить результат под той ревизией, которой соответствует snapshot, не под более новой. Новый запрос после завершённого изменения читает новую ревизию и не получает старый результат. TTL ограничивает хранение старых ключей. Redis недоступен — ограниченный по времени fallback к БД; ошибки Redis не должны разрушать сохранённые документы. При одновременных запросах допускается результат согласованного snapshot, начавшегося до изменения. Для v2 область доступа рассчитывается сервером и изменения прав инвалидируют соответствующий кэш.

Подсветка: результат содержит безопасный обычный текст фрагмента и диапазоны совпадений, а клиент рисует mark-элементы без вставки произвольного HTML.

## 5. Проект API

Пример базового контракта (финализируется при реализации).

| Метод и путь | Назначение |
|---|---|
| POST /api/documents | импорт multipart Markdown и метаданных, 201 |
| GET /api/documents | каталог, фильтры, пагинация |
| GET /api/documents/{id} | текущая версия и метаданные |
| PUT /api/documents/{id} | новая версия; ожидаемая версия для контроля конкурентного изменения |
| DELETE /api/documents/{id} | удалить согласно политике, 204 |
| GET /api/documents/{id}/versions | список версий |
| GET /api/documents/{id}/versions/{version} | конкретная версия |
| GET /api/categories | категории |
| GET /api/tags | теги |
| GET /api/search?q=...&category=...&tag=...&sort=score&page=1&pageSize=20 | поиск |
| POST /api/search/reindex | перестроение производного поискового индекса (локальный стенд) |
| GET /health | liveness (реализовано) |

Ответ поиска: items[{documentId,version, title, author, category,tags, score, snippet, matches}], total, page, pageSize. Входные ограничения и формат ProblemDetails едины; 400 валидация, 404 не найден, 409 конфликт версии, 413 размер загрузки, 503 недоступно обязательное хранилище. В v2 JWT, права на сервере и явные 401/403; без обхода авторизации. Не передавать секреты и исходные тексты в логи.

## 6. Проверки и эксплуатация

Unit: Markdown AST/метаданные, токенизация, BM25, доменные инварианты, ключи кэша. Integration: PostgreSQL/Redis на Testcontainers, транзакции, миграции, импорт, история, фильтры, BM25, hit/miss и инвалидирование. Smoke: /health и OpenAPI. Синтетические корпуса (например, 100/1 000/10 000 документов) и фиксированные запросы; измерить p50/p95 поиска холодного/тёплого, длительность индексации, количество результатов, размеры индекса и окружение. Никаких обещаний по скорости до измерения.

Docker Compose: отдельные контейнеры API, PostgreSQL и Redis в изолированной сети, постоянный том БД. PostgreSQL/Redis не публикуются наружу по умолчанию в серверном окружении, для локальной разработки привязка localhost. Секреты из переменных окружения, пример без паролей. Миграции и резервная копия описываются отдельно. Публичное развёртывание требует JWT, HTTPS, защиты доступа и согласования владельца.

## 7. Выпуск

Спринты GitHub 0–4 ведут до MVP 1.0: исходный код, Compose, README, Swagger/OpenAPI, System Design, техническое описание BM25, презентация, демо-видео. Только подтверждённая ревизия с зелёным CI. Sprint 5–6 — дополнительные функции. Подробнее: [матрица требований](requirements.md).
