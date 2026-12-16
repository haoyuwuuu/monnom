# monnom

## TODO

Known gaps in the compiler and the runtime. Nobody is working on them at the moment.

Compiler (`nomc`):

- [ ] **Type test `if (x : T)`.** It parses, but `nomc` crashes with `NotImplementedException`: `VisitIfTypeStmt` in [CodeTransformer.cs](sourcecode/TypeChecker/CodeTransformer.cs) is not written.
- [ ] **`ifobj (b) { … }`.** The branch should run when `b` is not null, but it runs when `b` is null: `VisitIfObjStmt` in [CodeTransformer.cs](sourcecode/TypeChecker/CodeTransformer.cs) builds the same null check as `ifnull`.
- [ ] **Using `b` inside `ifobj (b)` or `ifnull (b)`.** Both branches reject it with "Variable b is not guaranteed to have been initialized!". To test a `Box? b` and then use it, copy it to a `dyn` local: `dyn d = b; if (d == null) { … } else { … d.V … }`.
- [ ] **Cast from `T?` to `T`.** With `Box? b`, the cast `(Box) b` is rejected with "Expected type Box?, but found Box". Casting the `dyn` copy does not help: `dyn d = b; Box c = (Box) d;` compiles, but `nom` aborts.

Runtime (`nom`):

- [ ] **`T?` with a type variable.** `new ArrayList<T?>()` inside a generic class compiles, but `nom` crashes with a segmentation fault when it loads the class. `GenerateRTInstantiation` in [NomMaybeType.cpp](sourcecode/Runtime/IR/Types/NomMaybeType.cpp) calls `NOM_RTInstantiateMaybe`, which is never declared in the LLVM module.
- [ ] **Wrong primitive for an `Int` or `Float` parameter.** With `class I { public constructor(Int v) { … } }`, the code `dyn b = x == 3; new I(b);` makes `nom` abort while it compiles the method. It should stop with "Cast failed!" when the call runs. Constructors, static methods and instance methods are all affected.
