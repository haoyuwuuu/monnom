# Bug Report — MonNom runtime (`nom`)

Phase 3 (spec validation) of the Specular run on the MonNom runtime
(`sourcecode/Runtime`). The spec converged in one round (`changelog.md`);
this report covers the bug hunting that followed. `findings.json` lists the
same bugs for the next phase.

## Summary

- Scenarios tested: 6 (Scenarios 1 to 6 of the modeling brief)
- Bugs found: 12. All twelve are Case C: the counterexample is a behaviour of
  the runtime, checked against the source. They are the twelve model-checking
  rows D-1 to D-12 of the defect ledger of the modeling brief, and real traces
  of Phase 2.5 record each of them. No counterexample was Case A or Case B, so
  neither the invariants nor the spec changed during hunting, and no defect
  outside the ledger turned up.
- Configs run: all 34 `MC_hunt_*.cfg`, `MC_basemode.cfg`, and 15 hunt variants
  in `spec/hunt-variants/` (below). The run ledger
  `spec/output/hunt-runs.tsv` lists every TLC run of this phase with its log
  in `spec/output/`.
- Method: a breadth-first search of 30 minutes per cfg, then, unless it
  exhausted the state space, a simulation of 30 minutes with traces of up to
  60 steps.
  - 20 cfgs were exhausted without a violation (2 of them in Phase 2 on the
    same files; in this phase they ran beside a dozen other TLC jobs and used
    their 30 minutes, so they were simulated as well).
  - 10 cfgs used their 30 minutes of breadth-first search and their
    simulation without a violation.
  - 5 cfgs stopped on a violation. Each was explored further through hunt
    variants that avoid the defect found or drop its invariant, until the
    remaining runs found nothing new:
    `s2_frozen`, `s3_casts`, `s4_types`, `s5_fields`, `s6_modes`.

Severity: **Critical**, an ordinary typed program uses a value of the wrong
type, or a cast accepts one, without any error. **High**, the runtime reads
or calls through a null pointer, a cast answers wrongly for a rarer program
shape (types made at run time whose argument hashes collide), or code
outside a record writes a variable that the record captured. **Medium**, a
program reads a placeholder or an unassigned field, the order of evaluation
differs between kinds of call, or the two modes fail differently on a
program that is wrong anyway.

| Bug | Severity | Ledger row | Invariant violated | Config |
|---|---|---|---|---|
| 1 | Critical | D-1 | TypedResultConforms | `MC_hunt_s3_casts.cfg` |
| 2 | High | D-2 | NoCrash | `hunt-variants/s3_casts_v2.cfg` |
| 3 | High | D-3 | CastIsDefined | `hunt-variants/s4_types_v3.cfg` |
| 4 | Critical | D-4 | TypeEqIsStructural | `MC_hunt_s4_types.cfg` |
| 5 | Critical | D-5 | TypeEqIsStructural | `hunt-variants/s4_types_v2.cfg` |
| 6 | High | D-6 | OneObjectPerType | `hunt-variants/s4_types_v4.cfg` |
| 7 | Critical | D-7 | FieldHasDeclaredType | `MC_hunt_s5_fields.cfg` |
| 8 | Medium | D-8 | NoReadBeforeWrite | `hunt-variants/s5_fields_v3.cfg` |
| 9 | Medium | D-9 | FieldHasDeclaredType | `hunt-variants/s5_fields_v2.cfg` |
| 10 | Medium | D-10 | TransEqualsBase | `hunt-variants/s6_modes_v2.cfg` |
| 11 | Medium | D-11 | AnnotationPreservesOutcome | `MC_hunt_s6_modes.cfg` |
| 12 | High | D-12 | CapturedVariablePrivate | `MC_hunt_s2_frozen.cfg` |

## Bug 1: A `this` method called through a sub-interface or a second interface skips the result cast

- **Scenario**: 3 (cast data and result casts); ledger row D-1
- **Severity**: Critical
- **Invariant violated**: TypedResultConforms
- **Config**: MC_hunt_s3_casts.cfg
- **Counterexample**: 7 states, `spec/output/MC_hunt_s3_casts_bfs1_TypedResultConforms.out` (breadth-first, depth 8, 2,307,938 states generated, 726,111 distinct, 25 min 19 s)

### Trace Summary

1. State 2: record `o1` is constructed from the literal `RFn`, whose `this` method returns a `String`.
2. State 3: `o1` is cast to `SubFn`, a sub-interface that inherits `fun this(Int) : Int` from `IntFn`. The cast data of `o1` is the single type `SubFn`.
3. State 4: a typed invoke of `o1` at static type `SubFn` with the call-tag `IntFn_this`.
4. State 5: the receiver has no IMT entry for the tag, so the interface call-tag calls the receiver back (`via |-> "ict"`, target kind `This`).
5. State 6: the body returns the `String`.
6. State 7: the call ends and its `String` result is used as the declared `Int` (`resultUnfit`).

A simulation of `hunt-variants/s3_casts_v2.cfg` (Bug 2) shows the second shape of the defect. A lambda cast to two unrelated interfaces, `StrFn` and `IMake`, returns a record through `IMake_this` without a cast (state 11 of that counterexample).

### Root Cause

With lambda optimization, the default, an unnamed method (`this`) gets no entry in the interface's method table (`NomInterface.cpp:76-83`). The interface call-tag compares the receiver's single cast type with the interface that declares the method (`NomInterfaceCallTag.cpp:339-348`). For `SubFn`, or for a second unrelated interface, the comparison fails. The mismatch path then calls the return-value check function `NOM_RT_CRT_*` of the cast type (`NomInterfaceCallTag.cpp:376-438`). That function is built from the method table (`NomInterface.cpp:665-771`), so no branch matches the `this` call-tag. The result leaves through `outPHI` unchanged (`NomInterfaceCallTag.cpp:436`). With a single direct cast, or with `--nolambdaopt`, the result is cast and the programs end with `Cast failed!`. The real traces `d01_two_this_casts_{base,trans}` and `d01c_sub_interface_{base,trans}` record the same unchecked result in both modes.

