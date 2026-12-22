# D-3: A cast to a type variable that stands for a type made at run time calls a null cast function

| | |
|---|---|
| Ledger row | D-3, protocol, Scenario 4 of the modeling brief |
| Phase 3 | model checking found it: Bug 3 of [`bug-report.md`](../specular/spec/bug-report.md), severity High, invariant `CastIsDefined`, config `hunt-variants/s4_types_v3.cfg` |

**What goes wrong.** The cast calls a null function pointer: exit 139 with the instruction pointer at 0.

**When.** A value is cast to a type variable that stands for a type instantiated at run time, e.g. after `new Caster<IBox<T>>()` in generic code.

**What should happen.** The cast should work as it does with the static type: the second line should be `2 with the run-time type`.

**From the analysis.** Reproduced in both modes in a class, a static method, an `ArrayList` and a field. The cast function of such a type comes from the interface or class descriptor, where `GetCastFunction` returns null; only static types get a compiled one.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Runtime/Typing/RTCast.cpp:545-555`](../../sourcecode/Runtime/Runtime/Typing/RTCast.cpp#L545-L555)
- [`sourcecode/Runtime/IR/Data/NomInterface.cpp:772-776`](../../sourcecode/Runtime/IR/Data/NomInterface.cpp#L772-L776)
- [`sourcecode/Runtime/IR/Data/NomClass.cpp:788-792`](../../sourcecode/Runtime/IR/Data/NomClass.cpp#L788-L792)

## Program

`bugs/run.sh D-3` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### Cast to a type variable that stands for a run-time type

```text
$ nom -p . T
exit 139
1 with the static type

$ nom -p . --trans T
exit 139
1 with the static type
```
