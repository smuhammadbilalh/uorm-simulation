#!/usr/bin/env bash
# Checks the files that git tracks: nothing private, nothing too large, and every Unity asset has its .meta file.
cd "$(git rev-parse --show-toplevel)" || exit 1
bad=0; report() { [ -z "$2" ] || { echo "FAIL $1"; echo "$2" | head -20 | sed 's/^/  /'; bad=1; }; }
files=$(git -c core.quotepath=off ls-files)

report "builds, audio, video and signing files do not belong here" "$(grep -iE '\.(mp3|wav|ogg|mp4|mov|exe|apk|aab|msix|msixupload|pfx|p12|jks|keystore|pem|env)$' <<< "$files")"
report "larger than 25 MB" "$(git -c core.quotepath=off ls-files -s | awk '{print $2}' | git cat-file --batch-check='%(objectsize) %(objectname)' | awk '$1 > 25*1048576 {print $2, int($1/1048576) " MB"}')"

assets=$(grep '^RasulCampus/Assets/' <<< "$files")
have=$(grep -v '\.meta$' <<< "$assets" | sort); meta=$(grep '\.meta$' <<< "$assets" | sed 's/\.meta$//' | sort)
folders=$(awk -F/ '{p=$1; for (i=2; i<NF; i++) {p=p "/" $i; if (i>2) print p}}' <<< "$have" | sort -u)
report "asset without a .meta file" "$(comm -23 <(echo "$have") <(echo "$meta"))"
report ".meta file without its asset" "$(comm -13 <(printf '%s\n%s\n' "$have" "$folders" | sort -u) <(echo "$meta"))"

text=(-- '*.cs' '*.py' '*.ps1' '*.cmd' '*.sh' '*.cpp' '*.mjs' '*.jsx' '*.json' '*.md' '*.txt' '*.xml' '*.yml' '*.html' '*.uss' '*.shader' ':!tools/check.sh')
report "path of somebody's own computer" "$(git grep -nIiE 'C:[\\/]+Users[\\/]+[a-z]' "${text[@]}" | cut -c1-160)"
report "looks like a password or key" "$(git grep -nIE 'BEGIN [A-Z ]*PRIVATE KEY|AKIA[0-9A-Z]{16}|gh[pousr]_[A-Za-z0-9]{30,}|AIza[0-9A-Za-z_-]{35}|sk-[A-Za-z0-9_-]{24,}|rtsp://[^ ]*:[^ ]*@' "${text[@]}" | cut -c1-60)"

[ $bad = 0 ] && echo "All checks passed"; exit $bad
