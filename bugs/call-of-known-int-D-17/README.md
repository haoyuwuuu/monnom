# D-17: A call of a value known to be primitive crashes the code generator, even in code that never runs

| | |
|---|---|
| Ledger row | D-17, low-level |

**What goes wrong.** No dispatcher pair is generated and its null value is used: the runtime crashes while it compiles the method (exit 139), also when the call is never executed.

**When.** A program calls a value that the code generator knows to be primitive: `dyn x = 5; x(3)`, `(1 < 2)(3)` or `(1 + 2)(3)`.

**What should happen.** The call never runs, so the program should print `1`. A call of an `Int` that does run should end with an error message.

**From the analysis.** Reproduced in both modes.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Instructions/EnsureDynamicMethodInstruction.cpp:34-127`](../../sourcecode/Runtime/Instructions/EnsureDynamicMethodInstruction.cpp#L34-L127)
- [`sourcecode/Runtime/Instructions/CallDispatchBestMethod.cpp:52`](../../sourcecode/Runtime/Instructions/CallDispatchBestMethod.cpp#L52)
- [`sourcecode/Runtime/Instructions/CallDispatchBestMethod.cpp:104`](../../sourcecode/Runtime/Instructions/CallDispatchBestMethod.cpp#L104)

## Program

`bugs/run.sh D-17` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### A call of a known `Int` in code that never runs

```text
$ nom -p . T
exit 139

$ nom -p . --trans T
exit 139
```
