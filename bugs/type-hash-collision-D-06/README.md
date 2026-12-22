# D-6: Two run-time instantiations with the same argument hash share one type object

| | |
|---|---|
| Ledger row | D-6, low-level, Scenario 4 of the modeling brief |
| Phase 3 | model checking found it: Bug 6 of [`bug-report.md`](../specular/spec/bug-report.md), severity High, invariant `OneObjectPerType`, config `hunt-variants/s4_types_v4.cfg` |

**What goes wrong.** The second one gets the type object of the first: a correct cast ends with `Cast failed!`, and a wrong cast is accepted.

**When.** Two instantiations of one generic interface whose argument lists have the same hash are made at run time, e.g. with classes named `Abcda` and `BbcdB`, or `IDuo<Int, IBox<String>>` and `IDuo<String, IBox<Int>>`.

**What should happen.** Program `a` should print `I am Abcda` and `I am BbcdB`. In program `b`, the cast of the box that holds a `BbcdB` to `IBox<IBox<Abcda>>` should end with `Cast failed!`.

**From the analysis.** Reproduced in both modes, with controls. The key kept in `runtimeInstantiations` points to the stack array of the call that created it. A later lookup from the same stack depth compares the new array with itself, so only the hash decides. A lookup from another depth misses and creates a duplicate that is never freed (2,000 recursion levels gave 2,000 type objects).

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/IR/Data/NomInterface.cpp:784-805`](../../sourcecode/Runtime/IR/Data/NomInterface.cpp#L784-L805)
- [`sourcecode/Runtime/IR/Data/NomInterface.h:20-38`](../../sourcecode/Runtime/IR/Data/NomInterface.h#L20-L38)
- [`sourcecode/Runtime/Runtime/NomTypeRegistry.cpp:126-129`](../../sourcecode/Runtime/Runtime/NomTypeRegistry.cpp#L126-L129)
- [`sourcecode/Runtime/Runtime/NomTypeRegistry.cpp:175-179`](../../sourcecode/Runtime/Runtime/NomTypeRegistry.cpp#L175-L179)
- [`sourcecode/Runtime/IR/Types/NomClassType.cpp:253-256`](../../sourcecode/Runtime/IR/Types/NomClassType.cpp#L253-L256)
- [`sourcecode/Runtime/IR/Types/NomType.h:131-150`](../../sourcecode/Runtime/IR/Types/NomType.h#L131-L150)

## Programs

`bugs/run.sh D-6` compiles and runs them in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### `a/`: a correct cast is rejected

```text
$ nom -p . T
exit 1
I am Abcda


ERROR!
Cast failed!Aborting...

------------------------------------------------------

$ nom -p . --trans T
exit 1
I am Abcda


ERROR!
Cast failed!Aborting...

------------------------------------------------------
```

### `b/`: a wrong cast is accepted: `b` holds a `BbcdB`

```text
$ nom -p . T
exit 0
cast accepted
I am BbcdB

$ nom -p . --trans T
exit 0
cast accepted
I am BbcdB
```
