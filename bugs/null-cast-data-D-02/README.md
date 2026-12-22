# D-2: The result cast of an interface call reads null cast data

| | |
|---|---|
| Ledger row | D-2, protocol, Scenario 3 of the modeling brief |
| Phase 3 | model checking found it: Bug 2 of [`bug-report.md`](../specular/spec/bug-report.md), severity High, invariant `NoCrash`, config `hunt-variants/s3_casts_v2.cfg` |

**What goes wrong.** The cast function treats null as a single cast type, because the low bit is 0, and reads the class descriptor through address 0: exit 139.

**When.** A typed interface call whose result needs a cast reaches a record or lambda whose cast data is still null.

**What should happen.** `m(3)` returns a valid shape, so `s.Area(10)` should print `30`, as `--trans` does in program `a`.

**From the analysis.** Reproduced in both modes with a value that D-1 leaves without cast data (checked with gdb). The guard in the IMT entry tests for null, but then calls the same cast function. An entry for a closed return type never reads the cast data: when another record of the same literal has made the entry first, base mode exits 139 and `--trans` prints the right result.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/IR/CallTags/NomInterfaceCallTag.cpp:305-341`](../../sourcecode/Runtime/IR/CallTags/NomInterfaceCallTag.cpp#L305-L341)
- [`sourcecode/Runtime/Runtime/IMT/NomIMTResultCast.cpp:261-266`](../../sourcecode/Runtime/Runtime/IMT/NomIMTResultCast.cpp#L261-L266)

## Programs

`bugs/run.sh D-2` compiles and runs them in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### `a/`: interface value without cast data; base mode and `--trans` differ

```text
$ nom -p . T
exit 139
20 first shape
got the second shape

$ nom -p . --trans T
exit 0
20 first shape
got the second shape
30
```

### `b/`: the same without the first shape

```text
$ nom -p . T
exit 139
got the shape

$ nom -p . --trans T
exit 139
got the shape
```
