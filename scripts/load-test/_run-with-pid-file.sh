#!/usr/bin/env bash
# Writes this process's ID to a file, then becomes the given command, so the file names the command's process.
# Run inside WSL2 by start-server.ps1; nobody runs it directly.
#
#   _run-with-pid-file.sh <pid file> <command> [arguments...]

set -euo pipefail

pid_file=$1
shift

echo "$$" >"$pid_file"
exec "$@"
