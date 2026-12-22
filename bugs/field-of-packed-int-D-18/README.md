# D-18: Reading a field of a packed `Int` or `Float` crashes without a message

| | |
|---|---|
| Ledger row | D-18, low-level |

**What goes wrong.** The vtable is read from the packed value without a tag check: exit 139 without a message.

**When.** A field is read from a `dyn` value that holds a packed `Int` or `Float`: `d.foo` with `d` = 5.

**What should happen.** The read should end with an error message, as a method call on the same value does.

**From the analysis.** Reproduced in both modes; a method call on the same value ends with an error message.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/IR/NomField.cpp:131-141`](../../sourcecode/Runtime/IR/NomField.cpp#L131-L141)
- [`sourcecode/Runtime/RuntimeData/Headers/ObjectHeader.cpp:263-284`](../../sourcecode/Runtime/RuntimeData/Headers/ObjectHeader.cpp#L263-L284)

## Program

`bugs/run.sh D-18` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### A field of a packed `Int`

```text
$ nom -p . T
exit 139
before

$ nom -p . --trans T
exit 139
before
```
