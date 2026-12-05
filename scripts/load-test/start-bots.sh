#!/usr/bin/env bash
# Starts load-test bots inside WSL2: one headless client process per bot, started a stagger apart so they do not
# all connect at once. Bot i (from <first bot>, 1 unless bots are being added to a running set) plays with seed
# <seed base> + i, logs to <log folder>/bot-<iii>.log, and its process ID goes into the pid file as "<pid> <i>".
# The pid file starts empty when the first bot is 1 and grows otherwise. Run by start-bots.ps1, which counts the
# connected bots; this script then waits for every bot it started to exit, which keeps the WSL distribution running.
#
#   start-bots.sh <executable> <log folder> <pid file> <count> <address> <port> <seed base> <stagger ms> [first bot]

set -euo pipefail

executable=$1
log_folder=$2
pid_file=$3
count=$4
address=$5
port=$6
seed_base=$7
stagger_ms=$8
first_bot=${9:-1}

exec >>"$log_folder/bots-launcher.log" 2>&1

stagger_seconds=$(printf '%d.%03d' "$((stagger_ms / 1000))" "$((stagger_ms % 1000))")
last_bot=$((first_bot + count - 1))
if ((first_bot == 1)); then
    : >"$pid_file"
fi

for ((i = first_bot; i <= last_bot; i++)); do
    seed=$((seed_base + i))
    log_file=$(printf '%s/bot-%03d.log' "$log_folder" "$i")
    "$executable" -batchmode -nographics -logFile "$log_file" \
        -bot -botSeed "$seed" -address "$address" -port "$port" </dev/null &
    echo "$! $i" >>"$pid_file"
    echo "Started bot $i (process $!, seed $seed)."

    if ((i < last_bot)); then
        sleep "$stagger_seconds"
    fi
done

wait
echo "Every bot this launcher started has exited."
