# D-5: A cast to `C<dyn>` accepts every `C<X>`

| | |
|---|---|
| Ledger row | D-5, protocol, Scenario 4 of the modeling brief |
| Phase 3 | model checking found it: Bug 5 of [`bug-report.md`](../specular/spec/bug-report.md), severity Critical, invariant `TypeEqIsStructural`, config `hunt-variants/s4_types_v2.cfg` |

**What goes wrong.** The cast succeeds for every `X`. A `String` stored through `Box<dyn>` in a `Box<Int>` is read back as an `Int` (an address), and an `Int` stored in a `Box<String>` exits 139 when it is read.

**When.** A value of type `C<X>` is cast to the class type `C<dyn>`.

**What should happen.** `Box<dyn> bd = b` should end with `Cast failed!`: the project README says that `Box<INum>` and `Box<dyn>` do not match at run time.

**From the analysis.** Reproduced in both modes, also with `ArrayList<dyn>`. A cast to an interface type with a `dyn` argument, and a cast of `C<dyn>` to `C<X>`, are rejected. The inline check accepts every type argument when the target's argument is `dyn`. `README.md:146` says that the two types do not match at run time.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Runtime/Typing/RTTypeEq.cpp:350-353`](../../sourcecode/Runtime/Runtime/Typing/RTTypeEq.cpp#L350-L353)
- [`sourcecode/Runtime/Runtime/Typing/RTCast.cpp:193-204`](../../sourcecode/Runtime/Runtime/Typing/RTCast.cpp#L193-L204)
- [`sourcecode/Runtime/IR/Types/NomClassType.cpp:333-339`](../../sourcecode/Runtime/IR/Types/NomClassType.cpp#L333-L339)

## Program

`bugs/run.sh D-5` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### Writes through `Box<dyn>`

```text
$ nom -p . T
exit 139
Int plus 1: <address>

$ nom -p . --trans T
exit 139
Int plus 1: <address>
```
