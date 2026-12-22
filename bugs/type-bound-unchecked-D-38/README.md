# D-38: The bound of a type argument is not checked in a call through `dyn`

| | |
|---|---|
| Ledger row | D-38, low-level |
| Known before | yes: commit 04fedc54 states that the runtime does not check bounds; not fixed |

**What goes wrong.** The bound is not checked, and the body calls a method of `INum` on the object. Either the program ends with `Called invalid IMT method!`, or another method of the object's class runs: a `String` method in place of an `Int` method, so that an address is printed and the exit code is 0.

**When.** A call through `dyn` passes a type argument that does not meet the bound: `c.Get<String>("text")` with `Get<T extends INum<>>`.

**What should happen.** `c.Get<String>(...)` and `c.Get<Other>(...)` should fail with an error that says that the type argument does not extend `INum`. Now program `a` ends with `Called invalid IMT method!`, and program `b` runs `Other.Name` in place of `N` and prints an address.

**From the analysis.** Reproduced in both modes; `nomc` rejects the call on a typed receiver. The wrong method runs when the slot of the called method holds a single method of the object's class, because such a slot does not compare the call-tag. This happened for 2 of 25 interface names.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/IR/Data/NomClass.cpp:836-938`](../../sourcecode/Runtime/IR/Data/NomClass.cpp#L836-L938)
- [`sourcecode/Runtime/IR/Data/NomRecord.cpp:586-650`](../../sourcecode/Runtime/IR/Data/NomRecord.cpp#L586-L650)
- [`sourcecode/Runtime/IR/Data/NomClass.cpp:1026-1043`](../../sourcecode/Runtime/IR/Data/NomClass.cpp#L1026-L1043)

## Programs

`bugs/run.sh D-38` compiles and runs them in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### `a/`: a type argument that does not meet the bound

```text
$ nom -p . T
exit 1
1


ERROR!
RUNTIME ERROR: Called invalid IMT method!Aborting...

------------------------------------------------------

$ nom -p . --trans T
exit 1
1


ERROR!
RUNTIME ERROR: Called invalid IMT method!Aborting...

------------------------------------------------------
```

### `b/`: the same with a class that has another method in this slot: the wrong method runs

```text
$ nom -p . T
exit 0
1
<address>

$ nom -p . --trans T
exit 0
1
<address>
```
