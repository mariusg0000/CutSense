#!/bin/bash
# Publishes the CamAll app as self-contained single-folder builds for Linux and Windows into dist/.
set -e
cd "$(dirname "$0")"
for rid in linux-x64 win-x64; do
  dotnet publish src/CamAll.App/CamAll.App.csproj -c Release -r "$rid" --self-contained -o "dist/$rid"
done
