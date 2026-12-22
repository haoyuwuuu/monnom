# D-39: A field write on a packed `Float` reports an error about integers

| | |
|---|---|
| Ledger row | D-39, low-level |

**What goes wrong.** The message is `Integers have no dictionary fields to write to!`.

**When.** A field is written on a `dyn` value that holds a packed `Float`.

**What should happen.** The message should name floats, not integers.

**From the analysis.** Reproduced in both modes; only the message is wrong.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/IR/NomField.cpp:211-215`](../../sourcecode/Runtime/IR/NomField.cpp#L211-L215)

## Program

`bugs/run.sh D-39` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### A write to a packed `Float` names integers

```text
$ nom -p . T
exit 1


ERROR!
Integers have no dictionary fields to write to!Aborting...

------------------------------------------------------

$ nom -p . --trans T
exit 1


ERROR!
Integers have no dictionary fields to write to!Aborting...

------------------------------------------------------
```