### Affected Code

- `sourcecode/Runtime/IR/Data/NomInterface.cpp:76-83`: unnamed methods get no method-table entry when lambda optimization is on.
- `sourcecode/Runtime/IR/Data/NomInterface.cpp:665-771`: the return-value check function is built from that table.
- `sourcecode/Runtime/IR/CallTags/NomInterfaceCallTag.cpp:376-438`: the mismatch path of `GenerateResultCast` returns the uncast result.
- `sourcecode/Runtime/IR/CallTags/NomInterfaceCallTag.cpp:441-496`: the cast-list path uses the same check functions.

### Recommendation

Give the check function a branch for the `this` method of every interface that declares or inherits one, even when lambda optimization skips its method-table entry. Alternatively, cast the result to the declared return type of the call-tag's method in the mismatch path. Add a fail branch for a tag that no branch matches, so that a missing entry fails loudly.

---

## Bug 2: The result cast of an interface call reads null cast data

- **Scenario**: 3; ledger row D-2
- **Severity**: High
- **Invariant violated**: NoCrash (`NullCastData`)
- **Config**: `hunt-variants/s3_casts_v2.cfg`: `MC_hunt_s3_casts.cfg` with D-1 open and `TypedResultConforms` and `InterfaceValueIsCast` dropped. Those two fail first by D-1, which is the only way this model reaches a record that is held at an interface but has no cast data.
- **Counterexample**: 17 states, `spec/output/MC_hunt_s3_casts_v2_sim_NoCrash.out` (simulation, depth 60, found after 88,671 states and 1,746 traces, 4 min 5 s)

### Trace Summary

1. States 2 to 4: lambda `lMk` is cast to `StrFn` and then to `IMake`, two unrelated interfaces with a `this` method; lambda `lStr` is cast to `StrFn`.
2. States 5 to 8: a typed invoke of `lMk` through `StrFn_this` waits at its arguments. Within those arguments, `o1` is built from `RShape` and a nested typed invoke of `lMk` through `IMake_this` starts.
3. States 9 to 11: the `IMake` lambda returns the record `o1`. By Bug 1 the result is not cast, so `o1` is held as an `IShape` while its cast data stays empty.
4. States 12 to 16: an interface call `IShape_Area` on `o1` falls back through the bridge, installs an entry and runs the method.
5. State 17: the interface call-tag casts the result and reads the class descriptor of the null cast data: outcome `crash NullCastData`.

### Root Cause

`NomInterfaceCallTag::GenerateResultCast` (`NomInterfaceCallTag.cpp:300-341`) reads the cast data of the receiver and tests only its low bit. Null has the low bit 0, so it is treated as a single cast type, and `GenerateReadClassDescriptorLink` reads through address 0. The guard of an IMT entry tests for null (`NomIMTResultCast.cpp:261-266`), but its mismatch path calls the same cast function. A record or lambda reaches an interface-typed place without cast data only through Bug 1, so the two defects come together. The real traces `d02_null_cast_data_{base,trans}` and `d02b_null_cast_data_first_{base,trans}` end with exit 139. The ledger records one difference between the modes: an entry for a closed return type never reads the cast data, so `--trans` prints the right result where base mode crashes.

### Affected Code

- `sourcecode/Runtime/IR/CallTags/NomInterfaceCallTag.cpp:305-341`: the single-cast branch is taken for null cast data.
- `sourcecode/Runtime/Runtime/IMT/NomIMTResultCast.cpp:261-266`: the entry's guard tests null but then falls back to the same cast.

### Recommendation

Test for null before reading the cast type. For null cast data, cast the result to the declared return type without the receiver's type arguments, or fail with a cast error. Fixing Bug 1 removes the known way to reach this state.

---

## Bug 3: A cast to a type variable that stands for a type made at run time calls a null cast function

- **Scenario**: 4 (identity of run-time types); ledger row D-3
- **Severity**: High
- **Invariant violated**: CastIsDefined. The same state also violates NoCrash (`NullCastFunction`).
- **Config**: `hunt-variants/s4_types_v3.cfg`: `MC_hunt_s4_types.cfg` with D-4 and D-5 avoided.
- **Counterexample**: 4 states, `spec/output/MC_hunt_s4_types_v3_bfs.out` (breadth-first)

### Trace Summary

1. State 2: record `o1` is constructed from `RB`.
2. State 3: generic code instantiates `IBox<IBox<Int>>` at run time from the stack frame `d1`. The type registry gets the type object with id 1.
3. State 4: `o1` is cast to a type variable bound to that run-time type (`Impose`, `viaVar`). The cast calls the cast function of the type object, which is null: outcome `crash NullCastFunction`, ghost flag `castUndefined`.

### Root Cause

`RTCast::GenerateMonotonicCast` calls the cast function that it reads from the target type (`RTCast.cpp:545-555`). For a type instantiated at run time, that function comes from the interface or class descriptor. There `GetCastFunction` returns `ConstantPointerNull` (`NomInterface.cpp:772-776`, `NomClass.cpp:788-792`), because only static types get a compiled cast function. The real traces `d03_cast_to_runtime_type_variable_{base,trans}` end with exit 139 and the instruction pointer at 0.

### Affected Code

- `sourcecode/Runtime/Runtime/Typing/RTCast.cpp:545-555`: calls the cast function read from the type, without a null check.
- `sourcecode/Runtime/IR/Data/NomInterface.cpp:772-776`: `GetCastFunction` returns null for an interface.
- `sourcecode/Runtime/IR/Data/NomClass.cpp:788-792`: the same for a class.

