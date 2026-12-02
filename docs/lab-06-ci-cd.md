# Лабораторная работа № 6. CI/CD: автоматизация сборки и проверок

| | |
|---|---|
| **Вуз** | Пермский национальный исследовательский политехнический университет (ПНИПУ) |
| **Дисциплина** | Проектирование программных систем / командный проект |
| **Тема** | CI/CD: автоматизация сборки и проверок |
| **Команда** | Максим (Team Lead, бэкенд), Александр (парсинг документов), Егор (UI), Данил (тестирование) |
| **Репозиторий** | https://github.com/ParrotDox/TKRPP |

> **Перед сдачей:** вставьте официальный титульный лист ПНИПУ с ФИО всех участников,
> номерами групп и подписью преподавателя. В этом файле — содержательная часть отчёта.

## 1. О проекте

**ТКРПП** — локальное веб-приложение для автоматизации конспектирования учебных
материалов с помощью ИИ. Пользователь загружает учебный файл (PDF/TXT), сервер
извлекает текст, а модуль ИИ формирует по нему учебную карточку (конспект, задания,
ключевые слова). Архитектура — локальное клиент-серверное приложение: ASP.NET Core
Minimal API на `localhost` и браузерный интерфейс на JavaScript.

| Модуль | Где в репозитории | Стек |
|---|---|---|
| UI | `src/TKRPP.Server/wwwroot/` | HTML5 / CSS3 / JS |
| Обработка документов (парсер) | `src/TKRPP.Documents/` | C#, PdfPig |
| API-слой | `src/TKRPP.Server/` | ASP.NET Core Minimal API, .NET 10 |
| Тесты | `tests/TKRPP.Documents.Tests/`, `tests/TKRPP.Server.Tests/` | xUnit |

## 2. Рабочий процесс «ветка → pull request → проверки → merge»

Правила зафиксированы в репозитории — [CONTRIBUTING.md](../CONTRIBUTING.md):

1. Задача с канбан-доски → короткая ветка от `development`
   (`feature/T-04-parse-upload`, `fix/empty-file-code`, `docs/lab-06-ci-cd`).
2. Прямые коммиты в `main` и `development` запрещены.
3. Готовая ветка вливается только через pull request.
4. Условия слияния: зелёный CI (`build-and-test`) и минимум одно одобрение коллеги.
5. Красный PR не вливается; красная сборка чинится в первую очередь.
6. `development` → `main` — отдельным релизным PR после демонстрации спринта.

Проверки запускаются автоматически при открытии PR и при каждом новом коммите в нём;
результат виден в разделе **Checks** на странице PR. Слияние возможно только после
того, как GitHub покажет зелёный статус.

Исторические примеры: PR #2 (каркас сервера и парсер) и PR #3 (вёрстка UI) влиты в
`development` через pull request.

## 3. Реализованный тест из лабораторной № 5

Взят успешный сценарий **UT-01** из [docs/testing.md](testing.md):

| № | Модуль / функция | Вход | Ожидаемый выход | Класс случая |
|---|---|---|---|---|
| UT-01 | Парсинг / `ParsePdf` | валидный PDF с текстовым слоем (2 страницы, известные слова) | непустая строка, содержит выборочные слова документа, порядок текста сохранён | успешный |

Реализация — `tests/TKRPP.Documents.Tests/DocumentParserTests.cs`:

```csharp
[Fact]
public async Task UT_01_ParsePdf_ValidPdf_ReturnsText()
{
    var pdf = PdfFixtures.Create(
        "Lecture one: sorting algorithms",
        "Lecture two: data structures");

    var result = await ParsePdfAsync(pdf);

    Assert.True(result.IsSuccess);
    Assert.Equal(ParseErrorCode.None, result.Error);
    Assert.NotNull(result.Text);
    Assert.False(string.IsNullOrWhiteSpace(result.Text));

    Assert.Contains("sorting", result.Text, StringComparison.Ordinal);
    Assert.Contains("algorithms", result.Text, StringComparison.Ordinal);
    Assert.Contains("structures", result.Text, StringComparison.Ordinal);

    // Порядок текста сохраняется: сначала первая страница, затем вторая.
    Assert.True(
        result.Text.IndexOf("Lecture one", StringComparison.Ordinal) <
        result.Text.IndexOf("Lecture two", StringComparison.Ordinal));
}
```

Тест построен по схеме «подготовить → выполнить → проверить»: PDF-фикстура
генерируется в памяти (PdfPig `PdfDocumentBuilder`), разбирается реальным парсером,
результат проверяется осмысленными утверждениями. Бинарные файлы в репозиторий не
коммитятся, сеть не используется.

Дополнительно реализованы UT-02…UT-05 (отрицательный и граничные случаи), тесты
API-слоя (11 штук) и проверка производительности: PDF на 20 страниц разбирается
быстрее 3 секунд (требование НФТ).

**Запуск всех проверок одной командой:**

```powershell
dotnet test
```

Результат на текущем `development`: **25 тестов, все пройдены**.

