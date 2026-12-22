# D-44: `--trans -f3` crashes when an IMT entry is compiled while functions are active

| | |
|---|---|
| Ledger row | D-44, low-level |

**What goes wrong.** Every compiled module replaces the timing buffer. The active functions then leave through the new buffer, the position moves below its start, and the next write exits 139.

**When.** `nom --trans -f3` runs a program that compiles an IMT entry while functions are active.

**What should happen.** `--trans -f3` should print `3998000` and the table of timings, as `-f3` does in base mode.

**From the analysis.** Reproduced with two programs (the crash is in `NOM_RT_FT_EnterFunction`). By reading, the buffers of `-s2` are replaced in the same way, which only loses samples.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Runtime/NomJIT.cpp:641-644`](../../sourcecode/Runtime/Runtime/NomJIT.cpp#L641-L644)
- [`sourcecode/Runtime/Runtime/Statistics/FunctionTimings.cpp:23-26`](../../sourcecode/Runtime/Runtime/Statistics/FunctionTimings.cpp#L23-L26)
- [`sourcecode/Runtime/Runtime/Statistics/FunctionTimings.cpp:99-114`](../../sourcecode/Runtime/Runtime/Statistics/FunctionTimings.cpp#L99-L114)
- [`sourcecode/Runtime/Runtime/Statistics/CastStats.cpp:475-489`](../../sourcecode/Runtime/Runtime/Statistics/CastStats.cpp#L475-L489)

## Program

`bugs/run.sh D-44` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### The program of D-43

The commands are in `commands`.

```text
$ nom -p . --trans T
exit 0
3998000

$ nom -p . -f3 T
exit 0
3998000


Function Timings:
----------------------

$ nom -p . --trans -f3 T
exit 139
```
