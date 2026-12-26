S=$(ls -d "$TEMP"/claude/s/357776878*/scratchpad); r="$S/r"
bash run.sh .75 q all $1 | grep -vE "^##"; a=()
for k in "F_freezer" "F_cooler" "M_freezer" "M_cooler"; do l="";for i in 0 1 2 3; do l="$l,$r/${k}_${i}_$1_q";done; a+=("${l#,}");done
python sheet.py "$S/pose_$1.png" "${a[0]},${a[1]#}" "${a[2]},${a[3]}"
