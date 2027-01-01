#!/bin/sh
# Renders the vehicle sketches: render.sh first|styles|solar|large <folder for the sheets> [designs]. Run from the root of the repository.
# designs: two digits for "solar", see its main.gd; numbers 1-10 for "first"; none for "large"; for "styles" three digits: concept 0-1, size 0-1, style 0-4, or c0, c1 for a whole concept.
# Needs Python with Pillow and NumPy; PY=<path of python> selects one. The sheets need pictures of all designs.
set -e
d=prototype/vehicles/$1; out=$2; shift 2; PY=${PY:-python}
if [ -f $d/gen.py ]; then $PY $d/gen.py; fi
tools/godot/Godot_v4.8-stable_mono_win64_console.exe --path $d -- "$@"
if [ -f $d/post.py ]; then $PY $d/post.py; else $PY $d/bloom.py; fi
$PY $d/label.py "$out"
