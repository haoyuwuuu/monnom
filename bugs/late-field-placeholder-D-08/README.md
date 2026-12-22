# D-8: A method called before a late field initializer has run reads a `null` placeholder

| | |
|---|---|
| Ledger row | D-8, protocol, Scenario 5 of the modeling brief |
| Phase 3 | model checking found it: Bug 8 of [`bug-report.md`](../specular/spec/bug-report.md), severity Medium, invariant `NoReadBeforeWrite`, config `hunt-variants/s5_fields_v3.cfg` |

**What goes wrong.** The field holds a `null` placeholder of the wrong type: class and `String` fields exit 139, `Int`, `Float` and `Bool` fields read `0`, `0.0` and `false`, and a call through an interface field prints `Called invalid IMT method!`.

**When.** The initializer of a record field refers to the record, so it runs after the construction. A method called during that time reads a field whose initializer has not run yet.

**What should happen.** No program should read a field before its initializer has run (invariant `NoReadBeforeWrite` of the model). Such a read should end with an error, the same in both modes, and not give `0`, `null` or a crash.

**From the analysis.** Reproduced in both modes for seven kinds of fields. The modes can differ: when a record method returns a `String` field that is still the placeholder, base mode ends with `Cast failed!` and `--trans` lets `null` through as a `String`. The placeholders came with a33ec7b3.

**Code** (commit `fd223bca`):

- [`sourcecode/TypeChecker/CodeTransformer.cs:835-840`](../../sourcecode/TypeChecker/CodeTransformer.cs#L835-L840)
- [`sourcecode/TypeChecker/CodeTransformer.cs:959-969`](../../sourcecode/TypeChecker/CodeTransformer.cs#L959-L969)
- [`sourcecode/Runtime/RuntimeData/Headers/RecordHeader.cpp:180-184`](../../sourcecode/Runtime/RuntimeData/Headers/RecordHeader.cpp#L180-L184)

## Programs

`bugs/run.sh D-8` compiles and runs them in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### `a/`: fields that are read before their initializer ran

```text
$ nom -p . T
exit 139
1 5

$ nom -p . --trans T
exit 139
1 5
```

### `b/`: a placeholder leaves a typed call; base mode and `--trans` differ

```text
$ nom -p . T
exit 1
late


ERROR!
Cast failed!Aborting...

------------------------------------------------------

$ nom -p . --trans T
exit 0
late
First is null: true
```
