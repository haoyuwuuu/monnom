# D-25: NaN is equal to itself as `dyn`, but not as `Float`

| | |
|---|---|
| Ledger row | D-25, low-level |

**What goes wrong.** `dyn` values are equal, because equal bits answer true at once; typed `Float` values are not, so a type annotation changes the result.

**When.** NaN is compared with itself.

**What should happen.** NaN is not equal to itself, so both lines should print `false`; a type annotation should not change the result.

**From the analysis.** Reproduced in both modes.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Instructions/BinOpInstruction.cpp:73-97`](../../sourcecode/Runtime/Instructions/BinOpInstruction.cpp#L73-L97)

## Program

`bugs/run.sh D-25` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### NaN compared with itself, typed and `dyn`

```text
$ nom -p . T
exit 0
false typed
true dyn

$ nom -p . --trans T
exit 0
false typed
true dyn
```
