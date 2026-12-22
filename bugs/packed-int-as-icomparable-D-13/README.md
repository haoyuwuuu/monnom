# D-13: A packed `Int` or `Float` used as `IComparable<T>` in generic code is taken for an object pointer

| | |
|---|---|
| Ledger row | D-13, low-level |

**What goes wrong.** The packed value is used as an object pointer: exit 139.

**When.** Generic code calls a method on an `IComparable<T>` value that is a packed `Int` or `Float`, e.g. `Util.Cmp<Int>(5, 6)`.

**What should happen.** `Util.Cmp<Int>(5, 6)` should return the comparison of 5 and 6, as the call with a large `Int` does.

**From the analysis.** Reproduced in both modes for `Int`, `Float` and a field of type `T`; an `Int` too large to be packed works. The generated code assumes that a value of this type is never primitive, because it tests the type with `T` unsubstituted.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/RuntimeData/Headers/RefValueHeader.cpp:345-347`](../../sourcecode/Runtime/RuntimeData/Headers/RefValueHeader.cpp#L345-L347)
- [`sourcecode/Runtime/RuntimeData/Headers/RefValueHeader.cpp:443-447`](../../sourcecode/Runtime/RuntimeData/Headers/RefValueHeader.cpp#L443-L447)
- [`sourcecode/Runtime/IR/Types/NomClassType.cpp:622-627`](../../sourcecode/Runtime/IR/Types/NomClassType.cpp#L622-L627)
- [`sourcecode/Runtime/IR/Types/NomTypeVar.cpp:33-35`](../../sourcecode/Runtime/IR/Types/NomTypeVar.cpp#L33-L35)
- [`sourcecode/Runtime/IR/Types/NomTopType.cpp:25-27`](../../sourcecode/Runtime/IR/Types/NomTopType.cpp#L25-L27)

## Program

`bugs/run.sh D-13` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### A packed `Int` as an `IComparable<T>`

```text
$ nom -p . T
exit 139
1 for a large Int

$ nom -p . --trans T
exit 139
1 for a large Int
```
