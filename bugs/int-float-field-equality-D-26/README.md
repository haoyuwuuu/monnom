# D-26: An `Int` field and a `Float` field of a record with equal values are not equal

| | |
|---|---|
| Ledger row | D-26, low-level |

**What goes wrong.** The result is false; the same values as `dyn`, in local variables or in class fields are equal.

**When.** A typed `Int` field and a typed `Float` field of a record are compared, e.g. `r.i == r.f` with 5 and 5.0.

**What should happen.** Both lines should print `true`, as `==` does for local variables, `dyn` values and class fields.

**From the analysis.** Reproduced in both modes. Record fields are read as references, and the comparison of two references with disjoint types only compares the pointers.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Instructions/BinOpInstruction.cpp:72-85`](../../sourcecode/Runtime/Instructions/BinOpInstruction.cpp#L72-L85)
- [`sourcecode/Runtime/IR/NomField.cpp:264-269`](../../sourcecode/Runtime/IR/NomField.cpp#L264-L269)

## Program

`bugs/run.sh D-26` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### An `Int` field compared with a `Float` field

```text
$ nom -p . T
exit 0
true locals
false record fields

$ nom -p . --trans T
exit 0
true locals
false record fields
```
