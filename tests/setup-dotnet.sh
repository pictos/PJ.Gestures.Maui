#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
installer="$(mktemp)"
trap 'rm -f "$installer"' EXIT
curl -fsSL https://dot.net/v1/dotnet-install.sh -o "$installer"
bash "$installer" --version 11.0.100 --install-dir "$PWD/.dotnet" --no-path
workloads=("$@")
if [ "${#workloads[@]}" -eq 0 ]; then
    case "$(uname -s)" in
        Darwin) workloads=(maui-android maui-ios maui-maccatalyst) ;;
        Linux) workloads=(maui-android) ;;
        *) echo "Use setup-dotnet.ps1 on Windows." >&2; exit 1 ;;
    esac
fi
./.dotnet/dotnet workload install "${workloads[@]}" --version 11.0.100.1
./.dotnet/dotnet --version
./.dotnet/dotnet workload list
