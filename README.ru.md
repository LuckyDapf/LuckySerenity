# LuckySerenity

**Языки:** [English](README.md) · [Русский](README.ru.md) · [한국어](README.ko.md)

Windows-утилита для пакетного шифрования и расшифровки файлов в выбранной папке и всех подпапках.

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![Platform](https://img.shields.io/badge/platform-Windows-0078D4?logo=windows&logoColor=white)
![License](https://img.shields.io/badge/license-MIT-green)

---

## Возможности

- Рекурсивное шифрование и расшифровка файлов
- **AES-256-GCM** — аутентифицированное шифрование с проверкой целостности
- **Argon2id** для вывода ключа из пароля (резерв: PBKDF2-SHA256)
- Блочная обработка больших файлов (~1 МБ, низкое потребление памяти)
- Фильтр по расширениям (например: `.txt`, `.docx`, `.pdf`)
- Прогресс в реальном времени: скорость, ETA, текущий файл
- Светлая и тёмная тема интерфейса
- Сохранение последней папки, размеров окна и настроек фильтра

---

## Требования

| | |
|---|---|
| **ОС** | Windows 10 / 11 |
| **Запуск** | [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) |
| **Сборка** | [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) |

---

## Быстрый старт

### Сборка из исходников

```powershell
git clone https://github.com/YOUR_USERNAME/LuckySerenity.git
cd LuckySerenity\LuckySerenity
dotnet build -c Release
```

Запуск:

```powershell
dotnet run -c Release --project LuckySerenity.csproj
```

Или откройте `LuckySerenity.sln` в Visual Studio 2022 и нажмите **F5**.

Готовый exe:

```
LuckySerenity\bin\Release\net8.0-windows\LuckySerenity.exe
```

### Публикация в одну папку

```powershell
cd LuckySerenity
dotnet publish LuckySerenity.csproj -c Release -r win-x64 --self-contained false -o publish
```

Результат — в папке `publish\`.

---

## Использование

1. Выберите папку (кнопка **Обзор** или перетаскивание на окно).
2. Введите пароль и подтвердите его.
3. При необходимости включите фильтр расширений и укажите их через запятую.
4. Нажмите **Зашифровать** или **Расшифровать**.
5. После проверки результата нажмите **Удалить оригиналы**, чтобы удалить незашифрованные файлы, для которых есть `.enc` копия.

> **Важно:** при шифровании создаётся `имя.ext.enc`, исходник остаётся. При расшифровке восстанавливается исходное имя, `.enc` удаляется. Исходники при шифровании **не удаляются автоматически**.

---

## Формат зашифрованного файла

| Поле | Размер | Описание |
|------|--------|----------|
| Magic | 4 B | `LSER` |
| Версия | 1 B | `1` |
| Тип KDF | 1 B | Argon2id или PBKDF2-SHA256 |
| Длина соли | 1 B | 16 |
| Длина nonce-префикса | 1 B | 8 |
| Размер блока | 4 B | little-endian, по умолчанию 1 МиБ |
| Исходный размер | 8 B | little-endian |
| Соль | 16 B | случайная |
| Nonce-префикс | 8 B | случайный |

Каждый блок данных: `длина_блока (4 B) + ciphertext + GCM-тег (16 B)`.

---

## Структура проекта

```
LuckySerenity/
├── .github/workflows/build.yml   # CI-сборка на GitHub Actions
├── LICENSE                       # MIT License
├── README.md                     # English
├── README.ru.md                  # Русский (этот файл)
├── README.ko.md                  # Korean
├── .gitignore
├── .gitattributes
└── LuckySerenity/
    ├── LuckySerenity.sln
    ├── LuckySerenity.csproj
    ├── Program.cs
    ├── MainForm.cs               # UI
    ├── FileProcessor.cs          # Обход папок
    ├── EncryptionService.cs
    ├── DecryptionService.cs
    ├── CryptoHelper.cs           # AES-GCM, Argon2id, заголовок
    ├── SettingsManager.cs
    └── OriginalFileCleanupService.cs
```

---

## Безопасность

- Используйте надёжный уникальный пароль. Восстановление пароля невозможно.
- Всегда проверяйте расшифрованные файлы перед удалением оригиналов.
- У каждого файла своя соль и nonce-префикс.
- GCM-тег обнаруживает изменения; неверный пароль или повреждённые данные приведут к ошибке расшифровки.

---

## Публикация на GitHub (пошагово)

Замените `YOUR_USERNAME` на ваш логин GitHub.

### 1. Создайте репозиторий на GitHub

- Откройте https://github.com/new
- Имя: `LuckySerenity`
- Public или Private
- **Не добавляйте** README, `.gitignore` и license — они уже есть локально
- Нажмите **Create repository**

### 2. Первый push с компьютера

```powershell
cd E:\source\LuckySerenity

git add .
git status
git commit -m "Initial commit: LuckySerenity file encryption utility"
git branch -M main
git remote add origin https://github.com/YOUR_USERNAME/LuckySerenity.git
git push -u origin main
```

### 3. Обновите URL репозитория (опционально)

В файле `LuckySerenity/LuckySerenity.csproj` замените `YOUR_USERNAME` в `<RepositoryUrl>`.

### 4. Через GitHub CLI

```powershell
gh auth login
gh repo create LuckySerenity --public --source=. --remote=origin --push
```

### 5. Создание релиза (опционально)

```powershell
dotnet publish LuckySerenity/LuckySerenity.csproj -c Release -r win-x64 --self-contained true -o artifacts/publish
cd artifacts
Compress-Archive -Path publish\* -DestinationPath LuckySerenity-1.0.0-win-x64.zip

gh release create v1.0.0 LuckySerenity-1.0.0-win-x64.zip --title "v1.0.0" --notes "Первый релиз"
```

---

## Лицензия

Проект распространяется под [MIT License](LICENSE).

Copyright (c) 2026 Lucky
