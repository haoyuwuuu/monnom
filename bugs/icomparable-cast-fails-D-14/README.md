# D-14: A correct cast of a small `Int` to `IComparable<T>` fails in generic code

| | |
|---|---|
| Ledger row | D-14, low-level |

**What goes wrong.** A correct cast ends with `Cast failed!`, exit 1.

**When.** Generic code casts a `dyn` value `5` to `IComparable<T>` with `T` = `Int`.

**What should happen.** The cast of `5` to `IComparable<Int>` is correct. Program `a` should print `cast ok` and the result of the comparison, and program `b` should print `a small Int works` in both modes, as `--trans` does.

**From the analysis.** Reproduced in both modes for `Int`; `Float` takes the same code, by reading. The code generator asks `IsDisjoint` with `T` unsubstituted, gets true, and emits the failing branch. The modes can differ: the result of `fun Get(Int k) : IComparable<T>` called through `ICmp<Int>` is rejected in base mode and accepted with `--trans`, where the entry's cast is specialised to `Int`.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Runtime/Typing/RTCast.cpp:359`](../../sourcecode/Runtime/Runtime/Typing/RTCast.cpp#L359)
- [`sourcecode/Runtime/Runtime/Typing/RTCast.cpp:374`](../../sourcecode/Runtime/Runtime/Typing/RTCast.cpp#L374)
- [`sourcecode/Runtime/Runtime/Typing/RTCast.cpp:389`](../../sourcecode/Runtime/Runtime/Typing/RTCast.cpp#L389)
- [`sourcecode/Runtime/Runtime/Typing/RTCast.cpp:404`](../../sourcecode/Runtime/Runtime/Typing/RTCast.cpp#L404)
- [`sourcecode/Runtime/Runtime/Typing/RTCast.cpp:419`](../../sourcecode/Runtime/Runtime/Typing/RTCast.cpp#L419)

## Programs

`bugs/run.sh D-14` compiles and runs them in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### `a/`: a correct cast to `IComparable<T>` fails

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

### `b/`: the same as a result cast; base mode and `--trans` differ

```text
$ nom -p . T
exit 1
a large Int works


ERROR!
Cast failed!Aborting...

------------------------------------------------------

$ nom -p . --trans T
exit 0
a large Int works
a small Int works
```
