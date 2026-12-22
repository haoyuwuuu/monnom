# D-21: A field write on a built-in object is dropped, and a read gives a C++ null pointer

| | |
|---|---|
| Ledger row | D-21, low-level |

**What goes wrong.** The write is dropped without an error. The read gives a C++ null pointer without a message, and using it exits 132 or 139.

**When.** A field is written or read on an object of a built-in class such as `String` or `Bool`.

**What should happen.** Writing a field of a `String` should end with an error message instead of being dropped, and the read should not give a null pointer.

**From the analysis.** Reproduced in both modes; `null` behaves in the same way.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/IR/Data/NomClass.cpp:648-655`](../../sourcecode/Runtime/IR/Data/NomClass.cpp#L648-L655)
- [`sourcecode/Runtime/IR/Data/NomClass.cpp:740-756`](../../sourcecode/Runtime/IR/Data/NomClass.cpp#L740-L756)

## Program

`bugs/run.sh D-21` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### A field of a `String`

```text
$ nom -p . T
exit 132
written
read

$ nom -p . --trans T
exit 132
written
read
```
