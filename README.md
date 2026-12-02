# ТКРПП — приложение для автоматизации конспектирования учебных материалов на основе ИИ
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
| План спринта 1 — цель, задачи, story points (лаб. № 4) | [docs/planning/sprint-01.md](docs/planning/sprint-01.md) |
| Тестирование: сценарии, E2E, unit-спецификации (лаб. № 5) | [docs/testing.md](docs/testing.md) |
| CI/CD: пайплайн, процесс ветвления, отчёт (лаб. № 6) | [docs/lab-06-ci-cd.md](docs/lab-06-ci-cd.md) |

## CI/CD

- Изменения вносятся в коротких ветках и вливаются в `development` только через pull request — [CONTRIBUTING.md](CONTRIBUTING.md).
- Пайплайн [`.github/workflows/ci.yml`](.github/workflows/ci.yml) на каждый PR и push в `main`/`development`: restore → build (Release) → проверка форматирования → `dotnet test` → артефакт с результатами тестов.
- Статус последнего прогона — [Actions](https://github.com/ParrotDox/TKRPP/actions/workflows/ci.yml), он же виден в PR как проверка `build-and-test`.


## Запуск

Требуется .NET SDK 10.

```powershell
dotnet run --project src/TKRPP.Server
```

Приложение открывается на [http://localhost:5000](http://localhost:5000), проверка сервера — `/api/health`.

```powershell
dotnet test
```

