# D-20: Reading a missing field goes on with a C++ null pointer

| | |
|---|---|
| Ledger row | D-20, low-level |

**What goes wrong.** The runtime prints `Dictionary entry not found: missing` without a newline and continues with a C++ null pointer, which is not MonNom's `null`: `r.missing == null` is false, and every other use exits 139.

**When.** A field that the object does not have is read: `r.missing`.

**What should happen.** Reading a field that the record does not have should end with an error. Now the runtime prints a message without a newline and goes on with a value that is not MonNom's `null`, so `x == null` is false and the next use crashes.

**From the analysis.** Reproduced in both modes.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/RuntimeData/Headers/RTDictionary/RTDictionary.cpp:52-60`](../../sourcecode/Runtime/RuntimeData/Headers/RTDictionary/RTDictionary.cpp#L52-L60)
- [`sourcecode/Runtime/IR/Data/NomClass.cpp:648-650`](../../sourcecode/Runtime/IR/Data/NomClass.cpp#L648-L650)

## Program

`bugs/run.sh D-20` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### A missing field

```text
$ nom -p . T
exit 139
Dictionary entry not found: missing
after the read
not null

$ nom -p . --trans T
exit 139
Dictionary entry not found: missing
after the read
not null
```
