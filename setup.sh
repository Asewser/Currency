#!/usr/bin/env bash
# Создаёт готовый проект "Конвертер валют" (лаба 4) из файлов в папке Lab4.
# Запуск:  bash setup.sh            (проект появится в ~/Projects/lab4)
#          bash setup.sh /другая/папка
set -euo pipefail

SRC="$(cd "$(dirname "$0")" && pwd)/Lab4"
DEST="${1:-$HOME/Projects/lab4}"

if ! command -v dotnet >/dev/null 2>&1; then
  echo "Не найден dotnet. Для fish выполните: fish_add_path ~/.dotnet" >&2
  exit 1
fi

# sed -i отличается на Linux и macOS
sed_i() {
  if sed --version >/dev/null 2>&1; then sed -i "$@"; else sed -i '' "$@"; fi
}

echo "==> Создаю проект в $DEST"
mkdir -p "$DEST"
cd "$DEST"

echo "==> Создаю четыре проекта из шаблонов"
dotnet new maui -n CurrencyApp -o CurrencyApp --framework net8.0
dotnet new classlib -n CurrencyApp.Core -o CurrencyApp.Core --framework net8.0
dotnet new web -n CurrencyServer -o CurrencyServer --framework net8.0
dotnet new xunit -n CurrencyApp.Tests -o CurrencyApp.Tests --framework net8.0
dotnet new gitignore

# Шаблон web задаёт случайный порт сервера. Нам нужен фиксированный 5080 (он указан в Program.cs)
rm -f CurrencyServer/Properties/launchSettings.json

# На Linux нет iOS и Mac Catalyst, оставляем только Android
if [ "$(uname)" = "Linux" ]; then
  echo "==> Linux: оставляю в проекте только платформу Android"
  sed_i 's|<TargetFrameworks>net8.0-android;net8.0-ios;net8.0-maccatalyst</TargetFrameworks>|<TargetFrameworks>net8.0-android</TargetFrameworks>|' CurrencyApp/CurrencyApp.csproj
fi

echo "==> Связываю проекты между собой"
dotnet add CurrencyApp reference CurrencyApp.Core/CurrencyApp.Core.csproj
dotnet add CurrencyApp.Tests reference CurrencyApp.Core/CurrencyApp.Core.csproj
dotnet add CurrencyApp.Tests reference CurrencyServer/CurrencyServer.csproj
rm -f CurrencyApp.Core/Class1.cs CurrencyApp.Tests/UnitTest1.cs

echo "==> Копирую файлы лабораторной"
cp -r "$SRC/CurrencyApp.Core/." CurrencyApp.Core/
cp -r "$SRC/CurrencyServer/." CurrencyServer/
cp -r "$SRC/CurrencyApp.Tests/." CurrencyApp.Tests/
cp -r "$SRC/CurrencyApp/." CurrencyApp/
mkdir -p .github/workflows
cp "$SRC/.github/workflows/build.yml" .github/workflows/
cp "$SRC/README.md" .

echo "==> Разрешаю http для разработки на Android"
sed_i 's/^\[Application\]/[Application(UsesCleartextTraffic = true)]/' CurrencyApp/Platforms/Android/MainApplication.cs

echo "==> Запускаю тесты"
dotnet test CurrencyApp.Tests || echo "!!! Тесты не прошли или проект не собрался. Пришлите вывод выше."

echo
echo "Готово: $DEST"
echo "Сервер:  dotnet run --project CurrencyServer --urls http://0.0.0.0:5080"
