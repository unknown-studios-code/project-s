#!/usr/bin/env bash
# Prints one load-test sample as "name value" lines, the Prometheus text format the server's own metrics use: the
# time, the host's memory, the server's resident memory while the server runs, then the server's /metrics.
# Run inside WSL2 by run-load-steps.ps1; nobody runs it directly. A part that cannot be read is left out and the
# caller decides what its absence means, so this script does not stop at the first error.
#
#   _read-load-sample.sh <metrics port> <server process ID> <server executable name>

set -uo pipefail

metrics_port=$1
server_pid=$2
server_name=$3

echo "load_test_time_seconds $(date +%s.%N)"

awk '$1 == "MemTotal:" { print "load_test_host_memory_total_kibibytes", $2 }
     $1 == "MemAvailable:" { print "load_test_host_memory_available_kibibytes", $2 }' /proc/meminfo

# The command line check keeps a reused process ID from being read as the server.
if process=$(ps -o rss=,args= -p "$server_pid") && [[ $process == *"/$server_name.x86_64"* ]]; then
    read -r resident _ <<<"$process"
    echo "load_test_server_resident_kibibytes $resident"
fi

curl --silent --fail --max-time 4 "http://127.0.0.1:$metrics_port/metrics"
