#!/bin/bash
# Compiles and runs the bug programs of this folder and compares their output
# with the recorded output.txt. See README.md.
#   bugs/run.sh             all programs, one line each
#   bugs/run.sh D-7         the programs of D-7, with their whole output
#   bugs/run.sh D-7b D-12   single programs and bugs
#   bugs/run.sh -j 4 ...    at most 4 programs at once (default 8)
#   bugs/run.sh --record D-7   write the output to output.txt
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ARGS=("$@")
set --  # setpath.sh sources oneAPI's setvars.sh, which would read our arguments
. "$HERE/../setpath.sh" > /dev/null 2>&1
exec python3 "$HERE/run.py" "${ARGS[@]}"
