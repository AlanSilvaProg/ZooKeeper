#!/usr/bin/env bash
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$(dirname "$0")/build-webgl.ps1" "$@"
