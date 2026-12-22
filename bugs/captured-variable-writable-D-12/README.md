# D-12: Code outside a record can write a variable captured by a record method

| | |
|---|---|
| Ledger row | D-12, protocol, Scenario 2 of the modeling brief |
| Phase 3 | model checking found it: Bug 12 of [`bug-report.md`](../specular/spec/bug-report.md), severity High, invariant `CapturedVariablePrivate`, config `MC_hunt_s2_frozen.cfg` |

**What goes wrong.** The write replaces the captured variable and changes the method's result; with another type the program ends with `Cast failed!`.

**When.** A record method captures a local variable `secret`, and code outside the record writes `r.secret = 100`, or adds a field with that name and another type.

**What should happen.** A captured variable should not be a field of the record. In `a`, `Get` should still return `42` after `r.secret = 100`. In `b`, `r.tag` should become a new field and print `a new field`. In `c`, `r.Get = 100` should end with `Cannot write field with the same name as a record method!`, as it does for the record without the capture.

**From the analysis.** Reproduced in both modes; the variable can also be read from outside. A captured variable becomes an ordinary field of the record. `CaptureField` passes `isReadOnly = true`, but the `TDStructField` constructor drops the argument, so the bytecode always says 0. The runtime stores the flag and no write path tests it. If the captured variable has the name of a record method, a write to that name is accepted too, although it is an error without the capture (`NomRecord.cpp:326-328`).

**Code** (commit `fd223bca`):

- [`sourcecode/TypeChecker/TDStructField.cs:15-23`](../../sourcecode/TypeChecker/TDStructField.cs#L15-L23)
- [`sourcecode/TypeChecker/StructTransformEnvironment.cs:341-346`](../../sourcecode/TypeChecker/StructTransformEnvironment.cs#L341-L346)
- [`sourcecode/TypeChecker/StructTransformEnvironment.cs:435-438`](../../sourcecode/TypeChecker/StructTransformEnvironment.cs#L435-L438)
- [`sourcecode/Runtime/IR/NomField.cpp:250-254`](../../sourcecode/Runtime/IR/NomField.cpp#L250-L254)
- [`sourcecode/Runtime/IR/Data/NomRecord.cpp:270-371`](../../sourcecode/Runtime/IR/Data/NomRecord.cpp#L270-L371)

## Programs

`bugs/run.sh D-12` compiles and runs them in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### `a/`: a captured variable is overwritten

```text
$ nom -p . T
exit 0
42
101

$ nom -p . --trans T
exit 0
42
101
```

### `b/`: a new field has the name of a captured variable

```text
$ nom -p . T
exit 1


ERROR!
Cast failed!Aborting...

------------------------------------------------------

$ nom -p . --trans T
exit 1


ERROR!
Cast failed!Aborting...

------------------------------------------------------
```

### `c/`: a captured variable with the name of a method

```text
$ nom -p . T
exit 1
7 from the method
100 from the captured variable


ERROR!
Cannot write field with the same name as a record method!
Aborting...

------------------------------------------------------

$ nom -p . --trans T
exit 1
7 from the method
100 from the captured variable


ERROR!
Cannot write field with the same name as a record method!
Aborting...

------------------------------------------------------
```
