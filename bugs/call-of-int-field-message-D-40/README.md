# D-40: Calling a declared `Int` field reports a missing dictionary entry

| | |
|---|---|
| Ledger row | D-40, low-level |

**What goes wrong.** The message is `Dictionary entry not found: Scale`, although the field exists; it should say that the field is not callable.

**When.** A declared `Int` or `Float` field of a record is called like a method.

**What should happen.** The message should say that the field `Scale` cannot be called; the field exists.

**From the analysis.** Reproduced in both modes; only the message is wrong. Only fields stored as references enter the dispatch list.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/IR/Data/NomRecord.cpp:569-576`](../../sourcecode/Runtime/IR/Data/NomRecord.cpp#L569-L576)

## Program

`bugs/run.sh D-40` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### A declared `Int` field is called

```text
$ nom -p . T
exit 1
Dictionary entry not found: Scale

ERROR!
Tried to load invokable value from field, but value has no lambda method!Aborting...

------------------------------------------------------

$ nom -p . --trans T
exit 1
Dictionary entry not found: Scale

ERROR!
Tried to load invokable value from field, but value has no lambda method!Aborting...

------------------------------------------------------
```
