#!/usr/bin/env bash
# OPS-25: delete the backups the dashboard asked for (ADM-28), then keep the archives by the admin's choice (ADM-29).
# Runs as root from dalan-prune.service (dalan-prune.path: a requests/delete-* file, or a change of requests/retention),
# and from backup.sh after each backup.
# The dalan user writes the requests folder, so its files are only data: a delete takes only an archive name from the file
# name, the retention only the first line "count <1-9999>" or "days <1-9999>". Anything else: BACKUP_KEEP_DAYS.
# Settings (environment): BACKUP_DIR (default /var/backups/dalan), BACKUP_KEEP_DAYS (default 14)
#   DALAN_ROOT   for tests only (default empty, the real /)
set -euo pipefail
root="${DALAN_ROOT:-}"
dir="${BACKUP_DIR:-$root/var/backups/dalan}"
days="${BACKUP_KEEP_DAYS:-14}"
[[ "$days" =~ ^[1-9][0-9]{0,3}$ ]] || days=14
name_ok() { [[ "$1" =~ ^dalan-[A-Za-z0-9-]+\.tar\.gz$ ]]; }
plain() { [ -f "$1" ] && [ ! -L "$1" ]; }

# The deletes the dashboard asked for: each request first, then its archive.
for request in "$dir"/requests/delete-*; do
  [ -e "$request" ] || [ -L "$request" ] || continue
  name="${request##*/delete-}"
  rm -f -- "$request"
  name_ok "$name" || continue
  for path in "$dir/$name" "$dir/uploads/$name"; do
    if plain "$path"; then rm -f -- "$path"; echo "Deleted $name (asked on the dashboard)."; fi
  done
done

keep=days value="$days"
retention="$dir/requests/retention"
pattern='^(count|days) ([1-9][0-9]{0,3})$'
if plain "$retention"; then
  line=$(head -c 100 "$retention" | head -n 1 | tr -d '\r')
  if [[ "$line" =~ $pattern ]]; then keep="${BASH_REMATCH[1]}" value="${BASH_REMATCH[2]}"; fi
fi

# keep_in <folder> <1: never delete the newest>: the archives of a folder, newest first, by the retention.
keep_in() {
  local folder="$1" newest="$2" n=0 name
  [ -d "$folder" ] || return 0
  while IFS= read -r name; do
    name_ok "$name" || continue
    n=$((n + 1))
    [ "$newest" = 1 ] && [ "$n" = 1 ] && continue
    if [ "$keep" = count ]; then
      [ "$n" -gt "$value" ] || continue
    else
      [ -n "$(find "$folder/$name" -maxdepth 0 -mtime "+$value")" ] || continue
    fi
    rm -f -- "$folder/$name"
    echo "Deleted $name (keep $keep $value)."
  done < <(find "$folder" -maxdepth 1 -type f -name 'dalan-*.tar.gz' -printf '%T@ %f\n' | sort -rn | cut -d' ' -f2-)
}
keep_in "$dir" 1
keep_in "$dir/uploads" 0
find "$dir" -maxdepth 1 -type f -name 'dalan-*.dump' -mtime "+$days" -delete
