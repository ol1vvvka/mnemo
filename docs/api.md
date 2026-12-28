# REST API Mnemo — обязательный MVP

Локальный base URL: `http://127.0.0.1:5080` (Docker Compose) или `https://localhost:7236` (IDE). OpenAPI доступен по `/openapi/v1.json` в Development. В MVP нет аутентификации, поэтому сервис нельзя открывать публично.

| Метод | Путь | Результат |
|---|---|---|
| GET | /health | 200, liveness процесса |
| POST | /api/documents | 201, импорт файла .md/.markdown через multipart/form-data |
| GET | /api/documents | 200, каталог актуальных версий |
| GET | /api/documents/{id} | 200, текущая версия |
| PUT | /api/documents/{id} | 200, новая версия |
| DELETE | /api/documents/{id} | 204, удаление документа и всех версий |
| GET | /api/documents/{id}/versions | 200, список версий |
| GET | /api/documents/{id}/versions/{version} | 200, содержимое указанной версии |
| GET | /api/categories | 200, список категорий |
| GET | /api/tags | 200, список тегов |
| GET | /api/search | 200, полнотекстовый поиск |
| POST | /api/search/reindex | 204, перестроение производного поискового индекса |

## Импорт

Содержимое UTF-8. Файл до 1 048 576 байт, YAML front matter необязателен. Допустимые ключи: title, author, category, tags. Неизвестные/повторяющиеся ключи, незакрытый блок, YAML-якоря и псевдонимы отвергаются. Теги передаются массивом. Заголовок до 200 символов, другие поля до 100, не более 30 тегов. Если title не задан, используется первый заголовок Markdown, затем имя файла.

~~~markdown
---
title: Транзакции SQLite
category: Базы данных
author: Demo
tags: [SQL, SQLite]
---
# Транзакции

SQLite поддерживает атомарные транзакции.
~~~

~~~powershell
curl.exe -F "file=@note.md" http://127.0.0.1:5080/api/documents
~~~

Форма может дополнительно содержать title, author, category и tags (поля формы переопределяют YAML). Параметр file обязателен.

## Версии

~~~json
{
  "markdown": "# SQLite\nНовая редакция.",
  "expectedVersion": 1,
  "category": "Базы данных",
  "tags": ["SQLite"]
}
~~~

PUT создаёт следующую версию атомарно. Устаревший expectedVersion даёт 409. GET versions сохраняет номера и историческое содержимое, обычный поиск включает только актуальную версию. DELETE удаляет документ с историей.

## Поиск

`GET /api/search?q=транзакции%20SQLite&category=Базы%20данных&tag=SQLite&sort=relevance&page=1&pageSize=20`

Параметры: q (до 300 символов и 32 уникальных терминов), category, tag, author, from/to (UTC, [from,to) по времени обновления), sort (relevance, updated, title), page (1..100000), pageSize (1..100). Фильтры категории/тега точные после нормализации, author без учёта регистра. Пустая выдача — 200 с items=[].

Ответ содержит items, total, page, pageSize, revision, scorer, cacheHit. У каждого результата: documentId, versionId, version, title, author, category, tags, score, updatedAt, snippet, matches. matches — диапазоны UTF-16 в обычном тексте snippet; клиент экранирует текст и выделяет диапазоны, не выполняя HTML из документов. Ранжирование производится до пагинации, при равном score порядок стабилизируется по documentId.

CacheHit=true означает подтверждённое чтение результата из Redis. Ревизия корпуса меняется при импорте, новой версии, удалении и перестроении. Redis не является источником истины; при недоступности используется PostgreSQL.

## Ошибки

400 — валидация и неверные параметры; 404 — отсутствующий документ/версия; 409 — конфликт версий; 413 — размер загрузки; 503 — недоступное хранилище/ошибка сохранения. ProblemDetails возвращает ограниченные данные; технические детали и секреты не передаются в ответах.

## Проверка

`scripts/demo.ps1` воспроизводит сквозной сценарий с синтетическим документом, версиями, некорректным вводом, фильтрами и Redis. На публичный сервер с реальными документами скрипт не нацелен.
