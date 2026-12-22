# D-29: `ArrayList.Contains` compares references, not values

| | |
|---|---|
| Ledger row | D-29, low-level |

**What goes wrong.** It compares pointers and answers false, although `==` answers true.

**When.** `ArrayList.Contains` looks for a value that is equal to an element but is another object, e.g. an `Int` too large to be packed.

**What should happen.** `Contains` should answer `true`, as `==` does for the same values.

**From the analysis.** Reproduced in both modes.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Library/ArrayListClass.cpp:117-132`](../../sourcecode/Runtime/Library/ArrayListClass.cpp#L117-L132)

## Program

`bugs/run.sh D-29` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### `Contains` with a large `Int`

```text
$ nom -p . T
exit 0
true ==
false Contains

$ nom -p . --trans T
exit 0
true ==
false Contains
```
