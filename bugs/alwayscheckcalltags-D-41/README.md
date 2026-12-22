# D-41: `--alwayscheckcalltags` makes every program abort at load

| | |
|---|---|
| Ledger row | D-41, low-level |

**What goes wrong.** The last block of an IMT function of a class has no terminator, so the runtime aborts at load (exit 134).

**When.** `nom --alwayscheckcalltags` runs any program.

**What should happen.** With `--alwayscheckcalltags`, the program should print `hello`, as it does without the option.

**From the analysis.** Reproduced with a program that prints one line (`MONNOM_RT_IMT_Object_0_0`).

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/IR/Data/NomClass.cpp:1026-1043`](../../sourcecode/Runtime/IR/Data/NomClass.cpp#L1026-L1043)
- [`sourcecode/Runtime/IR/Data/NomClass.cpp:1092-1109`](../../sourcecode/Runtime/IR/Data/NomClass.cpp#L1092-L1109)

## Program

`bugs/run.sh D-41` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### Any program

The commands are in `commands`.

```text
$ nom -p . T
exit 0
hello

$ nom -p . --alwayscheckcalltags T
exit 134
Basic Block in function 'MONNOM_RT_IMT_Object_0_0' does not have terminator!
label %4
Could not verify class IMT functionObject_0define fastcc i8* @MONNOM_RT_IMT_Object_0_0(i8* %0, i8* %1, i8* %2, i8* %3) {
}
--- stderr
terminate called after throwing an instance of 'std::exception*'

$ nom -p . --trans --alwayscheckcalltags T
exit 134
Basic Block in function 'MONNOM_RT_IMT_Object_0_0' does not have terminator!
label %4
Could not verify class IMT functionObject_0define fastcc i8* @MONNOM_RT_IMT_Object_0_0(i8* %0, i8* %1, i8* %2, i8* %3) {
}
--- stderr
terminate called after throwing an instance of 'std::exception*'
```