### Recommendation

Compile a generic cast function per descriptor and store it in the run-time type object when the type is made. Otherwise, test for null and fall back to a generic run-time cast for such types.

---

## Bug 4: Type equality answers true for pointer-equal types without comparing their substitutions

- **Scenario**: 4; ledger row D-4
- **Severity**: Critical
- **Invariant violated**: TypeEqIsStructural
- **Config**: MC_hunt_s4_types.cfg
- **Counterexample**: 2 states, `spec/output/MC_hunt_s4_types_bfs1_TypeEqIsStructural.out` (breadth-first, depth 4)

### Trace Summary

1. State 1: the class `Q<T> implements J<T>` holds an object `qInt` of type `Q<Int>`.
2. State 2: a method of a `Q` whose `T` is bound to `IBox<Int>` casts `qInt` to `J<T>`. The cast compares the type argument `T` of `J<T>` (substitution `<<IBox<Int>>>`) with `T` of `Q<Int>` (substitution `<<Int>>`). Both are the same type object, so the cast succeeds, `qInt` is held as a `J<IBox<Int>>`, and `typeEqDiff` is set.

With `TypeEqIsStructural` and `OneObjectPerType` dropped (`hunt-variants/s4_types_v5.cfg`), the next invariant to fail is `ClassGetsKnownTag`, in 2 states (`spec/output/MC_hunt_s4_types_v5_bfs.out`). That failure is the same wrong cast seen from the class side, not another defect.

### Root Cause

`RT_NOM_TypeEQ` begins with `CreatePointerEq(lefttype, righttype)` and branches to the success block when it holds (`RTTypeEq.cpp:89-93`). It does not look at the two substitution stacks, although a type variable is bound differently on the two sides. The same shortcut in `RTSubtyping.cpp:65-69` requires both stacks to be null. The real traces `d04_typeeq_same_object_{base,trans}` show that `Q<String>` accepts a `Q<Int>` as a `J<String>`, and that using its element as a `String` exits 139.

### Affected Code

- `sourcecode/Runtime/Runtime/Typing/RTTypeEq.cpp:89-93`: pointer-equality shortcut that ignores the substitutions.
- `sourcecode/Runtime/Runtime/Typing/RTCast.cpp:239-245`: the class cast calls it.
- `sourcecode/Runtime/IR/Types/NomClassType.cpp:376-391`: generated type-argument comparison.

### Recommendation

Take the shortcut only when both substitution stacks are null, or when the types contain no type variables. Do the same as `RTSubtyping.cpp:65-69`.

---

## Bug 5: A cast to `C<dyn>` accepts every `C<X>`

- **Scenario**: 4; ledger row D-5
- **Severity**: Critical
- **Invariant violated**: TypeEqIsStructural
- **Config**: `hunt-variants/s4_types_v2.cfg` (`MC_hunt_s4_types.cfg` with D-4 avoided)
- **Counterexample**: 3 states, `spec/output/MC_hunt_s4_types_v2_bfs.out` (breadth-first)

### Trace Summary

1. State 2: record `o1` is constructed. This step does not matter for the defect.
2. State 3: the object `bInt` of class type `Box<Int>` is cast to `Box<dyn>`. The type-argument comparison accepts `Int` for `dyn`, so the cast succeeds and `typeEqDiff` is set.

### Root Cause

In the type-equality code, a right-hand type of kind `TKDynamic` branches to `pessimisticBlock`, which accepts (`RTTypeEq.cpp:350-353`). The class cast uses that comparison for the type arguments (`RTCast.cpp:193-204`, `NomClassType.cpp:333-339`). Invariant type arguments must be equal, and `dyn` is not equal to `Int`: `README.md:146` says that the two types do not match at run time. A cast to an interface type with a `dyn` argument is rejected, and so is a cast of `C<dyn>` to `C<X>`. The real traces `d05_class_dyn_argument_{base,trans}` read a `String` stored through `Box<dyn>` back as an `Int`.

### Affected Code

- `sourcecode/Runtime/Runtime/Typing/RTTypeEq.cpp:350-353`: `TKDynamic` on the right accepts.
- `sourcecode/Runtime/Runtime/Typing/RTCast.cpp:193-204`: the class cast compares type arguments with it.
- `sourcecode/Runtime/IR/Types/NomClassType.cpp:333-339`: inline comparison of type arguments.

### Recommendation

Treat `dyn` as an ordinary type argument in type equality: equal only to `dyn`. If the gradual semantics should allow `C<dyn>` as a view of `C<X>`, the reads and writes through that view need casts. The current code has neither.

---

## Bug 6: Two run-time instantiations with the same argument hash share one type object

- **Scenario**: 4; ledger row D-6
- **Severity**: High
- **Invariant violated**: OneObjectPerType
- **Config**: `hunt-variants/s4_types_v4.cfg` (`MC_hunt_s4_types.cfg` with D-3, D-4 and D-5 avoided)
- **Counterexample**: 3 states, `spec/output/MC_hunt_s4_types_v4_bfs.out` (breadth-first)

### Trace Summary

1. State 2: generic code instantiates `IBox<Abcda>` from the frame at depth `d1`. The registry stores a key with the address of the argument array (`d1`) and the hash of the arguments.
2. State 3: the same code instantiates `IBox<BbcdB>` from the same depth. Its arguments have the same hash. The lookup compares the stored array (now holding `BbcdB`) with itself and returns the type object of `IBox<Abcda>` (`instWrong`).

### Root Cause