## 4. CI-пайплайн

Конфигурация — [`.github/workflows/ci.yml`](../.github/workflows/ci.yml), GitHub Actions.

```yaml
name: CI

on:
  pull_request:
    branches: [ main, development ]
  push:
    branches: [ main, development ]
  workflow_dispatch:

permissions:
  contents: read

concurrency:
  group: ci-${{ github.workflow }}-${{ github.ref }}
  cancel-in-progress: true

env:
  DOTNET_NOLOGO: true
  DOTNET_CLI_TELEMETRY_OPTOUT: true
  DOTNET_SKIP_FIRST_TIME_EXPERIENCE: true

jobs:
  build-and-test:
    name: build-and-test
    runs-on: ubuntu-latest
    timeout-minutes: 15
    steps:
      - name: Checkout repository
        uses: actions/checkout@v5

      - name: Setup .NET SDK
        uses: actions/setup-dotnet@v5
        with:
          dotnet-version: '10.0.x'

      - name: Cache NuGet packages
        uses: actions/cache@v4
        with:
          path: ~/.nuget/packages
          key: ${{ runner.os }}-nuget-${{ hashFiles('**/*.csproj') }}
          restore-keys: |
            ${{ runner.os }}-nuget-

      - name: Restore dependencies
        run: dotnet restore TKRPP.sln

      - name: Build
        run: dotnet build TKRPP.sln --configuration Release --no-restore

      - name: Check formatting
        run: dotnet format TKRPP.sln --verify-no-changes --no-restore --verbosity minimal

      - name: Run tests (UT-01..UT-05 + API)
        run: >
          dotnet test TKRPP.sln
          --configuration Release --no-build
          --logger "trx;LogFilePrefix=tests"
          --results-directory TestResults

      - name: Upload test results
        if: always()
        uses: actions/upload-artifact@v5
        with:
          name: test-results
          path: TestResults/**/*.trx
          if-no-files-found: warn
```

**Триггеры.** `pull_request` в `main` и `development` — пайплайн запускается при
открытии PR и при каждом новом коммите в ветке PR (это и есть контрольная точка
перед слиянием). `push` в те же ветки — страховка: основная ветка не остаётся без
проверки. `workflow_dispatch` — ручной запуск для отладки.

**Шаги и порядок (от дешёвого к дорогому).**

| № | Шаг | Что делает | Зачем |
|---|---|---|---|
| 1 | Checkout repository | забирает код | старт на чистой виртуалке |
| 2 | Setup .NET SDK | ставит .NET 10 | воспроизводимое окружение |
| 3 | Cache NuGet packages | кэш `~/.nuget/packages` по хешу `.csproj` | ускорение повторных прогонов |
| 4 | Restore dependencies | `dotnet restore` | восстановление пакетов |
| 5 | Build | `dotnet build -c Release` | ловит ошибки компиляции раньше тестов |
| 6 | Check formatting | `dotnet format --verify-no-changes` | линтер: единый стиль кода |
| 7 | Run tests | `dotnet test -c Release --no-build` | UT-01…UT-05 + тесты API |
| 8 | Upload test results | артефакт `.trx` | отчёт о прогоне доступен из PR |

`concurrency` с `cancel-in-progress` отменяет устаревший прогон, если в ветку PR
прилетел новый коммит: проверяется только актуальное состояние. Права workflow
ограничены `contents: read` — токен CI не может писать в репозиторий.

**Результат прогона:** статус (зелёный/красный) в PR, полный лог шагов, артефакт с
результатами тестов.

## 5. Демонстрация работы пайплайна (красный → зелёный)

Сценарий (один PR, три состояния):

1. **Зелёный.** Ветка с корректным изменением (этот отчёт и доработка пайплайна) →
   PR в `development` → все шаги зелёные, слияние доступно.
2. **Красный.** В той же ветке намеренно ломается тест UT-01 (например,
   `Assert.Contains("sorting", ...)` заменяется на заведомо ложное утверждение) →
   коммит в PR → шаг «Run tests» падает, PR красный, кнопка слияния заблокирована.
3. **Зелёный.** Поломка исправляется отдельным коммитом → пайплайн снова зелёный,
   PR можно вливать.

**Скриншоты для отчёта (вставить):**

| Состояние | Что должно быть видно | Скриншот |
|---|---|---|
| Зелёный прогон | PR, блок «All checks have passed», зелёная галочка `build-and-test` | `docs/resources/lab-06-green.png` |
| Красный прогон | PR, «Some checks were not successful», красный крестик, «Merging is blocked» | `docs/resources/lab-06-red.png` |
| После починки | снова зелёный статус, кнопка «Merge pull request» активна | `docs/resources/lab-06-fixed.png` |

## 6. Защита основной ветки

По данным GitHub API ветки `main` и `development` помечены как `protected`.
Условия слияния задаются в Settings → Branches → Branch protection rules и должны
быть приведены к следующему виду:

