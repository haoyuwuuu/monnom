# D-27: `nomc` accepts `<` on two `Bool` values, which fails at run time

| | |
|---|---|
| Ledger row | D-27, low-level |

**What goes wrong.** `nomc` accepts it, and the program ends with `Invalid operation on given operands!`, exit 1.

**When.** A program compares two `Bool` values with `<`.

**What should happen.** `nomc` should reject `<` on `Bool` values, or the runtime should compute it.

**From the analysis.** Reproduced in both modes.

**Code** (commit `fd223bca`):

- [`sourcecode/TypeChecker/CodeTransformer.cs:472-486`](../../sourcecode/TypeChecker/CodeTransformer.cs#L472-L486)
- [`sourcecode/Runtime/Instructions/BinOpInstruction.cpp:1516-1540`](../../sourcecode/Runtime/Instructions/BinOpInstruction.cpp#L1516-L1540)

## Program

`bugs/run.sh D-27` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### `<` on two `Bool` values

```text
$ nom -p . T
exit 1


ERROR!
Invalid operation on given operands!Aborting...

------------------------------------------------------

$ nom -p . --trans T
exit 1


ERROR!
Invalid operation on given operands!Aborting...

------------------------------------------------------
```
