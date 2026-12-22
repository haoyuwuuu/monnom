# Reads a `nom -v` listing on stdin and counts the `musttail` calls, and those
# that are not followed directly by `ret` (an optional bitcast may come between).
import re
import sys

lines = sys.stdin.read().split('\n')
calls = bad = 0
example = None
for i, line in enumerate(lines):
    if 'musttail call' in line and not line.strip().startswith(';'):
        j = i + 1
        while j < len(lines) and not lines[j].strip():
            j += 1
        after = lines[j].strip() if j < len(lines) else ''
        if re.match(r'%\S+ = bitcast', after) and j + 1 < len(lines):
            after = lines[j + 1].strip()
        calls += 1
        if not after.startswith('ret'):
            bad += 1
            example = example or after
print(f'musttail calls: {calls}, not followed by ret: {bad}')
if example:
    print(f'first instruction after such a call: {example}')
