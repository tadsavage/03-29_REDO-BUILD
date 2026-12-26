# bash run.sh SCALE VIEWS NUMS POSE [jobs...]   e.g. bash run.sh .9 q,b all A "F freezer" "M cooler"
S=$(ls -d "$TEMP"/claude/s/357776878*/scratchpad); mkdir -p "$S/r"; B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"
sc=$1; v=$2; n=$3; p=$4; shift 4; [ $# = 0 ] && set -- "F freezer" "F cooler" "M freezer" "M cooler"; rm -f "$S"/log_*
for x in "$@"; do a=($x); "$B" -b "$S/base_${a[0]}.blend" -P render.py -- ${a[0]} ${a[1]} "$S/r" $sc $v $n $p > "$S/log_${a[0]}_${a[1]}.txt" 2>&1 & done; wait
grep -hE "##|Error|rror:|line [0-9]" "$S"/log_*.txt | sort | uniq
