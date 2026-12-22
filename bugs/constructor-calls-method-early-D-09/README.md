# D-9: A class constructor can call a method on `this` before all fields are assigned

| | |
|---|---|
| Ledger row | D-9, protocol, Scenario 5 of the modeling brief |
| Phase 3 | model checking found it: Bug 9 of [`bug-report.md`](../specular/spec/bug-report.md), severity Medium, invariant `FieldHasDeclaredType`, config `hunt-variants/s5_fields_v2.cfg` |
| Known before | partly: `gtp-benchmark-monnom/README.md:169` tells programs to avoid it; not fixed |

**What goes wrong.** The method reads a field that was never written: a null pointer for an object field (exit 139), 0 for a primitive field.

**When.** A class constructor calls a method on `this` before it has assigned all fields.

**What should happen.** The constructor calls `Get`, which reads `b`, before it assigns `b`. `nomc` should reject the call on `this` before all fields are assigned, or the read should end with an error.

**From the analysis.** Reproduced for a class-typed field, by reading for the others. The compiler checks no assignment order for `this`.

**Code** (commit `fd223bca`):

- [`sourcecode/TypeChecker/CodeTransformEnvironment.cs:945-950`](../../sourcecode/TypeChecker/CodeTransformEnvironment.cs#L945-L950)
- [`sourcecode/TypeChecker/CodeTransformEnvironment.cs:1335-1425`](../../sourcecode/TypeChecker/CodeTransformEnvironment.cs#L1335-L1425)
- [`sourcecode/TypeChecker/TypeChecker.cs:792-847`](../../sourcecode/TypeChecker/TypeChecker.cs#L792-L847)

## Program

`bugs/run.sh D-9` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### A constructor calls a method before it has set all fields

```text
$ nom -p . T
exit 139

$ nom -p . --trans T
exit 139
```
