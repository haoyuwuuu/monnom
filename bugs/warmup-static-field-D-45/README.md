# D-45: Warm-up rounds (`-w`) leave static fields changed for the measured run

| | |
|---|---|
| Ledger row | D-45, low-level |

**What goes wrong.** The measured run starts with the values that the warm-up rounds left: `-w2` prints 3 instead of 1.

**When.** `nom -w<n>` runs warm-up rounds of a program that changes a static field.

**What should happen.** Each round should start with fresh static fields, so `-w2` should print `1`, as the run without warm-up rounds does.

**From the analysis.** Reproduced in both modes.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Runtime.cpp:149-156`](../../sourcecode/Runtime/Runtime.cpp#L149-L156)
- [`sourcecode/Runtime/RuntimeData/RTModule.cpp:43-53`](../../sourcecode/Runtime/RuntimeData/RTModule.cpp#L43-L53)
- [`sourcecode/Runtime/RuntimeData/RTModule.cpp:180`](../../sourcecode/Runtime/RuntimeData/RTModule.cpp#L180)

## Program

`bugs/run.sh D-45` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### A static field that counts

The commands are in `commands`.

```text
$ nom -p . T
exit 0
1

$ nom -p . -w2 T
exit 0
3

$ nom -p . --trans -w2 T
exit 0
3
```
