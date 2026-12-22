# D-23: `-0.0` loses its sign when it becomes `dyn`

| | |
|---|---|
| Ledger row | D-23, low-level |

**What goes wrong.** It becomes `+0.0`: `1.0 / n` is `-inf` in typed code and `inf` after the conversion.

**When.** `-0.0` is converted to `dyn`.

**What should happen.** Both lines should print `-inf`.

**From the analysis.** Reproduced in both modes. Introduced by 6ab77a44.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Common/TypeOperations.cpp:425-437`](../../sourcecode/Runtime/Common/TypeOperations.cpp#L425-L437)

## Program

`bugs/run.sh D-23` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### `-0.0` loses its sign in `dyn`

```text
$ nom -p . T
exit 0
-inf
inf

$ nom -p . --trans T
exit 0
-inf
inf
```
