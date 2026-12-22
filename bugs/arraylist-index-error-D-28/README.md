# D-28: An `ArrayList` index error ends with an uncaught C++ exception

| | |
|---|---|
| Ledger row | D-28, low-level |

**What goes wrong.** An uncaught C++ exception ends the program with exit 134 instead of a MonNom error; printed text that is still buffered is lost.

**When.** An `ArrayList` is read or written outside its range or changed while it is iterated, or an enumerator is asked for a value past its end.

**What should happen.** A read past the end should end with a MonNom error message (exit 1). Now an uncaught C++ exception ends the program (exit 134), and output that is still buffered can be lost.

**From the analysis.** Reproduced in both modes for `Get(5)` on a list with one element, by reading for the others.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Library/ArrayListClass.cpp:47-49`](../../sourcecode/Runtime/Library/ArrayListClass.cpp#L47-L49)
- [`sourcecode/Runtime/Library/ArrayListClass.cpp:78-84`](../../sourcecode/Runtime/Library/ArrayListClass.cpp#L78-L84)
- [`sourcecode/Runtime/Library/ArrayListClass.cpp:140-142`](../../sourcecode/Runtime/Library/ArrayListClass.cpp#L140-L142)
- [`sourcecode/Runtime/Library/ArrayListClass.cpp:153-155`](../../sourcecode/Runtime/Library/ArrayListClass.cpp#L153-L155)
- [`sourcecode/Runtime/Library/RangeClass.cpp:74-76`](../../sourcecode/Runtime/Library/RangeClass.cpp#L74-L76)

## Program

`bugs/run.sh D-28` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### A read past the end of an `ArrayList`

```text
$ nom -p . T
exit 134
before
--- stderr
terminate called after throwing an instance of 'std::exception*'

$ nom -p . --trans T
exit 134
before
--- stderr
terminate called after throwing an instance of 'std::exception*'
```
