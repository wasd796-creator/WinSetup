<div align="center">
  <img src="docs/logo.png" width="112" alt="WinSetup">
  <h1>WinSetup</h1>
  <p><b>Установка программ и драйверов для Windows в один клик.</b><br>
  Лёгкий нативный установщик на C# + WinForms, который работает поверх <code>winget</code>.</p>
</div>

<div align="center">

[![Release](https://img.shields.io/github/v/release/wasd796-creator/WinSetup?style=for-the-badge&logo=github&label=Release)](https://github.com/wasd796-creator/WinSetup/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/wasd796-creator/WinSetup/total?style=for-the-badge&logo=github)](https://github.com/wasd796-creator/WinSetup/releases)
[![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?style=for-the-badge&logo=windows11&logoColor=white)](#-системные-требования)
[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](#-сборка-из-исходников)
[![License](https://img.shields.io/github/license/wasd796-creator/WinSetup?style=for-the-badge)](LICENSE)

</div>

---

## ✨ Почему WinSetup

- **95 приложений в каталоге** — браузеры, игры, общение, мультимедиа, утилиты, разработка, офис, компоненты и драйверы.
- **4 готовых пресета** — «Базовый», «Геймер», «Программист», «Офис».
- **Установка строго по очереди** — winget не любит параллельные запуски, поэтому очередь идёт по одной программе.
- **Один вызов `winget list` на старте** — установленные программы определяются сразу для всего каталога, без тормозов интерфейса.
- **Гибкие параметры** — папка установки (если поддерживается), `--override`, архитектура `x64/x86/arm64`, версия пакета и переустановка.
- **Живой лог** — прогресс и ошибки winget в реальном времени, с корректной кодировкой UTF-8.
- **Отмена очереди** — кнопка «Стоп» завершает текущий дочерний процесс.
- **Автозагрузка** — ярлык в папке автозагрузки без прав администратора.
- **Сохранение профиля** — выбранные программы, порядок очереди, пути и параметры в `profile.json`.
- **Современный интерфейс** — WinForms с High-DPI, карточками, поиском в реальном времени, фильтрами и собственными иконками 256×256.
- **Никаких зависимостей** — self-contained single-file `.exe`, .NET устанавливать не нужно.

## 📸 Скриншот

![Интерфейс WinSetup](docs/screenshot.png)

## 🚀 Быстрый старт

1. Скачайте установщик со страницы **[Releases](https://github.com/wasd796-creator/WinSetup/releases/latest)**:
   `WinSetup-Setup-1.0.0.exe`.
2. Запустите его и следуйте шагам мастера. Установка по умолчанию — в `Program Files\WinSetup`.
3. Запустите **WinSetup** с рабочего стола или из меню «Пуск».
4. Выберите пресет или нужные программы, при желании настройте параметры и нажмите **«Установить выбранные»**.

> [!NOTE]
> Код не подписан сертификатом, поэтому Windows SmartScreen может предупредить о неизвестном издателе. Проверить исходники и собрать `.exe` самостоятельно можно по инструкции ниже.

### Системные требования

| | |
|---|---|
| ОС | Windows 10 (1809+) или Windows 11, x64 |
| Для установки программ | `winget` (App Installer из Microsoft Store) |
| Для сборки | .NET 8 SDK, Inno Setup 6 или 7 |

## 🎁 Пресеты

| Пресет | Приложений | Что внутри |
|---|---:|---|
| **Базовый** | 11 | Chrome, 7-Zip, WinRAR, Telegram, VLC, Notepad++, PowerToys, qBittorrent, LibreOffice, Acrobat Reader, VC++ 2015–2022 (x64) |
| **Геймер** | 32 | Steam, Epic Games, EA App, Ubisoft Connect, GOG Galaxy, Battle.net, Discord, Telegram, Яндекс Браузер, Zapret, TG WS Proxy, NVIDIA App, Chrome, Prism Launcher, OBS Studio, WinRAR, 7-Zip, VLC, VC++ 2015–2022 (x64/x86), MSI Center, RTSS, MSI Afterburner, Viber, Spotify, Яндекс Музыка, WhatsApp, Everything, Notepad++, qBittorrent, PowerToys, ShareX |
| **Программист** | 12 | VS Code, Git, Python 3.12, Node.js LTS, Docker Desktop, Windows Terminal, Postman, DBeaver, Notepad++, PowerToys, 7-Zip, Chrome |
| **Офис** | 13 | Chrome, Telegram, WhatsApp, Zoom, 7-Zip, WinRAR, VLC, LibreOffice, ONLYOFFICE, SumatraPDF, Acrobat Reader, Notion, Obsidian |

## 🗂 Каталог программ

В `apps.json` собрано **95 приложений** в 9 категориях:

| Категория | Кол-во | Категория | Кол-во |
|---|---:|---|---:|
| Утилиты | 28 | Разработка | 12 |
| Мультимедиа | 13 | Офис | 9 |
| Игры | 12 | Общение | 7 |
| Компоненты | 4 | Браузеры | 6 |
| Драйверы | 4 | | |

Помимо обычных пакетов winget каталог поддерживает:

- **Microsoft Store** — например, WhatsApp и NVIDIA App;
- **прямые ссылки** (`directUrl`) — Visual C++ Redistributable с `aka.ms`;
- **GitHub Releases** (`githubRepo` + `assetPattern`) — Zapret и TG WS Proxy;
- **драйверы Windows Update** (`driverClasses`) — видео, чипсет, звук, сеть/Wi-Fi.

## ⚙️ Как это работает

```text
Каталог apps.json ──► выбор пользователя ──► очередь установки
                                                │
                     winget list (один раз) ────┤
                                                ▼
                              последовательный запуск winget / directUrl / GitHub
                                                │
                                                ▼
                                     stdout + stderr в живой лог
```

- Базовые флаги: `--disable-interactivity --silent --accept-package-agreements --accept-source-agreements`.
- `--location "Путь"` передаётся только программам с `supportsLocation: true`.
- Отмена очереди завершает текущий процесс и останавливает установку следующих пакетов.
- Иконки лежат в `icons/<ключ>.png`; если файла нет, она докачивается в фоне и кэшируется.

## 🛠 Сборка из исходников

### Требования

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Inno Setup 6 или 7](https://jrsoftware.org/isinfo.php) — только для создания установщика

### 1. Обычная сборка `.exe`

```bat
build.bat
```

Результат: `dist\WinSetup.exe` (self-contained, single-file, ~63 МБ) вместе с `apps.json` и папкой `icons`.

Вручную:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist
```

### 2. Сборка установщика

```bat
make-installer.bat
```

Скрипт:

1. собирает `dist\WinSetup.exe`;
2. складывает в `installer\stage` **exe, иконку `app.ico`, `apps.json` и папку `icons`**;
3. компилирует `installer\WinSetup.iss` через `ISCC.exe`;
4. создаёт `release\WinSetup-Setup-1.0.0.exe`.

Установщик ставит WinSetup в `Program Files\WinSetup`, создаёт ярлыки в «Пуск» и (опционально) на рабочем столе, а при удалении очищает `profile.json` и папку `icons`.

### 3. Автоматическая сборка на GitHub

Workflow [`.github/workflows/release.yml`](.github/workflows/release.yml) запускается при пуше тега `v*` или вручную:

```bat
git tag v1.0.0
git push origin v1.0.0
```

Он собирает `.exe`, устанавливает Inno Setup, компилирует установщик и прикрепляет его к GitHub Release.

## 📁 Структура проекта

```text
WinSetup/
├─ Program.cs              # точка входа, DPI, защита от повторного запуска
├─ MainForm.cs             # главный экран: каталог, очередь, параметры, лог
├─ Winget.cs               # winget list / install, directUrl, GitHub Releases
├─ Catalog.cs              # модели, apps.json, profile.json
├─ Theme.cs                # тема, отрисовка карточек и загрузка иконок
├─ Autostart.cs            # ярлык автозагрузки через .lnk
├─ apps.json               # каталог 95 программ и пресеты
├─ icons/                  # 93 иконки 256×256
├─ app.ico                 # иконка приложения
├─ installer/
│  ├─ WinSetup.iss         # скрипт Inno Setup
│  └─ stage/               # exe + иконка + каталог + icons (генерируется)
├─ docs/                   # скриншот и логотип для README
├─ build.bat               # сборка dist\WinSetup.exe
├─ make-installer.bat      # сборка установщика
└─ .github/workflows/      # CI/CD для релизов
```

## ➕ Добавить программу в каталог

Добавьте объект в массив `apps` файла `apps.json`:

```json
{
  "id": "Vendor.App",
  "name": "Название",
  "category": "Утилиты",
  "description": "Короткое описание.",
  "domain": "example.com",
  "supportsLocation": true
}
```

- `id` — обычно совпадает с ID пакета winget; для Store-пакетов укажите `wingetId`.
- `domain` — домен для иконки: положите файл `icons/<domain>.png` (256×256).
- Если у нескольких программ общий домен, задайте `"icon": "уникальный-ключ"` и положите `icons/уникальный-ключ.png`.
- Для прямых ссылок используйте `directUrl` и `silentArgs`, для GitHub — `githubRepo` и `assetPattern`.

## 🤝 Участие

Нашли баг или хотите добавить программу? Открывайте [Issue](https://github.com/wasd796-creator/WinSetup/issues) или Pull Request. Для крупных изменений сначала опишите идею в issue.

## 📄 Лицензия

Проект распространяется по лицензии [MIT](LICENSE).

WinSetup — независимый инструмент и не связан с Microsoft. Названия и логотипы программ принадлежат их правообладателям; установка пакетов выполняется через официальный `winget` и источники разработчиков.
