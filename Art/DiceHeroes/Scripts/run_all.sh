# bash run_all.sh [transform|walk NAMES...]   renders the frames, saves the .blend files to out/blend and the FBX files next to the other results
BL="/c/Program Files/Blender Foundation/Blender 5.3/blender.exe"; PW="$(cd "$(cygpath -u "$(cat outdir.txt)")" && pwd -W)"
mkdir -p out/blend
kind="$1"; shift
for c in "$@"; do
  if [ "$kind" = transform ]; then s=anim.py; else s=walk.py; fi
  "$BL" -b --factory-startup -P $s -- $c render save out/blend fbx "$PW/Unity_FBX" > out/log_${kind}_$c.txt 2>&1
  echo "$kind $c $(date +%T) $(grep -E 'DONE|Error|Traceback' out/log_${kind}_$c.txt | tr '\n' ' ')"
done
