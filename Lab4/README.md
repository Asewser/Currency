# Конвертер валют — лабораторная 4 (.NET MAUI, MVVM, свой сервер, тесты)

Приложение берёт курсы ЦБ РФ **не напрямую**, а через собственный web-сервер, который кеширует ответы
cbr-xml-daily.ru. Если на выбранную дату курсов нет, приложение идёт по дням назад до ближайшего курса
и пишет в подсказке, на какую дату курс найден. Дата, валюты, введённые значения и курсы запоминаются.

## Структура решения

| Проект | Что внутри |
|---|---|
| `CurrencyServer` | web-сервер (ASP.NET Core): `GET /api/rates/{yyyy-MM-dd}`, кеш в памяти, заголовок `X-Cache: HIT/MISS` |
| `CurrencyApp.Core` | модели, клиент сервера, поиск ближайшего дня, **ViewModel**. Не зависит от MAUI, поэтому тестируется на обычном .NET |
| `CurrencyApp.Tests` | unit-тесты xUnit: ViewModel, репозиторий, разбор JSON, кеш сервера |
| `CurrencyApp` | приложение MAUI: страница (View) и сервисы, которые подключают настоящие сервер и хранилище |

## Как создать проект с нуля

Папка проекта должна быть вне Рабочего стола и Документов (их синхронизирует iCloud).

```
mkdir -p ~/Projects/lab4 && cd ~/Projects/lab4

dotnet new maui -n CurrencyApp -o CurrencyApp --framework net8.0
dotnet new classlib -n CurrencyApp.Core -o CurrencyApp.Core --framework net8.0
dotnet new web -n CurrencyServer -o CurrencyServer --framework net8.0
dotnet new xunit -n CurrencyApp.Tests -o CurrencyApp.Tests --framework net8.0
dotnet new gitignore
```

**Только на Linux (Arch):** уберите из `CurrencyApp/CurrencyApp.csproj` платформы, которых там нет:
```
sed -i 's|<TargetFrameworks>net8.0-android;net8.0-ios;net8.0-maccatalyst</TargetFrameworks>|<TargetFrameworks>net8.0-android</TargetFrameworks>|' CurrencyApp/CurrencyApp.csproj
```

Свяжите проекты и удалите лишние файлы шаблонов:
```
dotnet add CurrencyApp reference CurrencyApp.Core/CurrencyApp.Core.csproj
dotnet add CurrencyApp.Tests reference CurrencyApp.Core/CurrencyApp.Core.csproj
dotnet add CurrencyApp.Tests reference CurrencyServer/CurrencyServer.csproj
rm CurrencyApp.Core/Class1.cs CurrencyApp.Tests/UnitTest1.cs
```

Android по умолчанию запрещает обычный http. Для разработки (сервер на вашем компьютере) разрешите его:
```
sed -i 's/^\[Application\]/[Application(UsesCleartextTraffic = true)]/' CurrencyApp/Platforms/Android/MainApplication.cs
```
(если сервер размещён в интернете по https, этот шаг не нужен).

Скопируйте файлы:
1. `CurrencyApp.Core/Models`, `Services`, `ViewModels` → в проект `CurrencyApp.Core`.
2. `CurrencyServer/Program.cs` (заменяет файл шаблона), `CbrProxy.cs`, `Dockerfile` → в проект `CurrencyServer`.
3. Все `*.cs` из `CurrencyApp.Tests` → в проект `CurrencyApp.Tests`.
4. В проект `CurrencyApp`: `Services/`, `MainPage.xaml`, `MainPage.xaml.cs` (последние два заменяют файлы шаблона).
5. `.github/workflows/build.yml` → в корень репозитория.

## Тесты

```
dotnet test CurrencyApp.Tests
```

## Запуск

1. Сервер (оставьте это окно открытым):
   ```
   dotnet run --project CurrencyServer --urls http://0.0.0.0:5080
   ```
   Параметр `--urls` обязателен: без него `dotnet run` берёт случайный порт из `Properties/launchSettings.json`,
   и приложение не найдёт сервер. В консоли должна появиться строка `Now listening on: http://0.0.0.0:5080`.
   Проверка в браузере: `http://localhost:5080/api/rates/2020-10-16` (при повторном запросе
   заголовок `X-Cache` будет `HIT`). Если порт закрыт файрволом, откройте 5080.
2. Приложение в эмуляторе (адрес `http://10.0.2.2:5080/` уже указан в `AppServices.cs`):
   ```
   dotnet build CurrencyApp/CurrencyApp.csproj -t:Run -f net8.0-android
   ```
   На Linux добавьте `-p:AndroidSdkDirectory=$ANDROID_HOME -p:JavaSdkDirectory=/usr/lib/jvm/java-17-openjdk`.

## Свой сервер в интернете

Сервер можно запустить в Docker: `cd CurrencyServer && docker build -t currency-server . && docker run -p 5080:8080 currency-server`.
Для APK с GitHub сервер должен быть доступен телефону: разместите его на любом хостинге, который
запускает Docker или .NET, и впишите его адрес в `ServerUrl` в `CurrencyApp/Services/AppServices.cs`.

## GitHub

```
git init
git add .
git commit -m "Currency converter: MVVM, server with cache, tests"
git branch -M main
git remote add origin https://github.com/ЛОГИН/ИМЯ_РЕПО.git
git push -u origin main
```

На вкладке Actions запустятся тесты, затем сборка сервера и APK (Artifacts). Для Releases: `git tag v1.0` и `git push origin v1.0`.

## Если тесты не собираются

Ошибка про `MemoryCache` или `Microsoft.Extensions.Caching.Memory` в `CurrencyApp.Tests`: добавьте в `CurrencyApp.Tests.csproj`
внутрь любого `<ItemGroup>` строку `<FrameworkReference Include="Microsoft.AspNetCore.App" />`.
