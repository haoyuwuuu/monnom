# D-46: Option errors end with an uncaught exception and lose their message

| | |
|---|---|
| Ledger row | D-46, low-level |

**What goes wrong.** The message is printed without a flush, and a thrown `std::exception*` ends the runtime with exit 134, so the message is lost when the output is not a terminal. Other invalid values are ignored without a message (`-s9`, `-f9`, `--varargscount 0`), and `-f2` sets level 1.

**When.** `nom` gets no argument, only `--version`, an unknown option or an invalid value, e.g. `--imtsize abc`.

**What should happen.** `nom` should print its message (the usage, the version or the error) also when the output is not a terminal, and exit with an error code. An invalid value such as `-s9` should be rejected with a message.

**From the analysis.** Reproduced for `--imtsize abc`, an unknown option, no argument, and `--version` alone, which prints the version and then tries to load a program; by reading for the rest.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Runtime/Config/RTConfig.cpp:68-71`](../../sourcecode/Runtime/Runtime/Config/RTConfig.cpp#L68-L71)
- [`sourcecode/Runtime/Runtime/Config/RTConfig.cpp:114-119`](../../sourcecode/Runtime/Runtime/Config/RTConfig.cpp#L114-L119)
- [`sourcecode/Runtime/Runtime/Config/RTConfig.cpp:140-145`](../../sourcecode/Runtime/Runtime/Config/RTConfig.cpp#L140-L145)
- [`sourcecode/Runtime/Runtime/Config/RTConfig.cpp:184-204`](../../sourcecode/Runtime/Runtime/Config/RTConfig.cpp#L184-L204)
- [`sourcecode/Runtime/Runtime/Config/RTConfig.cpp:217-227`](../../sourcecode/Runtime/Runtime/Config/RTConfig.cpp#L217-L227)
- [`sourcecode/Runtime/Runtime/Config/RTConfig.cpp:231-232`](../../sourcecode/Runtime/Runtime/Config/RTConfig.cpp#L231-L232)
- [`sourcecode/Runtime/Runtime/Config/RTConfig.cpp:267-275`](../../sourcecode/Runtime/Runtime/Config/RTConfig.cpp#L267-L275)

## Program

`bugs/run.sh D-46` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### The program of D-41, which prints `hello`

The commands are in `commands`.

```text
$ nom
exit 134
--- stderr
terminate called after throwing an instance of 'std::exception*'

$ nom --version
exit 134
--- stderr
terminate called after throwing an instance of 'std::__cxx11::basic_string<char, std::char_traits<char>, std::allocator<char> > const*'

$ nom -p . --nosuch T
exit 134
--- stderr
terminate called after throwing an instance of 'std::exception*'

$ nom -p . --imtsize abc T
exit 134
--- stderr
terminate called after throwing an instance of 'std::exception*'

$ nom -p . -s9 T
exit 0
hello
```
