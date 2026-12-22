# D-31: A range that ends near the largest `Int` overflows and does not end

| | |
|---|---|
| Ledger row | D-31, low-level |

**What goes wrong.** `start += step` overflows, and the loop continues with -9223372036854775807 and does not end.

**When.** A range ends less than one step below the largest `Int`, e.g. `[9223372036854775800..9223372036854775807:3]`.

**What should happen.** The range should end after `9223372036854775806`, its last value that is not past the end, instead of going on with negative numbers. The program stops itself after five values.

**From the analysis.** Reproduced in both modes.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Library/RangeClass.cpp:60`](../../sourcecode/Runtime/Library/RangeClass.cpp#L60)

## Program

`bugs/run.sh D-31` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### A range near the largest `Int` (the test stops after five values)

```text
$ nom -p . T
exit 0
9223372036854775800
9223372036854775803
9223372036854775806
-9223372036854775807
-9223372036854775804

$ nom -p . --trans T
exit 0
9223372036854775800
9223372036854775803
9223372036854775806
-9223372036854775807
-9223372036854775804
```
