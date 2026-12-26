# bash staff_run.sh POSE VIEWS SCALE   both bodies side by side, then sheets s_F.png / s_M.png
S=C:/Users/MURILLO/AppData/Local/Temp/claude/s/357776878299/scratchpad; B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"
for g in F M; do "$B" -b "$S/base_$g.blend" -P staff_render.py -- $g "$S/st/staff.blend" "$S/r" $1 $2 $3 > "$S/st/log_$g.txt" 2>&1 & done; wait
grep -hE "##|Error|rror:|line [0-9]" "$S"/st/log_?.txt
for g in F M; do a=(); for v in ${2//,/ }; do for k in fz co; do l=""; for i in 0 1 2 3 4 5; do l="$l,$S/r/s_${g}_${k}_${i}_$1_$v"; done; a+=("${l#,}"); done; done; python sheet.py "$S/st/s_$g.png" "${a[@]}"; done
