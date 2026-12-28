#!/bin/sh
# usage: job.sh OUT DLL A B ARMY_A ARMY_B FROM TO WEIGHTS|-
# Plays one chunk of a cell's games in one of the machine's slots. Chunks take the slots in the order they came, each holding a ticket in /locks/q
# while it waits, so a cell's last chunk is not left behind by cells that still have many to play.
out=$1; dll=$2; a=$3; b=$4; aa=$5; ab=$6; from=$7; to=$8; w=$9
finished() { [ -s "$out" ] && grep -q ' ended; A ' "$out"; }
finished && exit 0
exec 8>"/locks/chunk-$(printf '%s' "${LAB_CELL:-nocell.$$} $out" | md5sum | cut -c1-24)"
flock 8
finished && exit 0
k=${LAB_SLOTS:-8}
mkdir -p /locks/q /locks/q.new
# The ticket is locked for as long as its chunk waits: one that nobody holds was left by a run that was killed, and whoever waits behind it clears it.
ticket="$(date +%s%N).$(hostname).$$"
exec 7>"/locks/q.new/$ticket"
flock 7
mv "/locks/q.new/$ticket" "/locks/q/$ticket"
behind=0
while :; do
  set -- /locks/q/*
  if [ "$1" = "/locks/q/$ticket" ]; then
    i=1
    while [ "$i" -le "$k" ]; do
      exec 9>"/locks/slot$i"
      if flock -n 9; then
        rm -f "/locks/q/$ticket"
        exec 7>&-
        set -- computer --seeds "$((from - 1))..$to" --a "$a" --b "$b" --army-a "$aa" --army "$ab"
        [ "$w" != "-" ] && set -- "$@" --weights "$w"
        start=$(date +%s)
        dotnet "$dll" "$@" > "$out.tmp.$$" 2>&1
        echo "# elapsed $(( $(date +%s) - start )) s" >> "$out.tmp.$$"
        mv "$out.tmp.$$" "$out"
        exit 0
      fi
      i=$((i + 1))
    done
    sleep 0.2
  else
    if [ ! -e "/locks/q/$ticket" ]; then      # its ticket is gone, as after a clean-up of the queue: it takes a place again
      exec 7>"/locks/q.new/$ticket"; flock 7; mv "/locks/q.new/$ticket" "/locks/q/$ticket"
    fi
    behind=$((behind + 1))
    if [ "$behind" -ge 6 ]; then
      # Cleared one: the next ahead may be of the same killed run, so it looks again at once.
      if [ -e "$1" ] && flock -n "$1" rm -f "$1"; then continue; fi
      behind=0
    fi
    sleep 0.5
  fi
done
