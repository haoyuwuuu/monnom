# D-19: Reading a field of a value known to be primitive throws while the method is compiled

| | |
|---|---|
| Ledger row | D-19, low-level |

**What goes wrong.** A C++ exception ends the runtime while it compiles the method (exit 134), before `Main` prints anything.

**When.** A field is read or written on a value that the code generator knows to be primitive: `dyn d = 5; d.foo`.

**What should happen.** The program should print `start` and then end with an error message at the read. Now the runtime throws while it compiles `Main`, so nothing is printed.

**From the analysis.** Reproduced in both modes.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/RuntimeData/Headers/ObjectHeader.cpp:274-283`](../../sourcecode/Runtime/RuntimeData/Headers/ObjectHeader.cpp#L274-L283)
- [`sourcecode/Runtime/IR/NomField.cpp:216-224`](../../sourcecode/Runtime/IR/NomField.cpp#L216-L224)

## Program

`bugs/run.sh D-19` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### A field of a known `Int`

```text
$ nom -p . T
exit 134
--- stderr
terminate called after throwing an instance of 'std::exception*'

$ nom -p . --trans T
exit 134
--- stderr
terminate called after throwing an instance of 'std::exception*'
```
