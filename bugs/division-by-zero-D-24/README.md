# D-24: An integer division by zero is undefined in the generated code

| | |
|---|---|
| Ledger row | D-24, low-level |

**What goes wrong.** `sdiv` and `srem` are emitted without a check, which LLVM treats as undefined: `7 / 0` ends with a signal (exit 136) at `-o0`. At `-o1` it prints 0 or a number that changes from run to run, and at `-o2` and `-o3` it prints 0 (exit 0).

**When.** An integer division or remainder has the divisor 0, or divides -2^63 by -1.

**What should happen.** A division by zero should end with an error message at every optimization level. Now the default level prints `0`, and `-o0` ends with a floating-point exception (exit 136). At `-o1` the result can change from run to run, so `commands` leaves that level out.

**From the analysis.** Reproduced in both modes.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Instructions/BinOpInstruction.cpp:1379-1384`](../../sourcecode/Runtime/Instructions/BinOpInstruction.cpp#L1379-L1384)

## Program

`bugs/run.sh D-24` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### An integer division by zero

The commands are in `commands`.

```text
$ nom -p . T
exit 0
0

$ nom -p . --trans T
exit 0
0

$ nom -p . -o0 T
exit 136

$ nom -p . --trans -o0 T
exit 136
```
