# D-49: The manifest reader reads the attribute `buld`, so a library with a build number is never found

| | |
|---|---|
| Ledger row | D-49, low-level |

**What goes wrong.** The manifest reader asks for the attribute `buld`, so the required build number is always 0 and the library is never found (exit 134).

**When.** A program depends on a library whose version has a build number other than 0.

**What should happen.** The dependency on `L` 1.0.0.1 should find the library whose manifest has build number 1, and the program should print `hello`.

**From the analysis.** Reproduced; with build number 0 in the library's manifest the same program runs. `nomc` writes build number 0 so far.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Parse/ManifestReader.cpp:70`](../../sourcecode/Runtime/Parse/ManifestReader.cpp#L70)
- [`sourcecode/Runtime/Parse/Loader.cpp:81`](../../sourcecode/Runtime/Parse/Loader.cpp#L81)
- [`sourcecode/Runtime/Parse/LibraryVersion.h:39-42`](../../sourcecode/Runtime/Parse/LibraryVersion.h#L39-L42)

## Program

`bugs/run.sh D-49` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### The program of D-41, which prints `hello`

The commands are in `commands`, and they use `library.sh`.

```text
$ bash library.sh 1 && nom -p . T
exit 134
--- stderr
terminate called after throwing an instance of 'std::__cxx11::basic_string<char, std::char_traits<char>, std::allocator<char> > const*'

$ bash library.sh 0 && nom -p . T
exit 0
hello
```
