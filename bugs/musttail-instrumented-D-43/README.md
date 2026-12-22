# D-43: `-f3`, `-s2` and `-d` put calls between a `musttail` call and its `ret`

| | |
|---|---|
| Ledger row | D-43, low-level |

**What goes wrong.** Calls are inserted between the `musttail` call and its `ret`, after the last verification. LLVM requires the `ret` to follow directly.

**When.** `nom -f3`, `-s2` or higher, or `-d` instruments a function that ends with a `musttail` call.

**What should happen.** In the `-v` listing, every `musttail` call should be followed directly by `ret`, as LLVM requires.

**From the analysis.** Seen in the `-v` output: 18 of 36 `musttail` calls of a small program are followed by another instruction. The program still prints the right result.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Runtime/NomJIT.cpp:492-522`](../../sourcecode/Runtime/Runtime/NomJIT.cpp#L492-L522)
- [`sourcecode/Runtime/Runtime/NomJIT.cpp:526-625`](../../sourcecode/Runtime/Runtime/NomJIT.cpp#L526-L625)
- [`sourcecode/Runtime/Runtime/IMT/NomIMTUtils.cpp:391-392`](../../sourcecode/Runtime/Runtime/IMT/NomIMTUtils.cpp#L391-L392)

## Program

`bugs/run.sh D-43` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### Entries are compiled while functions are active; used for D-43 and D-44

The commands are in `commands`, and they use `count-musttail.py`.

```text
$ nom -p . -f3 T
exit 0
3998000


Function Timings:
----------------------

$ nom -p . -v -f3 T 2>&1 | python3 count-musttail.py
exit 0
musttail calls: 36, not followed by ret: 18
first instruction after such a call: call void @NOM_RT_FT_LeaveFunction()
```