`RT_NOM_GetUniqueInstantiation` keys `runtimeInstantiations` with a tuple of the type-argument array pointer, its size and its hash (`NomInterface.cpp:784-805`, `NomInterface.h:20-38`). The generated caller allocates that array on its stack (`NomTypeRegistry.cpp:126-129`), so the stored pointer refers to the frame of the call that created the entry. A later lookup from the same stack depth compares the new array with itself, so only the hash decides. A lookup from another depth misses and creates a duplicate type object that is never freed. The real traces `d06a_hash_collision_rejects_*` and `d06b_hash_collision_accepts_*` show a correct cast that fails and a wrong cast that is accepted.

### Affected Code

- `sourcecode/Runtime/IR/Data/NomInterface.cpp:784-805`: lookup and insert with a key that points to the caller's stack.
- `sourcecode/Runtime/IR/Data/NomInterface.h:20-38`: key type and equality.
- `sourcecode/Runtime/Runtime/NomTypeRegistry.cpp:126-129`: the type-argument and hash arrays are `alloca`s in the caller's frame.
- `sourcecode/Runtime/Runtime/NomTypeRegistry.cpp:175-179`: those arrays are passed to `RT_NOM_GetUniqueInstantiation`, which keeps the pointer in its key.

### Recommendation

Copy the type-argument array into memory owned by the table before inserting it, and compare the arguments element by element in the key's equality.

---

## Bug 7: A record literal stores a `dyn` value in a field of a declared non-interface type without a cast

- **Scenario**: 5 (declared field types, construction window); ledger row D-7
- **Severity**: Critical
- **Invariant violated**: FieldHasDeclaredType
- **Config**: MC_hunt_s5_fields.cfg
- **Counterexample**: 2 states, `spec/output/MC_hunt_s5_fields_bfs1_FieldHasDeclaredType.out` (breadth-first, depth 2)

### Trace Summary

1. State 2: record `o1` is constructed from `RN` with the `Int` field `w` given a `dyn` value that is a `String`. The field holds `"str"`, which violates its declared type.

### Root Cause

The compiler casts the initial value of a record field only when the field has an interface type (`CodeTransformer.cs:844-860`, `EnsureType` at 849-858). The runtime stores all field values without a cast (`RecordHeader.cpp:180-184`). The comment in the compiler justifies this for generic class types, but the code skips the cast for `Int`, `Float`, `Bool`, `String` and class types as well. The real traces `d07a_string_in_int_field_*` and `d07b_int_in_string_field_*` read a `String` as an `Int` (an address), and the `Int` in a `String` field exits 139. The modes can differ: an entry skips the result cast when the declared type fits (`NomIMTResultCast.cpp:110-114`), while the interface call-tag in base mode casts and fails.

### Affected Code

- `sourcecode/TypeChecker/CodeTransformer.cs:844-860`: only interface-typed fields are cast.
- `sourcecode/Runtime/RuntimeData/Headers/RecordHeader.cpp:180-184`: fields are written without a cast.

### Recommendation

Cast the value of every field whose declared type is not `dyn` to that type in the record constructor, or emit `EnsureType` for those types in the compiler.

---

## Bug 8: A method called before a late field initializer has run reads a `null` placeholder

- **Scenario**: 5; ledger row D-8
- **Severity**: Medium
- **Invariant violated**: NoReadBeforeWrite
- **Config**: `hunt-variants/s5_fields_v3.cfg` (`MC_hunt_s5_fields.cfg` with D-7 and D-9 avoided)
- **Counterexample**: 4 states, `spec/output/MC_hunt_s5_fields_v3_bfs.out` (breadth-first)

### Trace Summary

1. State 2: record `o1` is constructed from `RN`.
2. State 3: record `o2` is constructed from `RL`. Its fields `A` and `B` have initializers that refer to the record, so they are pending (`pendingInit = <<"A", "B">>`), hold the placeholder `uninit`, and an initializer frame is on the stack.
3. State 4: while the initializer runs, a read of `o2.A` returns the placeholder (`readUninit`).

`MC_hunt_s5_window.cfg`, which keeps D-8 open and checks `AfterWindowsClean`, is exhaustive and has no violation (322,996 distinct states, depth 29). Once no initializer is pending, nothing wrong is visible, although an entry compiled inside a window serves calls afterwards.

The variant `hunt-variants/s5_window_v2.cfg` lists `TransEqualsBase` and `TypedResultConforms` again and shows how the two modes differ inside the window. Its counterexample has 12 states (`spec/output/MC_hunt_s5_window_v2_bfs.out`, breadth-first, 26,757 distinct states, 1 min 55 s):

1. States 2 and 3: `o1` is built from `RN` and `o2` from `RL`, whose initializers are pending.
2. State 4: `o2` is cast to `IName`.
3. State 5: an interface call `IName_Name` on `o2` starts.
4. States 6 and 7: the bridge installs an entry for `RL`.
5. States 8 to 11: the method `Name` runs and reads the placeholder (`readUninit`, `readUnfit`).
6. State 12: the method returns the placeholder through the entry, which skips the result cast because the method's declared type fits (`resultUnfit`). In base mode the interface call-tag casts the result and ends with `Cast failed!` (`modeDiff`).

### Root Cause

A field whose initializer refers to the record gets a `NullInstruction` placeholder of type `dyn` (`CodeTransformer.cs:835-840`) and is written after the construction (`CodeTransformer.cs:959-969`). The runtime stores the placeholder without a cast (`RecordHeader.cpp:180-184`). A method that runs in between reads `null` at the declared type of the field. When such a method returns the field through an IMT entry, the entry skips the result cast because the declared type fits (`NomIMTResultCast.cpp:110-114`). Base mode casts in the interface call-tag and fails. The real traces `d08a_read_before_init_*` and `d08b_placeholder_leaves_call_*` show the 0, `false` and crash results.

### Affected Code

