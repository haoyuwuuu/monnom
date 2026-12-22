# D-7: A record literal stores a `dyn` value in a field of a declared non-interface type without a cast

| | |
|---|---|
| Ledger row | D-7, protocol, Scenario 5 of the modeling brief |
| Phase 3 | model checking found it: Bug 7 of [`bug-report.md`](../specular/spec/bug-report.md), severity Critical, invariant `FieldHasDeclaredType`, config `MC_hunt_s5_fields.cfg` |
| Known before | partly: the comment at `CodeTransformer.cs:849-853` accepts it for generic class types; not fixed |

**What goes wrong.** The value is stored without a cast. A `String` is read as an `Int` (an address), an `Int` and a `Float` are read as each other's bits, an object of class `B` is read with the layout of `A`, and a `String` or `Bool` field that holds an `Int` exits 139.

**When.** A record literal gives a declared field a `dyn` value of another type: `new (Int w = s) {...}` where `s` is a `String`; the same for `Float`, `Bool`, `String` and class-typed fields.

**What should happen.** A record literal should cast each value to the declared type of its field, so `new (Int w = s)` with a `String` in `s`, and `new (String S = s)` with an `Int` in `s`, should end with `Cast failed!` in both modes.

**From the analysis.** Reproduced in both modes. Only interface-typed fields are cast. The comment in the compiler justifies this for generic class types, but the code skips the cast for every type that is not an interface. These values have never been cast since the first version (5e995b06); 641c0a38 added the cast for interface types. The modes can differ: a method that returns a `String` field holding an `Int` ends with `Cast failed!` in base mode, and with `--trans` the `Int` passes as a `String` (exit 139), because an entry skips the cast when the declared type fits (`NomIMTResultCast.cpp:110-114`).

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/RuntimeData/Headers/RecordHeader.cpp:180-184`](../../sourcecode/Runtime/RuntimeData/Headers/RecordHeader.cpp#L180-L184)
- [`sourcecode/TypeChecker/CodeTransformer.cs:844-860`](../../sourcecode/TypeChecker/CodeTransformer.cs#L844-L860)

## Programs

`bugs/run.sh D-7` compiles and runs them in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### `a/`: a `String` in an `Int` field

```text
$ nom -p . T
exit 0
<address>

$ nom -p . --trans T
exit 0
<address>
```

### `b/`: an `Int` in a `String` field; base mode and `--trans` differ

```text
$ nom -p . T
exit 1
ok


ERROR!
Cast failed!Aborting...

------------------------------------------------------

$ nom -p . --trans T
exit 139
ok
the Int passed as a String
```
