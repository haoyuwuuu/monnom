# D-33: Characters outside ASCII are cut to their low byte

| | |
|---|---|
| Ledger row | D-33, low-level |

**What goes wrong.** Each character is cut to its low byte, so the output is not valid UTF-8.

**When.** A `String` contains characters outside ASCII.

**What should happen.** The program should print `é λ €` in UTF-8, the bytes `c3 a9 20 ce bb 20 e2 82 ac 0a`.

**From the analysis.** Reproduced in both modes.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/IR/NomString.h:33-37`](../../sourcecode/Runtime/IR/NomString.h#L33-L37)
- [`sourcecode/Runtime/IR/NomString.h:52-58`](../../sourcecode/Runtime/IR/NomString.h#L52-L58)

## Program

`bugs/run.sh D-33` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### Characters outside ASCII

The commands are in `commands`.

```text
$ nom -p . T | od -An -tx1
exit 0
 e9 20 bb 20 ac 0a

$ nom -p . --trans T | od -An -tx1
exit 0
 e9 20 bb 20 ac 0a
```
