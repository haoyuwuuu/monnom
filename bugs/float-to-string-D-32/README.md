# D-32: `Float.ToString` cuts large numbers and prints small ones as `0.000000`

| | |
|---|---|
| Ledger row | D-32, low-level |

**What goes wrong.** `%f` is cut after 63 characters, so `1e80` prints as a number with 63 digits; `1e-9` prints as `0.000000`.

**When.** A `Float` with a large magnitude, e.g. `1e80`, or a small one, e.g. `1e-9`, is converted to a `String`.

**What should happen.** Both numbers should print with their value, e.g. as `1e+80` and `1e-09`.

**From the analysis.** Reproduced in both modes.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Library/FloatClass.cpp:20-27`](../../sourcecode/Runtime/Library/FloatClass.cpp#L20-L27)

## Program

`bugs/run.sh D-32` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### `1e80` and `1e-9` as text

```text
$ nom -p . T
exit 0
100000000000000013190646323278015613777155861640004848960018902
0.000000

$ nom -p . --trans T
exit 0
100000000000000013190646323278015613777155861640004848960018902
0.000000
```
