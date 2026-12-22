# D-35: A class that implements one generic interface twice loses the second instantiation

| | |
|---|---|
| Ledger row | D-35, low-level |

**What goes wrong.** `nomc` accepts it and the runtime drops the second instantiation without an error: a cast to it ends with `Cast failed!`.

**When.** A class implements one generic interface twice: `implements ISink<Int>, ISink<String>`.

**What should happen.** `nomc` should reject a class that implements `ISink` twice, or both casts should work.

**From the analysis.** Reproduced in both modes, for both orders.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/IR/Data/NomInterface.cpp:475-506`](../../sourcecode/Runtime/IR/Data/NomInterface.cpp#L475-L506)
- [`sourcecode/TypeChecker/TDClass.cs:147-156`](../../sourcecode/TypeChecker/TDClass.cs#L147-L156)

## Program

`bugs/run.sh D-35` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### One generic interface implemented twice

```text
$ nom -p . T
exit 1
1 Int


ERROR!
Cast failed!Aborting...

------------------------------------------------------

$ nom -p . --trans T
exit 1
1 Int


ERROR!
Cast failed!Aborting...

------------------------------------------------------
```
