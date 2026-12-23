# ТКРПП – приложение для автоматизации конспектирования учебных материалов на основе ИИ
[![CI](https://github.com/ParrotDox/TKRPP/actions/workflows/ci.yml/badge.svg)](https://github.com/ParrotDox/TKRPP/actions/workflows/ci.yml)
## Документация

| Раздел | Файлы |
|---|---|
| Пользовательские истории и критерии приёмки (лаб. № 2) | [docs/requirements/user-stories.md](docs/requirements/user-stories.md) |
| Приоритеты MoSCoW (лаб. № 2) | [docs/requirements/moscow.md](docs/requirements/moscow.md) |
| Границы MVP и сценарий демонстрации (лаб. № 2) | [docs/requirements/mvp.md](docs/requirements/mvp.md) |
| Функциональные / нефункциональные требования (лаб. № 2) | [docs/requirements/functional-requirements.md](docs/requirements/functional-requirements.md) · [docs/requirements/non-functional-requirements.md](docs/requirements/non-functional-requirements.md) |
| Архитектура, модули и их границы (лаб. № 3) | [docs/architecture/modules.md](docs/architecture/modules.md) |
| Архитектурная схема системы (диаграмма) | [docs/resources/Architecture.png](docs/resources/Architecture.png) |
| Связи и интерфейсы модулей, JSON-контракт (лаб. № 3) | [docs/architecture/module-interfaces.md](docs/architecture/module-interfaces.md) |
| Обоснование выбора технологий (лаб. № 3) | [docs/architecture/technologies.md](docs/architecture/technologies.md) |
| Бэклог продукта (лаб. № 4) | [docs/planning/backlog.md](docs/planning/backlog.md) |
| План спринта 1 – цель, задачи, story points (лаб. № 4) | [docs/planning/sprint-01.md](docs/planning/sprint-01.md) |
| Контракт API (лаб. № 7) | [openapi.yaml](openapi.yaml) · [Отчёт](docs/miscellaneous/LR7_TKRPP.docx) |
| План спринта 2 и задания участникам | [docs/planning/sprint-02.md](docs/planning/sprint-02.md) |
| Тестирование: сценарии, E2E, unit-спецификации (лаб. № 5) | [docs/testing.md](docs/testing.md) |

## Запуск

Требуется .NET SDK 10.

```powershell
dotnet run --project src/TKRPP.Server
```

Приложение открывается на [http://localhost:5000](http://localhost:5000), проверка сервера – `/api/health`.

База SQLite создаётся при первом запуске в `src/TKRPP.Server/data/tkrpp.db`. Путь можно переопределить настройкой `Storage:DatabasePath`.

```powershell
dotnet test
```

### Генерация карточки (ИИ)

`POST /api/v1/generate` вызывает OpenAI-совместимый Chat Completions API. Секретный ключ в репозиторий не записывается — настройки передаются переменными окружения:

```powershell
$env:Ai__ApiKey = "<ваш ключ>"
$env:Ai__BaseUrl = "https://<провайдер>/v1"
$env:Ai__Model = "<модель>"
dotnet run --project src/TKRPP.Server
```

Дополнительно: `Ai__TimeoutSeconds` (по умолчанию 300 секунд, максимальное ожидание — пять минут) и `Ai__UseJsonMode` (по умолчанию `true`; укажите `false`, если провайдер не поддерживает `response_format: json_object`).

Для диагностики перед запуском задайте `$env:Ai__LogResponses = "true"`. Сервер выведет в консоль запись `AI response` с моделью, настройками и исходным телом успешного HTTP-ответа провайдера ещё до разбора карточки. По умолчанию вывод выключен. Ответ модели может содержать фрагменты загруженного материала.

Пример запроса:

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5000/api/v1/generate `
  -ContentType "application/json" `
  -Body '{"text":"Вода испаряется под действием тепла.","promptSettings":{"detailLevel":"brief","writingStyle":"formal","outputFormat":"conspect","userPrompt":""}}'
```

Если ключ, адрес или модель не заданы, сервер запускается, но маршрут возвращает `500 ERR_INTERNAL` с сообщением «Сервис ИИ не настроен.».

