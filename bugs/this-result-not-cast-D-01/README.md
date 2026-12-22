# D-1: A `this` method called through a sub-interface or a second interface skips the result cast

| | |
|---|---|
| Ledger row | D-1, protocol, Scenario 3 of the modeling brief |
| Phase 3 | model checking found it: Bug 1 of [`bug-report.md`](../specular/spec/bug-report.md), severity Critical, invariant `TypedResultConforms`, config `MC_hunt_s3_casts.cfg` |

**What goes wrong.** The declared return type is not enforced. A `String` returned through `fun this(Int) : Int` is used as an `Int` (the program prints an address and exits 0), and a returned lambda does not get its interface type (a later call exits 139).

**When.** A lambda, or a record with a `this` method, is cast to two unrelated interfaces with a `this` method, or only to a sub-interface that inherits `this`. It is then called through the interface that declares `this`.

**What should happen.** The call `i(1)` should end with `Cast failed!` (exit 1), because the lambda returns a `String` where `IntFn` declares `Int`. Program `b`, which casts to one interface only, does that.

**From the analysis.** Reproduced in both modes; with a single direct cast, or with `--nolambdaopt`, the same programs end with `Cast failed!`. With lambda optimization, unnamed methods get no method-table entry (`NomInterface.cpp:77`). The check function `NOM_RT_CRT_*`, which the mismatch path and the cast-list loop call, is built from that table, so no branch matches the call-tag. Introduced by 65918e56.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/IR/Data/NomInterface.cpp:76-83`](../../sourcecode/Runtime/IR/Data/NomInterface.cpp#L76-L83)
- [`sourcecode/Runtime/IR/Data/NomInterface.cpp:665-771`](../../sourcecode/Runtime/IR/Data/NomInterface.cpp#L665-L771)
- [`sourcecode/Runtime/IR/CallTags/NomInterfaceCallTag.cpp:376-438`](../../sourcecode/Runtime/IR/CallTags/NomInterfaceCallTag.cpp#L376-L438)
- [`sourcecode/Runtime/IR/CallTags/NomInterfaceCallTag.cpp:441-496`](../../sourcecode/Runtime/IR/CallTags/NomInterfaceCallTag.cpp#L441-L496)

## Programs

`bugs/run.sh D-1` compiles and runs them in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### `a/`: a `String` becomes an `Int`

```text
$ nom -p . T
exit 0
Int result: <address>

$ nom -p . --trans T
exit 0
Int result: <address>
```

### `b/`: control: the same without the second cast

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

### `c/`: only cast to a sub-interface that inherits `this`

```text
$ nom -p . T
exit 0
Int result: <address>

$ nom -p . --trans T
exit 0
Int result: <address>
```
