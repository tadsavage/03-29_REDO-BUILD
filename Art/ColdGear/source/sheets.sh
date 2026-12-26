S=$(ls -d "$TEMP"/claude/s/357776878*/scratchpad); p=${1:-A}; r="$S/r"
for g in F M; do for k in freezer cooler; do ( a=();for v in ${2:-q b}; do l="";for i in 0 1 2 3; do f="$r/${g}_${k}_${i}_${p}_$v"; [ -f "$f.png" ] && l="$l,$f"; done; a+=("${l#,}"); done; python sheet.py "$S/sheet_${g}_$k.png" "${a[@]}" ) & done; done; wait
