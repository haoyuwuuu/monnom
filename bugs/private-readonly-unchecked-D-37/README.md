# D-37: `private` is not checked through `dyn`, and `readonly` is not checked on instance fields

| | |
|---|---|
| Ledger row | D-37, low-level |

**What goes wrong.** Both succeed. `nomc` rejects the private access on a typed receiver and checks `readonly` only for static fields; the runtime checks neither flag.

**When.** A private field of a class object is read or written through `dyn`, or a `readonly` field of a class object is written after the construction.

**What should happen.** `a.X = 10` should be rejected because `X` is `readonly`, and `d.Y = 20` should fail because `Y` is private.

**From the analysis.** Reproduced in both modes; the `readonly` field also with a typed receiver.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/IR/Data/NomClass.cpp:706-737`](../../sourcecode/Runtime/IR/Data/NomClass.cpp#L706-L737)
- [`sourcecode/Runtime/IR/NomField.cpp:75-106`](../../sourcecode/Runtime/IR/NomField.cpp#L75-L106)
- [`sourcecode/TypeChecker/CodeTransformEnvironment.cs:616-627`](../../sourcecode/TypeChecker/CodeTransformEnvironment.cs#L616-L627)

## Program

`bugs/run.sh D-37` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### `private` through `dyn`, `readonly` on a typed receiver

```text
$ nom -p . T
exit 0
10
20

$ nom -p . --trans T
exit 0
10
20
```
