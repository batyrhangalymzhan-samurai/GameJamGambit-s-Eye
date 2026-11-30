#!/usr/bin/env bash
# Сборка и прогон тестов Horse.Core.
#  • если установлен .NET SDK — через dotnet run;
#  • иначе — через dotnet-рантайм и Roslyn, встроенные в Unity Editor (SDK не нужен).
#    Ядро при этом компилируется против netstandard 2.1 из Unity — заодно проверка совместимости.
# Аргументы передаются раннеру: --filter <подстрока>
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/.." && pwd)"
OUT="$ROOT/.build/tests"

if command -v dotnet >/dev/null 2>&1 && [ -n "$(dotnet --list-sdks 2>/dev/null)" ]; then
  exec dotnet run --project "$HERE/Horse.Core.Tests.csproj" -c Release -- "$@"
fi

if [ -z "${UNITY_SCRIPTING:-}" ]; then
  UNITY_SCRIPTING="$(ls -d /Applications/Unity/Hub/Editor/*/Unity.app/Contents/Resources/Scripting 2>/dev/null | sort | tail -n 1 || true)"
fi
if [ -z "$UNITY_SCRIPTING" ] || [ ! -d "$UNITY_SCRIPTING" ]; then
  echo "Нет ни .NET SDK, ни Unity Editor. Задайте UNITY_SCRIPTING=<Unity.app>/Contents/Resources/Scripting" >&2
  exit 2
fi

DOTNET="$UNITY_SCRIPTING/NetCoreRuntime/dotnet"
CSC="$UNITY_SCRIPTING/DotNetSdkRoslyn/csc.dll"
NETSTD="$UNITY_SCRIPTING/NetStandard/ref/2.1.0/netstandard.dll"
FW_VER="$(ls "$UNITY_SCRIPTING/NetCoreRuntime/shared/Microsoft.NETCore.App" | sort | tail -n 1)"

mkdir -p "$OUT"

CORE_SRC=()
while IFS= read -r f; do CORE_SRC+=("$f"); done < <(cd "$ROOT" && find . -name '*.cs' -not -path './Tests~/*' -not -path './.build/*' | sort)
TEST_SRC=()
while IFS= read -r f; do TEST_SRC+=("$f"); done < <(find "$HERE" -name '*.cs' | sort)

CSC_FLAGS=(-nologo -noconfig -nostdlib -langversion:9 -deterministic -nullable:disable -warnaserror+ -nowarn:1591 "-r:$NETSTD")

(cd "$ROOT" && "$DOTNET" "$CSC" "${CSC_FLAGS[@]}" -target:library -doc:"$OUT/Horse.Core.xml" -out:"$OUT/Horse.Core.dll" "${CORE_SRC[@]}")
"$DOTNET" "$CSC" "${CSC_FLAGS[@]}" -target:exe "-r:$OUT/Horse.Core.dll" -out:"$OUT/Horse.Core.Tests.dll" "${TEST_SRC[@]}"

cat > "$OUT/Horse.Core.Tests.runtimeconfig.json" <<JSON
{ "runtimeOptions": { "tfm": "net6.0", "framework": { "name": "Microsoft.NETCore.App", "version": "$FW_VER" } } }
JSON

exec "$DOTNET" "$OUT/Horse.Core.Tests.dll" "$@"