- `sourcecode/TypeChecker/CodeTransformer.cs:835-840`: placeholder for a late field.
- `sourcecode/TypeChecker/CodeTransformer.cs:959-969`: the late writes after the construction.
- `sourcecode/Runtime/RuntimeData/Headers/RecordHeader.cpp:180-184`: the placeholder is stored as the field value.
- `sourcecode/Runtime/Runtime/IMT/NomIMTResultCast.cpp:110-114`: an IMT entry skips the result cast when the method's declared return type fits, so `--trans` passes the placeholder on.

### Recommendation

Mark late fields as uninitialized, and check reads of such fields until their initializer has run, failing with an error instead of reading `null`. Alternatively, reject initializers that can call methods of the record before the fields are set.

---

## Bug 9: A class constructor can call a method on `this` before all fields are assigned

- **Scenario**: 5; ledger row D-9
- **Severity**: Medium
- **Invariant violated**: FieldHasDeclaredType (ghost flags `readUninit` and `readUnfit`)
- **Config**: `hunt-variants/s5_fields_v2.cfg` (`MC_hunt_s5_fields.cfg` with D-7 avoided)
- **Counterexample**: 5 states, `spec/output/MC_hunt_s5_fields_v2_bfs.out` (breadth-first)

### Trace Summary

1. States 2 and 3: records `o1` and `o2` are constructed from `RN`. These steps do not matter for the defect.
2. State 4: the constructor of the class object `a1` begins (`clsInit[a1] = "ctor"`) and has not assigned its fields yet.
3. State 5: the constructor calls a method of `this`, which reads an unassigned field (`readUninit`). The value does not fit the declared type (`readUnfit`).

### Root Cause

The compiler checks no assignment order for `this` in a constructor (`CodeTransformEnvironment.cs:945-950`, `CodeTransformEnvironment.cs:1335-1425`, `TypeChecker.cs:792-847`). A method called before a field is assigned reads its zero-initialized memory: a null pointer for an object field and 0 for a primitive one. `gtp-benchmark-monnom/README.md:169` tells programs to avoid this. The real traces `c2_ctor_reads_unset_field_*` and `d09_ctor_calls_method_*` record the read.

### Affected Code

- `sourcecode/TypeChecker/CodeTransformEnvironment.cs:945-950`: `this` is available from the start of the constructor.
- `sourcecode/TypeChecker/CodeTransformEnvironment.cs:1335-1425`: constructor code generation.
- `sourcecode/TypeChecker/TypeChecker.cs:792-847`: constructor type checking without a definite-assignment check.

### Recommendation

Add a definite-assignment check for the fields before the first use of `this` other than a field write. At least, report an error for a method call on `this` while fields are still unassigned.

---

## Bug 10: With `--trans`, a record method called with the wrong number of arguments throws an uncaught C++ exception

- **Scenario**: 6 (callers, receivers, two modes); ledger row D-10
- **Severity**: Medium
- **Invariant violated**: TransEqualsBase. The same state also violates NoCrash (`ArityException`).
- **Config**: `hunt-variants/s6_modes_v2.cfg` (`MC_hunt_s6_modes.cfg` with D-11 avoided)
- **Counterexample**: 7 states, `spec/output/MC_hunt_s6_modes_v2_bfs.out` (breadth-first, depth 7)

### Trace Summary

1. States 2 and 3: records `o1` and `o2` are constructed from `RF`, whose method `F` takes no parameter.
2. State 4: `o1` is cast to `IFoo`, whose method `F` takes one `Int`.
3. State 5: an interface call `IFoo_F` on `o1` with one `Int` argument.
4. State 6: the slot has no entry, the record call-tag finds the method `F` and calls the bridge.
5. State 7: the bridge compares the argument counts and throws: outcome `crash ArityException`. In base mode the same call ends with the error `Called record method F with invalid number of arguments!` and exit 1 (`modeDiff`).

### Root Cause

`IMTUtils` writes the message to `std::cerr` and executes `throw new std::exception()` (`NomIMTUtils.cpp:77-83`). Nothing in the JIT-compiled frames catches it, so the process aborts with exit 134. `Runtime/IMT/CLAUDE.md:92` states that the output of this error is the same in every mode. The real trace `d10_wrong_arity_trans` ends with exit 134, and `d10_wrong_arity_base` with exit 1.

### Affected Code

- `sourcecode/Runtime/Runtime/IMT/NomIMTUtils.cpp:77-83`: arity mismatch in the bridge throws a C++ exception.
- `sourcecode/Runtime/Runtime/IMT/NomVMIMTInterface.cpp:174-175`: the bridge's miss path calls `SetCallTagTarget` (`NomIMTUtils.cpp:104-116`), which reaches the throw before the triggering call gets to the record method's dispatcher.
- `sourcecode/Runtime/IR/Data/NomRecord.cpp:596-598`: the wrong-arity block that reports this error in base mode; the bridge path should end the same way.

### Recommendation

Report the error as base mode does: the record method's wrong-arity block (`NomRecord.cpp:596-598`) prints `Called record method F with invalid number of arguments!` and exits 1. Call the same failure path from the bridge, or let the bridge return a target whose entry goes to that block, so that both modes print the same message and exit the same way.

---

## Bug 11: A dynamic call finds its target before it evaluates the arguments, an interface call after them

- **Scenario**: 6; ledger row D-11
- **Severity**: Medium
- **Invariant violated**: AnnotationPreservesOutcome
- **Config**: MC_hunt_s6_modes.cfg
- **Counterexample**: 6 states, `spec/output/MC_hunt_s6_modes_bfs1.out` (breadth-first, depth 6, 34,163 states generated, 13,852 distinct)

### Trace Summary

