# D-16: A cast of a possibly primitive value to `IComparable<dyn>` crashes the code generator

| | |
|---|---|
| Ledger row | D-16, low-level |

**What goes wrong.** The code generator calls `getTerminator()` on a block without a terminator and dereferences null: the runtime crashes while it compiles the method (exit 139).

**When.** A program casts a value that may be primitive to `IComparable<dyn>`.

**What should happen.** The cast should be checked at run time: the program should print `start` and then the comparison or a cast error. Now the runtime crashes while it compiles `Main`, before any output.

**From the analysis.** Reproduced in both modes, before any output.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Runtime/Typing/RTCast.cpp:502`](../../sourcecode/Runtime/Runtime/Typing/RTCast.cpp#L502)
- [`sourcecode/Runtime/Runtime/Typing/RTCast.cpp:521`](../../sourcecode/Runtime/Runtime/Typing/RTCast.cpp#L521)

## Program

`bugs/run.sh D-16` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### A cast to `IComparable<dyn>`

```text
$ nom -p . T
exit 139

$ nom -p . --trans T
exit 139
```
