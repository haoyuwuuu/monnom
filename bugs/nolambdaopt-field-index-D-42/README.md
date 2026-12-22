# D-42: `--nolambdaopt` calls the wrong lambda field of a class that has a `this` method

| | |
|---|---|
| Ledger row | D-42, low-level |

**What goes wrong.** The call runs the lambda of the next field: 300 instead of 4 in the test. For the last field the run stops with `Tried to load invokable value from field, but value has no lambda method!`, exit 1.

**When.** `nom --nolambdaopt` runs a program that calls a lambda field `F` through `dyn`, on an object whose class has a `this` method.

**What should happen.** With `--nolambdaopt`, the program should print `4` and `300`, as it does without the option.

**From the analysis.** Reproduced. The dispatch list adds 1 to the field index for the raw-invoke slot whenever the class has a `this` method; the other places add it only with lambda optimization.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/IR/Data/NomClass.cpp:945-955`](../../sourcecode/Runtime/IR/Data/NomClass.cpp#L945-L955)
- [`sourcecode/Runtime/RuntimeData/Headers/ObjectHeader.cpp:44-51`](../../sourcecode/Runtime/RuntimeData/Headers/ObjectHeader.cpp#L44-L51)
- [`sourcecode/Runtime/RuntimeData/Headers/ObjectHeader.cpp:164-167`](../../sourcecode/Runtime/RuntimeData/Headers/ObjectHeader.cpp#L164-L167)
- [`sourcecode/Runtime/RuntimeData/Headers/ObjectHeader.cpp:179-183`](../../sourcecode/Runtime/RuntimeData/Headers/ObjectHeader.cpp#L179-L183)
- [`sourcecode/Runtime/Instructions/CallConstructor.cpp:58-62`](../../sourcecode/Runtime/Instructions/CallConstructor.cpp#L58-L62)
- [`sourcecode/Runtime/Instructions/CallConstructor.cpp:110-114`](../../sourcecode/Runtime/Instructions/CallConstructor.cpp#L110-L114)

## Program

`bugs/run.sh D-42` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### Lambda fields of a class with a `this` method

The commands are in `commands`.

```text
$ nom -p . T
exit 0
4
300

$ nom -p . --nolambdaopt T
exit 1
300


ERROR!
Tried to load invokable value from field, but value has no lambda method!Aborting...

------------------------------------------------------

$ nom -p . --trans --nolambdaopt T
exit 1
300


ERROR!
Tried to load invokable value from field, but value has no lambda method!Aborting...

------------------------------------------------------
```
