# Decision Summary: Options storage and execution model

Date: 2026-10-08

## Context
System libraries and settings live in a user-selectable system folder, but the app must find that folder at start.

## Changes Made
Options are saved as `settings.json` in the system folder; a small pointer file in the app-data folder records the system folder path. Generation and gcode production run on the calling thread; there is no new-version check.

## Decisions And Rationale
The pointer file avoids a registry or environment dependency and keeps the system folder movable. Single-threaded generation is fast enough for P1 acceptance jobs, so WorkerThreads and parallelism were not added; a version check needs a network service that does not exist. See [ui-config-app.md](../implemented/ui-config-app.md).