1. States 2 and 3: records `o1` (`RF`) and `o2` (`RS`) are constructed. The lambda field `o2.Scale` holds `l1`.
2. State 4: a dynamic call `o2.Scale(...)` looks up its target first (`DynCallFind`) and keeps `l1` while it evaluates the argument.
3. State 5: the argument writes `o2.Scale = l2`.
4. State 6: the call runs the kept `l1`, which fails with `LambdaArity`. An interface-typed call would have run `l2`, so the type annotation changes the outcome (`annotDiff`).

### Root Cause

For a dynamic call, the compiler emits `EnsureDynamicMethodInstruction` before the instructions of the arguments (`TypeExtensions.cs:191`). That instruction finds the dispatcher pair at that point (`EnsureDynamicMethodInstruction.cpp:129-268`), and the call uses that pair (`CallCheckedInstanceMethod.cpp:290`). An interface call evaluates the arguments first; the IMT entry then reads the lambda field (`NomIMTUtils.cpp:264`) or the dictionary (`NomIMTUtils.cpp:276`) when it is called. The real traces `d11_argument_replaces_field_{base,trans}` print 40 for the `dyn` receiver and 1004 for the interface-typed one.

### Affected Code

- `sourcecode/TypeChecker/TypeExtensions.cs:191`: the dispatcher lookup is emitted before the arguments.
- `sourcecode/Runtime/Instructions/EnsureDynamicMethodInstruction.cpp:129-268`: lookup of the dispatcher pair.
- `sourcecode/Runtime/Instructions/CallCheckedInstanceMethod.cpp:290`: the call uses the pair found before the arguments.

### Recommendation

Emit `EnsureDynamicMethodInstruction` after the arguments, so that both kinds of calls read the field at the same time. Otherwise, document the evaluation order as part of the language.

---

## Bug 12: Code outside a record can write a variable captured by a record method

- **Scenario**: 2 (frozen fields, writes, captured variables); ledger row D-12
- **Severity**: High
- **Invariant violated**: CapturedVariablePrivate
- **Config**: MC_hunt_s2_frozen.cfg
- **Counterexample**: 3 states, `spec/output/MC_hunt_s2_frozen_bfs1_CapturedVariablePrivate.out` (breadth-first, depth 4)

### Trace Summary

1. State 2: record `o1` is constructed from `RC`. Its method captures the local variable `secret` (an `Int`), and its lambda field `Scale` holds `l1`.
2. State 3: code outside the record writes `o1.secret` by name. The write is accepted (`capTouched`).

### Root Cause

A captured variable becomes an ordinary field of the record. `CaptureField` passes `isReadOnly = true` (`StructTransformEnvironment.cs:341-346`), but the `TDStructField` constructor drops the argument (`TDStructField.cs:15-23`), so the bytecode always records 0. The runtime keeps the flag in `NomRecordField::readonly` (`NomField.cpp:250-254`), but the record's write function casts and writes every field without testing it (`NomRecord.cpp:310-324`). A write with another type ends with `Cast failed!`, and a write of the same type changes the method's result. The real traces `d12_captured_write_{base,trans}` and `d12_method_name_base` record the write.

### Affected Code

- `sourcecode/TypeChecker/TDStructField.cs:15-23`: the constructor ignores `isReadOnly`.
- `sourcecode/TypeChecker/StructTransformEnvironment.cs:341-346`: `CaptureField` passes `isReadOnly = true`.
- `sourcecode/Runtime/IR/NomField.cpp:250-254`: the flag is stored in `readonly`, which no write path reads.
- `sourcecode/Runtime/IR/Data/NomRecord.cpp:310-324`: the write function has no read-only check.

### Recommendation

Pass `isReadOnly` through in `TDStructField`, and reject writes to read-only fields in the record write function and in the field-write instruction. Reads from outside should be rejected as well if captured variables are meant to be private.

---

## Not Reproduced

Every cfg whose runs found no violation: the suite cfgs and the hunt
variants. "BFS level N reached" means that the breadth-first search had
explored all states fewer than N steps from the initial states when its 30
minutes ran out. A simulation checks every state of its random traces; the
traces are up to 60 steps long.

