# D-4: Type equality answers true for pointer-equal types without comparing their substitutions

| | |
|---|---|
| Ledger row | D-4, protocol, Scenario 4 of the modeling brief |
| Phase 3 | model checking found it: Bug 4 of [`bug-report.md`](../specular/spec/bug-report.md), severity Critical, invariant `TypeEqIsStructural`, config `MC_hunt_s4_types.cfg` |

**What goes wrong.** `Q<String>` accepts a `Q<Int>` as a `J<String>`; using its element as a `String` exits 139.

**When.** A method of `class Q<T> implements J<T>` casts a `dyn` value to `J<T>`, and the value is a `Q` with another type argument.

**What should happen.** The cast of a `Q<Int>` to `J<String>` should end with `Cast failed!`, before `cast accepted` is printed.

**From the analysis.** Reproduced in both modes, with 8 control programs that behave correctly. `RT_NOM_TypeEQ` answers true for pointer-equal types without looking at the two substitution stacks, although `T` is bound differently on the two sides. The same shortcut in `RTSubtyping.cpp:65-69` requires both stacks to be null.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Runtime/Typing/RTTypeEq.cpp:89-93`](../../sourcecode/Runtime/Runtime/Typing/RTTypeEq.cpp#L89-L93)
- [`sourcecode/Runtime/Runtime/Typing/RTCast.cpp:239-245`](../../sourcecode/Runtime/Runtime/Typing/RTCast.cpp#L239-L245)
- [`sourcecode/Runtime/IR/Types/NomClassType.cpp:376-391`](../../sourcecode/Runtime/IR/Types/NomClassType.cpp#L376-L391)

## Program

`bugs/run.sh D-4` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### A `Q<Int>` passes as a `J<String>`

```text
$ nom -p . T
exit 139
cast accepted

$ nom -p . --trans T
exit 139
cast accepted
```
