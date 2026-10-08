#!/bin/bash
# Starts CamAll from source. Usage: ./run.sh [file]
export PATH=$HOME/.dotnet:$PATH
cd "$(dirname "$0")" && dotnet run --project src/CamAll.App -- "$@"