| Scenario | Config | States Explored | Result |
|------------|--------|-----------------|--------|
| 6 (base mode) | `MC_basemode.cfg` | BFS exhaustive: 1,430,874 generated, 524,377 distinct, depth 15 | No violation (exhaustive) |
| 1 | `MC_hunt_s1_dir_collect.cfg` | BFS exhaustive: 371,694 generated, 251,931 distinct, depth 32 | No violation (exhaustive) |
| 1 | `MC_hunt_s1_dir_dict.cfg` | BFS exhaustive: 1,032,468 generated, 733,356 distinct, depth 32 | No violation (exhaustive) |
| 1 | `MC_hunt_s1_dir_generic.cfg` | BFS exhaustive: 559,604 generated, 492,054 distinct, depth 34 | No violation (exhaustive) |
| 1 | `MC_hunt_s1_dir_oneslot.cfg` | BFS exhaustive: 1,347,457 generated, 1,102,091 distinct, depth 37 | No violation (exhaustive) |
| 1 | `MC_hunt_s1_dir_twoslots.cfg` | BFS exhaustive: 834,263 generated, 698,705 distinct, depth 31 | No violation (exhaustive) |
| 1 | `MC_hunt_s1_dir_warmup.cfg` | BFS exhaustive: 310,868 generated, 256,963 distinct, depth 32 | No violation (exhaustive) |
| 1 | `MC_hunt_s1_oneslot.cfg` | BFS 30 min: 22,987,822 generated, 5,770,275 distinct, BFS level 9 reached; simulation 30 min (depth 60): 12,186,259 states checked, 284,462 traces | No violation within the budget |
| 1 | `MC_hunt_s1_small.cfg` | BFS exhaustive: 1,595,142 generated, 618,064 distinct, depth 17 | No violation (exhaustive) |
| 1 | `MC_hunt_s1_transitions.cfg` | BFS 30 min: 3,014,717 generated, 809,555 distinct, BFS level 7 reached; simulation 30 min (depth 60): 1,466,735 states checked, 30,149 traces | No violation within the budget |
| 1 | `MC_hunt_s1_warmup.cfg` | BFS 30 min: 3,335,019 generated, 968,928 distinct, BFS level 8 reached; simulation 30 min (depth 60): 1,654,160 states checked, 36,384 traces | No violation within the budget |
| 1 | `MC_hunt_s1_warmup_generic.cfg` | BFS 30 min: 1,714,196 generated, 495,200 distinct, BFS level 7 reached; simulation 30 min (depth 60): 444,229 states checked, 5,098 traces | No violation within the budget |
| 2 | `MC_hunt_s2_dir_frozen.cfg` | BFS exhaustive: 1,430,749 generated, 331,773 distinct, depth 25 | No violation (exhaustive) |
| 2 | `MC_hunt_s2_dir_writes.cfg` | BFS 30 min: 2,065,073 generated, 438,477 distinct, BFS level 21 reached; simulation 30 min (depth 60): 1,160,024 states checked, 22,944 traces; exhausted in Phase 2 on the same files: 2,935,987 generated, 631,443 distinct, depth 25, 38 min 18 s | No violation (exhaustive in Phase 2) |
| 2 | `MC_hunt_s2_frozen_past.cfg` | BFS 30 min: 2,446,435 generated, 651,575 distinct, BFS level 7 reached; simulation 30 min (depth 60): 1,208,195 states checked, 21,562 traces | No violation within the budget |
| 2 | `MC_hunt_s2_writes.cfg` | BFS 30 min: 2,738,419 generated, 673,888 distinct, BFS level 8 reached; simulation 30 min (depth 60): 1,968,313 states checked, 41,483 traces | No violation within the budget |
| 3 | `MC_hunt_s3_casts_past.cfg` | BFS 30 min: 1,286,431 generated, 375,875 distinct, BFS level 8 reached; simulation 30 min (depth 60): 652,165 states checked, 13,463 traces | No violation within the budget |
| 3 | `MC_hunt_s3_dir_bodycast.cfg` | BFS exhaustive: 134,058 generated, 83,028 distinct, depth 27 | No violation (exhaustive) |
| 3 | `MC_hunt_s3_dir_hold.cfg` | BFS exhaustive: 406,390 generated, 276,591 distinct, depth 31 | No violation (exhaustive) |
| 3 | `MC_hunt_s3_dir_invoke.cfg` | BFS 30 min: 579,039 generated, 415,182 distinct, BFS level 20 reached; simulation 30 min (depth 60): 418,731 states checked, 10,964 traces; exhausted in Phase 2 on the same files: 673,474 generated, 472,757 distinct, depth 22, 28 min 04 s | No violation (exhaustive in Phase 2) |
| 3 | `MC_hunt_s3_dir_lists.cfg` | BFS exhaustive: 115,601 generated, 94,981 distinct, depth 22 | No violation (exhaustive) |
| 4 | `MC_hunt_s4_dir_record.cfg` | BFS exhaustive: 1,720,916 generated, 196,133 distinct, depth 16 | No violation (exhaustive) |
| 4 | `MC_hunt_s4_dir_round.cfg` | BFS exhaustive: 1,927,625 generated, 1,518,793 distinct, depth 20 | No violation (exhaustive) |
| 4 | `MC_hunt_s4_dir_types.cfg` | BFS exhaustive: 1,223,381 generated, 29,304 distinct, depth 6 | No violation (exhaustive) |
| 4 | `MC_hunt_s4_types_past.cfg` | BFS 30 min: 5,306,056 generated, 1,085,426 distinct, BFS level 7 reached; simulation 30 min (depth 60): 7,362,744 states checked, 29,716 traces | No violation within the budget |
| 5 | `MC_hunt_s5_dir_fields.cfg` | BFS exhaustive: 472,558 generated, 115,003 distinct, depth 31 | No violation (exhaustive) |
| 5 | `MC_hunt_s5_fields_past.cfg` | BFS 30 min: 1,282,149 generated, 366,878 distinct, BFS level 14 reached; simulation 30 min (depth 60): 705,925 states checked, 25,404 traces | No violation within the budget |
| 5 | `MC_hunt_s5_window.cfg` | BFS exhaustive: 1,296,734 generated, 322,996 distinct, depth 29 | No violation (exhaustive) |
| 6 | `MC_hunt_s6_dir_dyn.cfg` | BFS exhaustive: 802,424 generated, 247,356 distinct, depth 22 | No violation (exhaustive) |
| 6 | `MC_hunt_s6_modes_past.cfg` | BFS 30 min: 4,081,581 generated, 1,146,255 distinct, BFS level 10 reached; simulation 30 min (depth 60): 8,901,575 states checked, 167,304 traces | No violation within the budget |
| 2 | `hunt-variants/s2_frozen_v2.cfg` | BFS 30 min: 4,442,034 generated, 1,090,703 distinct, BFS level 8 reached; simulation 30 min (depth 60): 1,236,584 states checked, 20,191 traces | No violation within the budget |
| 3 | `hunt-variants/s3_casts_v2.cfg` | BFS 30 min: 5,281,311 generated, 1,610,771 distinct, BFS level 9 reached | No violation within the budget; its simulation found Bug 2 (NoCrash) |
| 3 | `hunt-variants/s3_casts_v3.cfg` | BFS 30 min: 1,748,452 generated, 506,109 distinct, BFS level 8 reached; simulation 30 min (depth 60): 514,930 states checked, 10,598 traces | No violation within the budget |
| 3 | `hunt-variants/s3_casts_v4.cfg` | simulation 30 min (depth 60): 551,868 states checked, 10,799 traces | No violation within the budget |
| 4 | `hunt-variants/s4_types_v6.cfg` | BFS 30 min: 10,775,105 generated, 3,463,870 distinct, BFS level 6 reached; simulation 30 min (depth 60): 6,134,974 states checked, 13,140 traces | No violation within the budget |
| 5 | `hunt-variants/s5_fields_v4.cfg` | BFS 30 min: 4,034,967 generated, 1,117,022 distinct, BFS level 10 reached; simulation 30 min (depth 60): 968,805 states checked, 12,426 traces | No violation within the budget |
| 6 | `hunt-variants/s6_modes_v3.cfg` | BFS 30 min: 7,290,135 generated, 1,920,244 distinct, BFS level 10 reached; simulation 30 min (depth 60): 3,641,547 states checked, 67,992 traces | No violation within the budget |

