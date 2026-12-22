# D-34: `ERROR` with a `dyn` string prints only `ERROR!`

| | |
|---|---|
| Ledger row | D-34, low-level |
| Known before | yes: in the project's old bug list (`BUGS.md`, removed since), not fixed |

**What goes wrong.** It prints only `ERROR!`, not the text.

**When.** An `ERROR` statement gets a `dyn` value that is a `String`.

**What should happen.** `ERROR m` should print `my message`, as it does when `m` is a typed `String`.

**From the analysis.** Reproduced in both modes; with a typed `String` it prints the text.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Instructions/ErrorInstruction.cpp:16-32`](../../sourcecode/Runtime/Instructions/ErrorInstruction.cpp#L16-L32)

## Program

`bugs/run.sh D-34` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### `ERROR` with a `dyn` value

```text
$ nom -p . T
exit 1


ERROR!
ERROR!Aborting...

------------------------------------------------------

$ nom -p . --trans T
exit 1


ERROR!
ERROR!Aborting...

------------------------------------------------------
```
