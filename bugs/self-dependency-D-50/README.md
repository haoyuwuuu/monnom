# D-50: A library that depends on itself overflows the stack

| | |
|---|---|
| Ledger row | D-50, low-level |

**What goes wrong.** The loader registers a library only after it has loaded its dependencies, so it recurses until the stack overflows (exit 139).

**When.** A library depends on itself, or two libraries depend on each other.

**What should happen.** The loader should report the cycle, or load the library once, instead of overflowing the stack.

**From the analysis.** Reproduced with a self-dependency in the manifest.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Parse/Loader.cpp:73-77`](../../sourcecode/Runtime/Parse/Loader.cpp#L73-L77)

## Program

`bugs/run.sh D-50` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### The program of D-41, which prints `hello`

The commands are in `commands`.

```text
$ sed -i 's|<dependencies>|<dependencies>\n<dependency name="T" major="1" minor="0" revision="0" build="0"/>|' T.manifest && nom -p . T
exit 139
```