## Runs That Found the Bugs

Each violation was checked against the source and is Case C. The variants
continue the cfg named in their name. The trace modules that TLC wrote for
these counterexamples (`MC_TTrace_<time>.tla` and `.bin`, one pair per
violation) are in `spec/output/ttrace/`.

| Scenario | Config | Mode | Invariant violated | Counterexample | Bug |
|---|---|---|---|---|---|
| 2 | `MC_hunt_s2_frozen.cfg` | breadth-first | CapturedVariablePrivate | 3 states, `spec/output/MC_hunt_s2_frozen_bfs1_CapturedVariablePrivate.out` | Bug 12 |
| 3 | `MC_hunt_s3_casts.cfg` | breadth-first | TypedResultConforms | 7 states, `spec/output/MC_hunt_s3_casts_bfs1_TypedResultConforms.out` | Bug 1 |
| 4 | `MC_hunt_s4_types.cfg` | breadth-first | TypeEqIsStructural | 2 states, `spec/output/MC_hunt_s4_types_bfs1_TypeEqIsStructural.out` | Bug 4 |
| 5 | `MC_hunt_s5_fields.cfg` | breadth-first | FieldHasDeclaredType | 2 states, `spec/output/MC_hunt_s5_fields_bfs1_FieldHasDeclaredType.out` | Bug 7 |
| 6 | `MC_hunt_s6_modes.cfg` | breadth-first | AnnotationPreservesOutcome | 6 states, `spec/output/MC_hunt_s6_modes_bfs1.out` | Bug 11 |
| 3 | `hunt-variants/s3_casts_v2.cfg` | simulation | NoCrash | 17 states, `spec/output/MC_hunt_s3_casts_v2_sim_NoCrash.out` | Bug 2 |
| 4 | `hunt-variants/s4_types_v2.cfg` | breadth-first | TypeEqIsStructural | 3 states, `spec/output/MC_hunt_s4_types_v2_bfs.out` | Bug 5 |
| 4 | `hunt-variants/s4_types_v3.cfg` | breadth-first | CastIsDefined | 4 states, `spec/output/MC_hunt_s4_types_v3_bfs.out` | Bug 3 |
| 4 | `hunt-variants/s4_types_v4.cfg` | breadth-first | OneObjectPerType | 3 states, `spec/output/MC_hunt_s4_types_v4_bfs.out` | Bug 6 |
| 4 | `hunt-variants/s4_types_v5.cfg` | breadth-first | ClassGetsKnownTag | 2 states, `spec/output/MC_hunt_s4_types_v5_bfs.out` | Bug 4 |
| 5 | `hunt-variants/s5_fields_v2.cfg` | breadth-first | FieldHasDeclaredType | 5 states, `spec/output/MC_hunt_s5_fields_v2_bfs.out` | Bug 9 |
| 5 | `hunt-variants/s5_fields_v3.cfg` | breadth-first | NoReadBeforeWrite | 4 states, `spec/output/MC_hunt_s5_fields_v3_bfs.out` | Bug 8 |
| 5 | `hunt-variants/s5_window_v2.cfg` | breadth-first | TransEqualsBase | 12 states, `spec/output/MC_hunt_s5_window_v2_bfs.out` | Bug 8 |
| 6 | `hunt-variants/s6_modes_v2.cfg` | breadth-first | TransEqualsBase | 7 states, `spec/output/MC_hunt_s6_modes_v2_bfs.out` | Bug 10 |

## Hunt Variants

A hunt cfg that found a violation was explored further, as the workflow
asks: the defect found was added to the cfg's `Avoid` set, so that the
environment of `MC.tla` no longer triggers it, or its invariant was dropped,
with the other invariants kept. Each variant is a copy of a suite cfg with
only those changes, named in its first lines; `spec/hunt-variants/README.md`
lists them and the tools that built them. `s5_window_v2` instead adds
`TransEqualsBase` and `TypedResultConforms` to `MC_hunt_s5_window.cfg`, to see
whether the window of Bug 8 also makes the two modes differ: it does.

A run without a violation is not proof that none exists. Where the
breadth-first search did not finish, its result holds for the levels it
completed, and the simulation samples deeper states only. An example:
`s5_fields_v4` drops the invariants of Bugs 7 and 8 but keeps the others, and
its simulation did not reach the states in which Bug 8 makes the modes
differ, although that defect is open there. The smaller
`MC_hunt_s5_window.cfg` was used for that (`s5_window_v2`).

## Spec Changes During Hunting

None. `base.tla`, `MC.tla`, `Trace.tla` and the suite cfgs are the files that
converged in Round 1; the variants are new files in `spec/hunt-variants/`.

## Remaining Checks

None. Every suite cfg and every variant has its breadth-first run and, where
that run did not exhaust the state space, its simulation.