| Правило | `main` | `development` | Статус |
|---|---|---|---|
| Require a pull request before merging | да | да | проверить |
| Require approvals (минимум 1) | 1 | 1 | проверить |
| Require status checks to pass (`build-and-test`) | да | да | проверить |
| Require branches to be up to date before merging | да | да | проверить |
| Запрет force-push и удаления ветки | да | да | проверить |

При красном пайплайне проверка `build-and-test` не проходит, слияние недоступно —
именно это и защищает основную ветку от неработающего кода. Подтверждение — скриншот
настроек `docs/resources/lab-06-protection.png` и кнопка «Merging is blocked» на
красном PR.


## 7. Секреты

В репозитории **нет** паролей, ключей и токенов: проверено поиском по коду и истории
(`api_key`, `password`, `token`, `secret`, `sk-…` — совпадений нет, кроме имени
параметра `CancellationToken`). Проекту на текущем этапе секреты не нужны: парсер
работает локально, база SQLite — файл на диске, внешний API ИИ подключается в
спринте 2.

Когда секреты появятся (ключ API ИИ), они будут храниться в GitHub Actions Secrets и
передаваться в код через переменные окружения; локально — в файле `.env`, который
добавлен в `.gitignore`. В коде — только чтение по имени переменной.

## 8. Дополнительное задание

Контейнеризация и деплой (Docker/staging) в рамках лабораторной не выполнялись:
обязательный минимум закрыт, приложение локальное (SQLite + `localhost`), внешнего
хостинга у проекта нет.

## 9. Ответы на контрольные вопросы

**1. Что такое непрерывная интеграция и почему изменения выгодно вливать часто и
небольшими порциями? Как это связано с «интеграцией большим взрывом»?**

CI — практика частого слияния изменений в общую ветку с автоматической сборкой и
тестами на каждое изменение. Маленькие порции проще проверить и откатить, конфликты
возникают реже и локализованы. «Интеграция большим взрывом» — противоположный подход,
когда ветки живут месяцами и сливаются в конце: ошибки накапливаются, конфликты
разрастаются, а причина поломки неочевидна. CI превращает интеграцию из редкого
болезненного события в постоянный дешёвый процесс.

**2. Что означают «зелёная» и «красная» сборка? Почему основную ветку держат зелёной
и почему красную сборку чинят в первую очередь?**

Зелёная — сборка прошла, все тесты успешны; красная — хотя бы один шаг упал. Из
основной ветки все берут код, поэтому её поломка блокирует работу всей команды:
невозможно ни вливать изменения, ни выпускать версии, а новые ошибки наслаиваются на
старую. Поэтому красную сборку чинят первой, а не «когда дойдут руки».

**3. Из каких шагов состоит ваш пайплайн и в каком порядке они идут? Почему порядок
«от дешёвого к дорогому»?**

Checkout → установка .NET → кэш NuGet → restore → build → проверка форматирования →
тесты → выгрузка артефакта. Сборка дешевле и быстрее тестов, а падение компиляции
делает прогон тестов бессмысленным, поэтому сборка идёт раньше. Ранний выход на
дешёвом шаге экономит время и минуты CI.

**4. Как связаны pull request, автоматические проверки и защита основной ветки? Что
именно не даёт сломанному коду попасть в `main`?**

PR — контрольная точка: он запускает проверки и показывает их статус. Защита ветки
требует, чтобы перед слиянием были зелёные обязательные проверки и одобрение
рецензента. Даже если разработчик нажмёт «Merge», GitHub не даст этого сделать при
красном статусе — сломанный код физически не попадает в защищённую ветку.

**5. Почему секреты нельзя коммитить и где их хранят вместо этого?**

Git хранит всю историю: удалённый из последнего коммита пароль остаётся в предыдущих,
и любой, у кого есть доступ к репозиторию (или к его форку), может его достать.
Секреты хранят вне кода: в защищённых переменных CI (GitHub Actions Secrets), в
менеджере секретов, локально — в файле из `.gitignore`; в коде используется только имя
переменной окружения. При утечке секрет нужно не удалять, а отзывать и перевыпускать.

**6. Чем непрерывная поставка отличается от непрерывного развёртывания? Зачем нужны
отдельные окружения?**

Непрерывная поставка (continuous delivery) — каждая успешная сборка готова к
выкатке, но решение о выкатке принимает человек. Непрерывное развёртывание
(continuous deployment) — выкатка происходит автоматически после зелёных проверок.
Отдельные окружения (dev/staging/prod) нужны, чтобы проверять изменения на
приближенных к боевым данным до того, как их увидят пользователи: на staging
ловятся ошибки конфигурации и миграций, а prod остаётся стабильным.

## Приложение А. Локальный запуск проверок

```powershell
dotnet restore TKRPP.sln
dotnet build TKRPP.sln --configuration Release
dotnet format TKRPP.sln --verify-no-changes
dotnet test TKRPP.sln --configuration Release
dotnet run --project src/TKRPP.Server   # http://localhost:5000
```

Требуется .NET SDK 10.
