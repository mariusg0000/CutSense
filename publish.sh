#!/bin/bash
# Publishes the CutSense app as self-contained single-folder builds for Linux and Windows into dist/.
set -e
cd "$(dirname "$0")"
for rid in linux-x64 win-x64; do
  dotnet publish src/CutSense.App/CutSense.App.csproj -c Release -r "$rid" --self-contained -o "dist/$rid"
done
