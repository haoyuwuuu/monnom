# D-11: A dynamic call finds its target before it evaluates the arguments, an interface call after them

| | |
|---|---|
| Ledger row | D-11, protocol, Scenario 6 of the modeling brief |
| Phase 3 | model checking found it: Bug 11 of [`bug-report.md`](../specular/spec/bug-report.md), severity Medium, invariant `AnnotationPreservesOutcome`, config `MC_hunt_s6_modes.cfg` |
| Known before | partly: `Instructions/CLAUDE.md` documents the dispatcher pair, not this difference |

**What goes wrong.** A `dyn` receiver runs the old lambda and an interface-typed receiver the new one, so a type annotation changes the result (40 and 1004 in the test).

**When.** An argument of a call replaces the lambda field that is being called: `o.Scale(Reassign(o))`.

**What should happen.** The two calls differ only in the static type of the receiver, so they should print the same number.

**From the analysis.** Reproduced; base and transition mode agree. A dynamic call finds its target before it evaluates the arguments, an interface call after it.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Instructions/EnsureDynamicMethodInstruction.cpp:129-268`](../../sourcecode/Runtime/Instructions/EnsureDynamicMethodInstruction.cpp#L129-L268)
- [`sourcecode/Runtime/Instructions/CallCheckedInstanceMethod.cpp:290`](../../sourcecode/Runtime/Instructions/CallCheckedInstanceMethod.cpp#L290)
- [`sourcecode/TypeChecker/TypeExtensions.cs:191`](../../sourcecode/TypeChecker/TypeExtensions.cs#L191)
- [`sourcecode/Runtime/Runtime/IMT/NomIMTUtils.cpp:264`](../../sourcecode/Runtime/Runtime/IMT/NomIMTUtils.cpp#L264)
- [`sourcecode/Runtime/Runtime/IMT/NomIMTUtils.cpp:276`](../../sourcecode/Runtime/Runtime/IMT/NomIMTUtils.cpp#L276)

## Program

`bugs/run.sh D-11` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### The argument replaces the called field

```text
$ nom -p . T
exit 0
dyn: 40
IScale: 1004

$ nom -p . --trans T
exit 0
dyn: 40
IScale: 1004
```
