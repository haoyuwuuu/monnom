# D-47: A missing program or class file ends with an uncaught exception

| | |
|---|---|
| Ledger row | D-47, low-level |

**What goes wrong.** An uncaught C++ exception (`std::string*`, `NomString*` or `std::exception*`) ends the runtime with exit 134, without a message that names what is missing.

**When.** The program, a library or a class file is missing.

**What should happen.** `nom` should print a message that names what is missing, and exit with an error code.

**From the analysis.** Reproduced for an unknown program name and a missing class file.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Runtime.cpp:140-146`](../../sourcecode/Runtime/Runtime.cpp#L140-L146)
- [`sourcecode/Runtime/Parse/Loader.cpp:54`](../../sourcecode/Runtime/Parse/Loader.cpp#L54)
- [`sourcecode/Runtime/Parse/Loader.cpp:81`](../../sourcecode/Runtime/Parse/Loader.cpp#L81)
- [`sourcecode/Runtime/Parse/LibrarySource.cpp:190`](../../sourcecode/Runtime/Parse/LibrarySource.cpp#L190)
- [`sourcecode/Runtime/Parse/LibrarySource.cpp:206`](../../sourcecode/Runtime/Parse/LibrarySource.cpp#L206)
- [`sourcecode/Runtime/Parse/LibrarySource.cpp:265`](../../sourcecode/Runtime/Parse/LibrarySource.cpp#L265)
- [`sourcecode/Runtime/Parse/LibrarySource.cpp:270`](../../sourcecode/Runtime/Parse/LibrarySource.cpp#L270)
- [`sourcecode/Runtime/IR/Data/NomClass.cpp:220`](../../sourcecode/Runtime/IR/Data/NomClass.cpp#L220)
- [`sourcecode/Runtime/Parse/BytecodeReader.cpp:269`](../../sourcecode/Runtime/Parse/BytecodeReader.cpp#L269)

## Program

`bugs/run.sh D-47` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### The program of D-41, which prints `hello`

The commands are in `commands`.

```text
$ nom -p . NoSuchProgram
exit 134
--- stderr
terminate called after throwing an instance of 'std::__cxx11::basic_string<char, std::char_traits<char>, std::allocator<char> > const*'

$ rm Main_0.mnil && nom -p . T
exit 134
--- stderr
terminate called after throwing an instance of 'std::exception*'
```
