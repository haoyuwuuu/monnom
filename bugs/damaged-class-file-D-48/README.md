# D-48: A damaged class file is read without checks

| | |
|---|---|
| Ledger row | D-48, low-level |

**What goes wrong.** Constant numbers, counts and field names are used without a check: null pointers are dereferenced, and a count from the file sets the size of an `alloca`.

**When.** A bytecode file is damaged or truncated.

**What should happen.** A damaged or truncated class file should be rejected with a message.

**From the analysis.** Reproduced: of 160 runs with one changed byte, 18 ended with exit 139 and 19 with an uncaught exception; a truncated file ends with an uncaught `char const*`.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/IR/NomConstants.cpp:33-38`](../../sourcecode/Runtime/IR/NomConstants.cpp#L33-L38)
- [`sourcecode/Runtime/IR/NomConstants.cpp:421-543`](../../sourcecode/Runtime/IR/NomConstants.cpp#L421-L543)
- [`sourcecode/Runtime/IR/NomConstants.cpp:576-579`](../../sourcecode/Runtime/IR/NomConstants.cpp#L576-L579)
- [`sourcecode/Runtime/Parse/BytecodeReader.cpp:277`](../../sourcecode/Runtime/Parse/BytecodeReader.cpp#L277)
- [`sourcecode/Runtime/Parse/BytecodeReader.cpp:781`](../../sourcecode/Runtime/Parse/BytecodeReader.cpp#L781)
- [`sourcecode/Runtime/Instructions/ReadFieldInstruction.cpp:44-47`](../../sourcecode/Runtime/Instructions/ReadFieldInstruction.cpp#L44-L47)
- [`sourcecode/Runtime/Instructions/WriteFieldInstruction.cpp:50-57`](../../sourcecode/Runtime/Instructions/WriteFieldInstruction.cpp#L50-L57)

## Program

`bugs/run.sh D-48` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### The program of D-41, which prints `hello`

The commands are in `commands`.

```text
$ truncate -s $(( $(stat -c %s Main_0.mnil) / 2 )) Main_0.mnil && nom -p . T
exit 134
--- stderr
terminate called after throwing an instance of 'char const*'
```
