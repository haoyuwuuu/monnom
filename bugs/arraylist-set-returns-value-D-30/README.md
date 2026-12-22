# D-30: `ArrayList.Set`, declared `Void`, returns the value that was set

| | |
|---|---|
| Ledger row | D-30, low-level |

**What goes wrong.** The method is declared `Void` and returns the value that was set: `dyn r = l.Set(0, "x")` prints `x`.

**When.** Any call of `ArrayList.Set`.

**What should happen.** `Set` is declared `Void`, so it should not return the value.

**From the analysis.** Reproduced in both modes.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Library/ArrayListClass.cpp:156`](../../sourcecode/Runtime/Library/ArrayListClass.cpp#L156)
- [`sourcecode/Runtime/Library/ArrayListClass.cpp:247`](../../sourcecode/Runtime/Library/ArrayListClass.cpp#L247)

## Program

`bugs/run.sh D-30` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### `Set` returns the value

```text
$ nom -p . T
exit 0
the new value

$ nom -p . --trans T
exit 0
the new value
```
