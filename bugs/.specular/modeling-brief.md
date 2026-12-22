# Modeling Brief: the MonNom runtime (`nom`)

| | |
|---|---|
| Target | `/data/workspace/monnom/sourcecode/Runtime`, branch `sync`, commit `fd223bca` (2026-12-17). The working tree has uncommitted edits in two documentation files only |
| Category | **Category B (Concurrent / Lock-Free / Runtime)** |
| Reference algorithm | None given and none found. The runtime's own base mode is the reference for `--trans` |
| Companion files | [`defect-ledger.json`](defect-ledger.json): § 6.2 as JSON. [`analysis-report.md`](analysis-report.md): audit trail, excluded candidates, one short program per reproduced defect |

Paths are relative to `sourcecode/Runtime/`. `../TypeChecker/` is `sourcecode/TypeChecker/`, part of the compiler `nomc`. "Both modes" means without flags and with `--trans`.

---

## 1. System Overview

- **System**: `nom`, the runtime of the gradually typed language MonNom. It reads bytecode, generates LLVM IR, compiles it with the ORC JIT of LLVM 12 and runs it. C++17, 42,116 lines without the bundled pugixml. The protocol of this brief is in 29 files with 12,865 lines (§ 7).
- **Category**: Category B, because the target is a language runtime whose state is object headers updated with CAS, shared immutable descriptors, compiled entries and lazily built tables. It has no messages, nodes or disks.
- **What it implements**: calls on untyped objects (records and lambdas) through interface types with *monotonic* semantics. Once a value has been used at an interface type it keeps that type. Calls use interface method tables (IMTs) and call-tags. With `--trans` the runtime also compiles IMT entries while the program runs, and each object moves to a table that holds them.
- **Architectural choices to keep in the model**:
  - Argument 0 of a call is the *call-tag*. It says which convention the caller used, and it is also the function to call when the receiver does not handle the tag itself.
  - Objects of one record literal share descriptors, entries and one transition graph. The transition itself is per object.
  - A compiled entry trusts what an earlier step checked: the arity, the kind of the target, that a lambda field holds a lambda, and that it can no longer change.
  - The result of an untyped method is checked after the call, with the types that the receiver has been cast to at that moment.
- **Concurrency model**: one mutator thread runs the program, the JIT compiler and the transition bridge (`Runtime/IMT/CLAUDE.md`, "Invariants", "Threads"). Boehm GC stops that thread and marks with parallel threads (`Runtime.cpp:190-193`). The background compiler for entries exists, but its calls are commented out (`Runtime/IMT/NomVMIMTInterface.cpp:122, 168, 179-190`). So the interleavings that matter are not thread schedules. They are the orders in which *nested* steps of one thread touch the same shared state: an argument, a method body or a late initializer can call, cast, write or move the object whose call is still running.

### 1.1 State of the protocol

| State | Where | Life cycle |
|---|---|---|
| Descriptor pointer of an object | First header word. Read by `RuntimeData/Headers/RefValueHeader.cpp:51-69`, written by the constructor (`RuntimeData/Headers/RecordHeader.cpp:186-211`) and by `MoveToNextDescriptor` (`Runtime/IMT/NomVMIMTInterface.cpp:96`) | Changes at every transition of the object |
| Descriptor | `RuntimeData/VTables/RTRecord.cpp:17-30`, `RTVTable.h:10-19`: the IMT (13 slots, `--imtsize`), the dispatch lists, the pointer to the record structure. Copies are made in `NomVMIMTInterface.cpp:79-95` | Never changes once published, never freed |
| Slot of an interface method | `IR/Callables/NomMethod.cpp:35-38`: hash of the interface's name plus 4177 times the method's offset, modulo the IMT size | Constant. Several methods can share a slot |
| Transition graph of a record structure | `Runtime/IMT/NomIMTransition.h`, `.cpp:77-172`: one node per compiled entry and slot (its entry, its call-tags, its edges) and a map (descriptor, slot, entry) → descriptor | Only grows, never freed |
| Start descriptor of a record structure | `IR/Data/NomRecord.h:23` | Null, then the structure's own descriptor, then only advances for entries of record methods (`NomVMIMTInterface.cpp:97-105`) |
| Recorded target of (record structure, call-tag) | `Runtime/IMT/NomIMTUtils.cpp:56-130` | Written at the first miss of the pair, read whenever an entry with that tag is built |
| Cast data of an object | `RuntimeData/Headers/StructuralValueHeader.cpp:28-59, 167-173`: one word that holds null, one interface type, or a list of types (low bit 1, newest first) | Only grows |
| Declared field and its written tag | `RecordHeader.cpp:97-116, 206-209` | The value can change until the tag is set. The tag goes from 0 to 1 once |
| Dictionary field and its frozen mark | `RuntimeData/Headers/RTDictionary/RTDictionary.cpp:71-92`: the mark is an entry under the same key with the top bit set | Same as for declared fields. The dictionary itself is created by the first write |
| Run-time types | `Runtime/NomTypeRegistry.cpp:126-185`, `IR/Data/NomInterface.cpp:784-806` | One table per generic interface, filled when generic code needs a type that no source text names |

### 1.2 Baseline operations

These are the steps to model, also where no defect is suspected. "Error" means: print a message and end the process.

**Construct** (`RecordHeader.cpp:160-220`). Allocate, store the field values without a cast (`:180-184`), take the start descriptor or, if it is null, the structure's own descriptor (`:186-200`), set the dictionary to null (`:202`) and the written tags to 0 (`:206-209`), then write type arguments, descriptor pointer and raw-invoke pointer (`:210-211`). No MonNom code runs in between, so this is one step. Field initializers run before it, in the caller. The exception is an initializer that refers to the record, and every initializer after such a one: the field first holds a `null` placeholder, and the initializer runs after the construction and writes the field with a cast (`../TypeChecker/CodeTransformer.cs:835-840, 959-969`).

**Cast to an interface type** (`StructuralValueHeader.cpp:196-397`).
1. The cast data is this very type: done (`:224-227`).
2. The cast data is null: check the kind of the value. A lambda is only accepted by a functional interface or one without methods, and a record needs a `this` method when the interface has one (`:239-282`). Then write the type with a CAS (`:318-334`).
3. The cast data is a type or a list: done if one of the types is a subtype of the new one (`:355-390`). Otherwise do the check of step 2 and add the type (`:314-316`, `:28-59`).

Whether a record has the interface's *named* methods is not checked here. A missing method is an error at the call.

**Typed interface call on a record** (`Instructions/CallCheckedInstanceMethod.cpp:217-311`).
1. Evaluate the arguments. This can run any other operation.
2. Load the descriptor pointer, then the slot's entry (`CallCheckedInstanceMethod.cpp:290-291`, `RefValueHeader.cpp:671-674`). Both are plain loads with `--trans`.
3. Call the entry with the method's *interface call-tag* (ICT) and unpacked arguments (`CallCheckedInstanceMethod.cpp:261-263, 293-298`).
4. The structure's default entry has no branch and tail-calls the tag (`IR/Data/NomRecord.cpp:527-532`). A compiled entry compares the tag with its own tags, newest first (`NomIMTUtils.cpp:376-382`), and tail-calls the tag if none matches (`:385-392`).
5. ICT (`IR/CallTags/NomInterfaceCallTag.cpp:68-260`): pack the arguments, call the *record call-tag* (RCT) of the name and arity, cast the result, return it.
6. RCT (`IR/CallTags/NomRecordCallTag.cpp:74-190`): look the name up on the receiver (next paragraph), with `--trans` call the bridge, then tail-call the target with the lambda call-tag of the arity.
7. The target compares the lambda call-tag with its own arity (error if it differs), casts each argument to its parameter type, and runs (`NomRecord.cpp:583-725`; for a lambda `IR/Data/NomLambda.cpp:403-465`).

The call site never casts the result (`CallCheckedInstanceMethod.cpp:293-311`). The ICT or the compiled entry does.

**Lookup** (`RuntimeData/VTables/RTVTable.cpp:167-466`). In this order: a record method with the name (`:242-258`), a declared field with the name that is stored as a reference (`:432-455`), the dictionary field (`:314-343`). A field's value must be a reference to something that can be invoked (`:260-312`), otherwise error. When the lookup comes from the RCT it **freezes** the field (`:335-337`, `:447-449`). No other step freezes a field.

**Compiled entry, matching tag** (`NomIMTUtils.cpp:134-404`). For a record method: cast the arguments and call the method directly (`:134-188`). For a lambda field: read the field now and call its lambda with the lambda call-tag, without checking or freezing the field (`:190-278`). Then cast the result in one of four ways (`Runtime/IMT/NomIMTResultCast.cpp`):

| Result cast of an entry | When | Lines |
|---|---|---|
| none | the method declares a subtype of the interface's return type, or that type needs no cast | `NomIMTResultCast.cpp:110-114, 314-319` |
| closed | the interface's return type has no type variables | `NomIMTResultCast.cpp:299-313` |
| specialised | it has type variables, and the receiver for which the entry was compiled had one cast type with static arguments. A guard compares the cast data of the present receiver after the call | `NomIMTResultCast.cpp:69-101, 254-290, 320-362` |
| generic | everything else, and a failed guard: the ICT's own cast function | `NomIMTResultCast.cpp:364-382` |

**The ICT's result cast** (`NomInterfaceCallTag.cpp:300-500`). It reads the receiver's cast data after the body has run. One type of the same interface: cast the result to the return type with that type's arguments (`:350-374`). One type of another interface: call that interface's check function, which compares the call-tag with the interface's methods (`:376-438`). A list: call the check function of every type (`:441-496`).

**Bridge, only with `--trans`** (`NomVMIMTInterface.cpp:108-215`).
1. Read the receiver's slot and find the node of that entry (`:127-141`). An unknown entry is a C++ exception (`NomIMTransition.cpp:77-99`).
2. The node already has the tag: return (`NomVMIMTInterface.cpp:144-154`; the notes say this never happens).
3. The node has an edge for the tag: take its entry (`NomVMIMTInterface.cpp:155-167`).
4. Otherwise record the target and compare the arities (`NomIMTUtils.cpp:68-116`), compile an entry with the node's tags plus the new one, add a node, and add edges between it and every node of the slot that has exactly one tag more or less (`NomVMIMTInterface.cpp:174-204`, `NomIMTransition.cpp:101-156`).
5. Move the receiver (`NomVMIMTInterface.cpp:76-106`): find or make the descriptor for (current descriptor, slot, entry), write the header word, set the start descriptor if it is null, and advance it if the receiver was on it and the target is a record method.

The call that triggered the bridge still runs the target that the lookup found in step 6 of the call.

**Dynamic call** (`Instructions/EnsureDynamicMethodInstruction.cpp:129-268`, `CallDispatchBestMethod.cpp:36-112`). The same lookup runs *before* the arguments are evaluated (`../TypeChecker/TypeExtensions.cs:191`) and freezes nothing. The pair {function, receiver} is kept and called with the lambda call-tag after the arguments. The result is `dyn` and is not cast.

**Invoke** (`o(x)`, the method without a name). On a `dyn` value: call the raw-invoke pointer with the lambda call-tag. On a typed value: call it with the interface call-tag (`CallCheckedInstanceMethod.cpp:157-216`). The body does not know that tag and calls it back, the ICT packs the arguments and calls the body with the lambda call-tag (`NomInterfaceCallTag.cpp:155-175`, `NomRecord.cpp:621-653`), and the ICT casts the result.

**Write a field**. From a method of the record: cast, test the written tag, store (`IR/NomField.cpp:270-297`). By name through `dyn`: a declared field is cast, tested and stored in the same way, the name of a record method is an error, and any other name goes to the dictionary after a test of its frozen mark (`NomRecord.cpp:269-371`).

**Class objects** have complete IMTs that are never replaced (`IR/Data/NomClass.cpp:969-1114`). A slot with a single method skips the comparison of the tag, so a class object must only receive tags that its class implements.

### 1.3 The two modes

In base mode the bridge is never called, so every interface call on a record takes the long way through ICT, RCT and lookup. `--trans` adds the bridge and the compiled entries. Both modes must give the same output: `run-function.sh --compare` checks this for the function tests, and `Runtime/IMT/CLAUDE.md:92` claims it for the arity error. This analysis found five cases in which they differ (Scenario 6).

### 1.4 Where the target-specific guidance is covered

| Guidance (`.claude/CLAUDE.md`) | Covered by |
|---|---|
| Call-tags: ICT, RCT, lambda call-tag; class objects with complete IMTs; default entries of records | § 1.2, Scenario 6, D-1, D-10, D-11 |
| Monotonic casts: a value keeps the types it was used at | § 1.2, Scenario 3, D-1, D-2 |
| IMT transitions: graph, nodes, synchronous compilation, one entry per (node, tag) | § 1.2, Scenario 1, MC-1 to MC-5 |
| Shared descriptors that never change, `StartDescriptor` gains entries of record methods only | Scenario 1, MC-1, MC-2, MC-5 |
| Freezing of a field that was called through an interface | Scenario 2, MC-1, MC-6, MC-7, D-12 |
| Stack arrays with `CreateEntryAlloca`, `NOMCC`, invariant loads, packing, `noinline` error calls | Not modeled (§ 3.2). Checked by reading and runs: D-13 to D-19, D-43, D-53, D-64 |
| Boehm GC, memory that lives for the whole process | § 3.3, D-55, D-61, D-62 |
| Built-in classes in `Library/`, reader and loader in `Parse/`, options in `Runtime/Config/`, statistics | Not modeled (§ 3.2). D-24 to D-33, D-41 to D-52 |
| Test rules: never run the benchmark scripts in place, never change `gtp-benchmarks` | Kept. All runs were in a scratch folder |

---

## 2. Scenarios

### Scenario 1: Per-object transitions over shared descriptors

**Mechanism**: objects of one record structure share descriptors, graph nodes and compiled entries, but each object moves on its own. An entry is right for an object only if the object reached it on a path that established what the entry assumes.

**Evidence**:
- Historical:
  - `47f9db09` (2026-11-01): the bridge wrote a new entry into the descriptor that all objects of the structure shared. Since then each state has its own copy.
  - `c149e52f` (2026-11-02): added the start descriptor, and moved the building of an entry's IR from the worker thread to the main thread, because a worker that allocates from the collector's heap had to be registered with it. `65f9ee78` (2026-11-22) then switched the worker off.
  - `8b341e6e` (2026-11-11): entries for lambda fields were added and kept out of the start descriptor.
  - `35fba780` (2026-10-12): new nodes were appended to a copy of the slot's list and so were lost, and a known transition returned the address of the node instead of its entry. The two mistakes came from `70603d03` and `e3b6f7bc`.
  - `c31ca4e8` (2026-10-20): with `--trans` the slot is read with a plain load, because an invariant load lets a loop keep calling an old entry. `ac57559e` (2026-11-22): only the interface call reads the descriptor pointer that way, all other reads are invariant.
- Code analysis:
  - A lambda entry neither checks nor freezes the field (`Runtime/IMT/NomIMTUtils.cpp:190-278`). Only the conditions in `MoveToNextDescriptor` keep new objects away from it (`Runtime/IMT/NomVMIMTInterface.cpp:97-105`).
  - The extra edges (`Runtime/IMT/NomIMTransition.cpp:126-156`) lead an object to nodes that another object compiled in another order.
  - `GetIMTNode` throws when the slot's entry is not a node of the graph (`NomIMTransition.cpp:77-99`).
  - All reads of a descriptor except the one of the interface call may use an earlier descriptor of the object (`RuntimeData/Headers/RefValueHeader.cpp:51-57`). This is harmless only because copies differ in nothing but IMT slots.
  - The target of a tag is recorded once per structure (`NomIMTUtils.cpp:104-130`), while a dictionary field exists per object.
  - Reading found no state that breaks these rules. The argument for it is informal and spread over four files ("Who owns what" in `Runtime/IMT/CLAUDE.md`), and the three function tests cover a few orders only. This Scenario is the check.

**Affected code paths**: `CPP_NOM_GetIMTTransition`, `MoveToNextDescriptor`, `NomIMTGraph::GetIMTNode`, `FindDiffCallTag`, `GenerateTransitionRelation`, `FindDescriptor`, `AddDescriptor`, `BuildIMTEntryModule`, `RecordHeader::GenerateConstructorCode`.

**Suggested modeling approach**:
- Variables: `slots[d]` (descriptor → slot → node), `desc[o]`, `nodes` (slot → set of tag sets with an identity), `edges`, `descMap[<<d, slot, n>>]`, `start[r]`, `target[<<r, tag>>]`.
- Actions: `EntryCall` (a tag of the node matches), `FallbackCall` (no match: lookup, freeze, bridge, start of the target). The bridge is an operator with the cases *known edge* and *miss*. Keep the *hit* case as an assertion.
- Granularity: the bridge runs to its end without MonNom code in between, so one action from the load of the slot to the start of the body is faithful. The arguments before it, the body and the result cast after it are separate steps. Give nodes an identity (compile counter), not only a tag set: two nodes with equal tags would be a finding about double compilation.

**Priority**: High
**Rationale**: the central mechanism of `--trans`, changed in eleven commits between 2026-10-02 and 2026-11-22, with a small finite state and an argument that depends on the order of steps of several objects. A model checker covers those orders, tests cover a few.

### Scenario 2: Frozen fields, the writes that must respect them, and the entries that rely on them

**Mechanism**: a field that holds a lambda may change until its object is called through an interface method of that name. From then on it must keep its value. One step sets the mark, every write path tests it on its own, and compiled entries read the field without testing anything.

**Evidence**:
- Historical:
  - `c69b1b75` (2026-10-22) gave the written tags their present meaning: a call through an interface sets the tag, and every write tests it (before, a write set it). It also added the frozen marks for dictionary fields.
  - `360d9a45` (2026-10-21): a write by name could put a dictionary field behind the name of a record method.
  - `1c79d3f8` (2026-10-21): the lookup used a field's value as an object without testing for null and packed numbers, and refused every field that had been written.
  - `466fef8d` (2026-12-02) removed the test for a lambda from the entries, because the path to them already has it.
- Code analysis:
  - Freezing: `RuntimeData/VTables/RTVTable.cpp:335-337` (dictionary), `:447-449` (declared field).
  - Tests at the writes: `IR/NomField.cpp:270-297`, `IR/Data/NomRecord.cpp:342-347`, `RTDictionary.cpp:71-92`.
  - **D-12**: a local variable that a record method captures becomes an ordinary field of the record. Any code that knows the name can read it, write it, or make the method fail. The compiler passes `isReadOnly = true` for such a field (`../TypeChecker/StructTransformEnvironment.cs:341-346`), and the constructor of `TDStructField` drops it (`TDStructField.cs:15-23`).

**Affected code paths**: `RTVTable::GenerateFindDynamicDispatcherPair`, `NomRecordField::GenerateWrite`, the record's field-write function, `RT_NOM_DictionaryFreeze`, `RT_NOM_DictionaryIsFrozen`, `GenerateFieldLambdaCall`, `GenerateDictLambdaCall`.

**Suggested modeling approach**:
- Variables: `field[o][f]` (value), `frozen[o][f]`, `dict[o]` (null or a function), `captured[r]` (the fields that are captured variables).
- Actions: one `Write(o, f, v, route)` with `route ∈ {this, byName}`. `Lookup` sets `frozen` only when the caller is the RCT.
- Granularity: test and store of a write are one step, because the cast before them runs no MonNom code. A write must be possible inside an argument, inside the called lambda and inside a late initializer.

**Priority**: High
**Rationale**: the correctness of every lambda entry rests on it, and one part (captured variables) is already broken.

### Scenario 3: Cast data and the result casts that read it

**Mechanism**: the cast data of an object says which interface types it must honour. Every typed result of a record or lambda is checked by reading that word after the call. If the word is null, a list, or a type that says nothing about the called method, the check is skipped or reads through a null pointer.

**Evidence**:
- Historical:
  - `155e0614` (2026-10-20): with `--trans` the ICT no longer cast results that are references.
  - `8214e890` (2026-10-31): invokes of typed lambdas had lost their cast that way, so it was put back.
  - `e47a9eea` (2026-11-02): moved the cast into the entries and added the one for primitive results.
  - `9a0fa38f` (2026-10-29): a second cast to an unrelated interface was not implemented.
  - `65918e56` (2021-09-18): introduced D-1.
- Code analysis:
  - **D-1**: the check function of an interface is built from its method table, and with lambda optimization the method without a name is not in that table (`IR/Data/NomInterface.cpp:76-83, 665-771`). So the mismatch path and the list path of the ICT (`IR/CallTags/NomInterfaceCallTag.cpp:376-438, 441-496`) return the result of a `this` method unchecked.
  - **D-2**: a value that came out of D-1 has an interface type but no cast data. The next result cast that reads the word goes through address 0 (`NomInterfaceCallTag.cpp:305-341`).
  - The four result casts of an entry use the cast data differently. The guard of the specialised one reads it after the call (`Runtime/IMT/NomIMTResultCast.cpp:254-290`), so the body can have changed it.

**Affected code paths**: `GenerateMonotonicStructuralCast`, `RT_NOM_AddStructuralCastType`, `NomInterfaceCallTag::GenerateResultCast`, `NomInterface::GetCheckReturnTypeFunction` (`NOM_RT_CRT_*`), `GenerateBranchResultCast`, `ReadReceiverTypeArgs`.

**Suggested modeling approach**:
- Variables: `castData[o]` as a sequence of types (empty = null), `castKind[n][tag]` and `specArgs[n]` for the node's result cast, `lastResult` with the value and the promised type.
- Actions: `Impose(o, T)` with its three outcomes, `ReturnAndCast` as its own step after the body, with the branches for null, one type of the same interface, one of another, a list. Model the check function as an operator over the interface's *table* methods, so that the missing unnamed method shows up.
- Granularity: the CAS loop can be one step (one mutator thread). The body and the result cast must be two steps.

**Priority**: High
**Rationale**: breaks type soundness in both modes, with short programs. The question which shapes of cast data let a result through is a small finite search.

### Scenario 4: Identity of run-time types

**Mechanism**: the runtime treats "same type object" as "same type". That needs one object per type, and it needs both sides to mean the same type variables. Types that generic code builds at run time break both conditions.

**Evidence**:
- Historical: eight fixes in December 2026 for a type variable that was read in the wrong context: `c8bfab2e` (arguments compared wrongly in casts), `145d545b`, `fd9eca6f` (records and lambdas in generic code), `2daef596`, `a753995f` (static calls), `43b95f8b`, `b6ad12bc`, `f83269b1` (generic interfaces and methods). `74414dd3` and `ab583c94` (October 2026) fixed earlier cases.
- Code analysis:
  - **D-4**: `RT_NOM_TypeEQ` returns true for pointer-equal types before it looks at the two substitution stacks (`Runtime/Typing/RTTypeEq.cpp:89-93`). The subtype test has the missing condition (`RTSubtyping.cpp:65-69`).
  - **D-5**: the inline test accepts every argument when the target's argument is `dyn` (`RTTypeEq.cpp:350-353`), also for class types, whose fields then lie about their types.
  - **D-6**: the key of a run-time type holds a pointer to the caller's stack array, so equality compares an array with itself and only the hash decides (`IR/Data/NomInterface.cpp:784-805`, `NomInterface.h:20-38`).
  - **D-3**: a type made at run time has no cast function, and a cast to a type variable that stands for it calls address 0 (`RTCast.cpp:545-555`).

**Affected code paths**: `RT_NOM_TypeEQ`, `CreateInlineTypeEqCheck`, `RT_NOM_GetUniqueInstantiation`, `RT_NOM_EnsureUniquedType`, `RTCast::GenerateMonotonicCast` with a run-time type.

**Suggested modeling approach**:
- Variables: `rtTypes` (type object → interface and arguments), `rtKeys` (table entry → *address* of the argument array and hash), `frameArgs` (address → the arguments that stand there now).
- Actions: `Instantiate(iface, args, depth)` with the address given by the depth, and the cast operators `TypeEqPtr` (as implemented) and `TypeEqStruct` (by structure) over finite types with variables and an environment.
- Granularity: one step per instantiation. Keep this as a small module whose operators the casts of Scenario 3 use, with types `C<X>`, `J<T>` for `X ∈ {Int, String, dyn}` and one nested type.

**Priority**: Medium
**Rationale**: four reproduced defects, three of them unsound. The mechanism is local and almost sequential, so the model's value is in finding all the combinations, not in interleavings.

### Scenario 5: Declared field types and the construction window

**Mechanism**: a field is read as its declared type without a check. Two ways of filling a record or an object do not establish that type: values that are passed without a cast, and methods that run before every field has its value.

**Evidence**:
- Historical:
  - `641c0a38` (2026-10-31) added a cast of initial values, for interface-typed fields only. The other values have never been cast, since the first version (`5e995b06`): D-7.
  - `a33ec7b3` (2026-10-30) moved the initializers out of the constructor and introduced the placeholders and late writes of D-8. `227b6fcb` (2026-12-03) lets more initializers refer to their record: a lambda field can capture it.
  - `3c9fab6d` (2026-10-29) fixed the allocation size of records with declared fields.
- Code analysis:
  - **D-7**: the constructor stores the passed values as they are (`RuntimeData/Headers/RecordHeader.cpp:180-184`), and the compiler casts only for interface types (`../TypeChecker/CodeTransformer.cs:844-860`).
  - **D-8**: placeholders are visible to any method that runs before the late write (`CodeTransformer.cs:835-840, 959-969`).
  - **D-9**: a class constructor may call a method on `this` before all fields are set. The compiler does not check the order.

**Affected code paths**: `RecordHeader::GenerateConstructorCode`, the compiler's record literals and class constructors, all typed field reads (`IR/NomField.cpp:264-269`).

**Suggested modeling approach**:
- Variables: `field[o][f]` with the extra values `Uninit` and wrongly typed ones, `pendingInit[o]` (the sequence of late initializers still to run), `declType[r][f]`.
- Actions: `Construct` with any passed value, `LateInit` (one step per field, and its expression may call the object), `ReadField` that records whether the value fits `declType`.
- Granularity: the construction is one step. Each late initializer is at least two steps (evaluate, write).

**Priority**: High
**Rationale**: unsound in both modes, reachable from ordinary partly typed programs, and the two modes react differently to the wrong values.

### Scenario 6: One call protocol, many callers and receivers, two modes

**Mechanism**: the steps of a call (find the target, check the arity, check or freeze a field, cast arguments, cast the result) are written separately for each combination of caller and receiver: interface call, dynamic call, typed invoke, default entry, compiled entry, dispatcher, lambda body, class entry. Combinations that should agree differ in order, in checks or in how they fail.

**Evidence**:
- Historical:
  - `9b2e6e2c` (2026-12-06): a lambda body took the lambda call-tag of another arity for a function and called it.
  - `e5b16fcd` (2026-12-17): a lambda with typed parameters accepted any argument.
  - `375f8d17`, `ccb4f565` (2026-10): the ICT and other receivers read arguments at wrong positions.
  - `fa63ff85` (2026-10-29): a record with a `this` method could not be invoked.
  - `7d4f1fdd` (2026-10-27): lambdas took primitive arguments in the wrong representation.
- Code analysis, differences between the modes:

| Case | Base mode | `--trans` | Row |
|---|---|---|---|
| Method called with another arity than it has | message on stdout, exit 1 | message on stderr, exit 134 | D-10 |
| Result cast of a receiver without cast data, closed return type | exit 139 | an entry made by another record prints the right result | D-2 |
| A `String` field that holds an `Int` is returned by a method declared `String` | `Cast failed!` | the `Int` passes as a `String`, exit 139 | D-7 |
| The same for a placeholder that is still `null` | `Cast failed!` | `null` passes as a `String` | D-8 |
| A result of type `IComparable<T>` with `T` = `Int` | a correct value is rejected | accepted | D-14 |

- Code analysis, differences between callers:
  - **D-11**: a dynamic call finds its target before it evaluates the arguments (`Instructions/EnsureDynamicMethodInstruction.cpp:129-268`), an interface call after it (`CallCheckedInstanceMethod.cpp:290`). When an argument replaces the called field, a type annotation changes the result.
  - A dynamic call does not freeze the field it calls, an interface call does (§ 1.2). This is intended, but it makes later writes succeed or fail depending on a type annotation.

**Affected code paths**: all functions of § 1.2, above all `NomIMTUtils::SetCallTagTarget`, `BuildIMTEntryModule`, `GenerateBranchResultCast`, `ClosedResultCastType`, `EnsureDynamicMethodInstruction::Compile`.

**Suggested modeling approach**:
- Variables: `mode ∈ {base, trans}`, `outcome` of each call step (value, error, or crash), `stack` of frames with a program counter.
- Actions: in `--trans`, compute for every call step what base mode would do *from the same state*, as an operator, and compare. This avoids a product of two runs: if every step agrees, the runs agree.
- Granularity: split the dynamic call into find, evaluate arguments, call. Split the interface call into evaluate arguments, find and call.

**Priority**: High
**Rationale**: the tests of the project require equal output in both modes, five differences are known, and the list of combinations is finite.

---

## 3. Modeling Recommendations

### 3.1 Model

One connected specification is recommended, with `--trans` and base mode selected by a constant, and the type identity of Scenario 4 as a module of operators that the casts use.

| What | Why | How |
|---|---|---|
| Record structures, objects, construction with the start descriptor | Baseline; Scenarios 1 and 5 | `Construct(r, values)` as one action. Objects are created at any time, also after entries exist |
| Interface calls on records: default entry, ICT, RCT, lookup, target | Baseline for everything else | One action per call from the load of the slot to the start of the body. Keep the tag as data, so that a wrong comparison is visible |
| Compiled entries, graph, shared descriptors | Scenario 1 | As § 1.2 "Bridge". Nodes and descriptors with identities and a small bound |
| Freezing and all writes | Scenario 2 | One `Write` action with a route. Freeze only in the RCT's lookup |
| Dictionary fields | They exist per object while targets are recorded per structure | A second record structure without the declared field, whose objects may or may not have the dictionary field |
| Cast data and casts to interfaces | Scenario 3 | A sequence of types per object. `Impose` follows the three cases of § 1.2 |
| Result casts: ICT and the four kinds in entries | Scenarios 3 and 6 | A separate step after the body. The kind is fixed when the entry is made |
| Invoke of a `this` method with the double entry of the body | D-1, D-2 live here | Interface call-tag → body → ICT → body with the lambda call-tag → result cast |
| Dynamic calls | Scenario 6 | Three actions: find, evaluate, call |
| Nested calls | All interactions need them | A stack of frames, depth 2 or 3. While the top frame is at *arguments* or *body*, any program action may happen: construct, cast, write, call |
| Late initializers | Scenario 5 | `pendingInit[o]`, run after `Construct`, interleaved with calls on `o` |
| Class receivers | Baseline contract of § 1.2 | One action with a fixed target, plus the check that the class implements the tag |
| Warm-up rounds | The only way in which state outlives a run | `NewRound`: drop all objects, keep graph, descriptors, start descriptors and targets |

**How the parts interact, including errors and cleanup**:
- Order inside one interface call: arguments, load of descriptor and slot, lookup, freeze, bridge (may compile and move the receiver), body, result cast. The result cast belongs to the old path (ICT) for the call that installed an entry, and to the entry for all later calls.
- A nested call on the same object during the arguments moves the object before the outer call loads the slot. A nested call during the body moves it after the outer call has chosen its target. Both are legal and must give the same results as base mode.
- An error has no recovery: the process prints a message and ends. The model needs one terminal state that records the kind of the error. Nothing must be undone, but a step that can fail must not have made a wrong result visible before.
- A C++ exception in the bridge or a call through a null pointer is not an error of the program. Model them as a separate terminal state `Crash`, which no program may reach.
- Cleanup is the garbage collector. It frees objects, cast lists and dictionaries that are unreachable. It never frees or moves descriptors, nodes, entries or run-time types.

**Suggested bounds**: 2 record structures, 3 objects (one created late), 2 slots or 1 (as with `--imtsize 1`), 4 call-tags of which two share a slot, 3 interfaces of which one extends another, values `{Int, String, Null, Uninit, lambda 1, lambda 2}`, stack depth 2. Check base-mode invariants first, then `--trans`.

### 3.2 Do Not Model

| What | Why |
|---|---|
| LLVM code generation, optimization, metadata, verification, calling conventions and JIT memory, also under the options that change the generated code (D-41 to D-44, D-51, D-53, D-58, D-63, D-64, D-67) | Below the level of the protocol. A run or the LLVM verifier shows these directly, and a model would only restate them |
| Packed and boxed numbers and the conversions between representations (D-13 to D-19, D-23, D-56, D-57) | In the model a value has the right type or not. Each of these defects is in the code of one conversion or type test and has a short program |
| Operators and built-in classes: `Int`, `Float`, `String`, `ArrayList`, ranges, `ERROR` (D-24 to D-34) | Sequential library code |
| Reads of missing fields, fields of built-in objects, texts of messages (D-20, D-21, D-39, D-40) | Each is one branch of one function. Treat a missing field as an error in the model |
| Rules about the declarations of a program: symbol names, two instantiations of one interface, `private`, `readonly`, bounds (D-22, D-35 to D-38) | They depend on the program text, not on the order of steps. The model gets programs that keep these rules |
| Reader, loader, options, statistics (D-45 to D-50, D-52, D-54) | No influence on the call protocol |
| Corner cases of type code and memory (D-55, D-59 to D-62) | No program was found in which they do harm. Code review decides |
| Class inheritance, nullable types, `--dolambdasigchecks` (D-65, D-66, D-68) | Not supported for now, by decision of the project |
| The disabled background compiler (`Runtime/IMT/NomIMTAsyncCompiler.cpp`) | No call reaches it (`NomVMIMTInterface.cpp:122, 168, 179-190`), and `--sync` has no effect. If it returns, Scenario 1 needs a *pending* case per slot |
| Memory ordering of the header words | One mutator thread. The collector stops it and scans all words of an object |
| How arguments are laid out in slots and stack arrays | Treat the arguments as a tuple. All receivers use the same test (`j < N` or `N + 1 == paramCount`), and runs with 3 and 4 arguments agree for all kinds of calls |
| Time and code placement | Not a property of correctness |

### 3.3 Fault Model

| Fault | Effect in this system | Relevant to |
|-------|-----------------------|-------------|
| Nested operation while an argument is evaluated | Calls, casts, writes and moves can hit the receiver of the outer call. An interface call has not loaded its slot yet (`Instructions/CallCheckedInstanceMethod.cpp:290`). A dynamic call has already found its target (`../TypeChecker/TypeExtensions.cs:191`) | Scenarios 1, 2, 6, baseline |
| Nested operation inside the called body | The receiver can be moved, cast to more types, or have other fields frozen before the outer call casts its result (`IR/CallTags/NomInterfaceCallTag.cpp:224-241`, `Runtime/IMT/NomIMTResultCast.cpp:254-290`) | Scenarios 1, 3, baseline |
| Compilation in the middle of a call | On a miss the bridge compiles an entry and moves the receiver after the lookup and before the body (`IR/CallTags/NomRecordCallTag.cpp:143-176`). The running call keeps the target it found | Scenario 1 |
| Method call during construction | Between the construction and the last late initializer, fields hold placeholders (`../TypeChecker/CodeTransformer.cs:835-840`) | Scenario 5 |
| Garbage collection | Can run at every allocation, also inside a cast or a compilation. Frees unreachable objects only and never moves one. The addresses that entries and descriptors hold belong to code, static types and descriptors, which are never freed | Baseline (D-62 for one type buffer that the collector does not see) |
| New warm-up round (`-w<n>`) | The program starts again. Graphs, nodes, descriptors, start descriptors, recorded targets and static fields stay. Instance caches and the tables of run-time types are cleared (`Runtime.cpp:149-156`, `RuntimeData/RTModule.cpp:43-53`) | Scenarios 1 and 4 |

A failed check or cast is not a fault to survive: the process ends.

### 3.4 Assumptions

About the environment and the callers; the model does not break them:
- One thread runs MonNom code, and nothing else writes descriptors, graphs or start descriptors (`Runtime/IMT/CLAUDE.md`, "Threads" and "Slots").
- Bytecode comes from `nomc` and passes its checks. (What damaged bytecode does is D-48.)
- `malloc` succeeds when a descriptor is copied. The code does not check it (D-61).
- Generated code, entries, nodes and descriptors live until the process ends (`Runtime/IMT/CLAUDE.md`, "Memory").

About another part of the system; these are checked, not assumed:

| Assumption | Made by | Result |
|---|---|---|
| A value that reaches a lambda entry was checked and frozen by the RCT | `NomIMTUtils.cpp:190-278` | Holds by reading; MC-1 |
| The start descriptor is never null after the first move | `NomVMIMTInterface.cpp:97-105` | Holds by reading; MC-2 |
| A value of an interface type has cast data | `NomInterfaceCallTag.cpp:305-341` | Violated after D-1: D-2 |
| A field holds a value of its declared type | All typed reads, and entries that skip the result cast (`NomIMTResultCast.cpp:110-114`) | Violated: D-7, D-8, D-9 |
| The arity error of an entry looks like the dispatcher's | `Runtime/IMT/CLAUDE.md:92` | Violated: D-10 |
| One object per run-time type | `RTTypeEq.cpp`, `NomTypeRegistry.cpp` | Violated: D-6 |
| A captured variable is not a field that other code can use | The comment in `StructTransformEnvironment.cs:435-438` | Violated: D-12 |

---

## 4. Proposed Extensions

There is no reference specification. The base is the base-mode protocol of § 1.2: objects, calls, lookup, casts, writes. The rows add to it.

| Extension | Variables | Purpose | Scope / Contract / Scenario |
|-----------|-----------|---------|------------|
| Call stack | `stack` (frames: caller kind, receiver, tag, target, pc, promised type) | Nested steps inside arguments, bodies and initializers | Baseline; Scenarios 1, 2, 3, 6 |
| Transition graph | `nodes`, `edges`, `target` | What one object compiled and others reuse | Scenario 1; `NomIMTransition.cpp:77-172` |
| Descriptors | `slots`, `desc`, `descMap`, `start` | Sharing, immutability, start of new objects | Scenario 1; `Runtime/IMT/CLAUDE.md` "Who owns what" |
| Freezing | `frozen`, `dict` | When a called field may still change | Scenario 2; commit `c69b1b75` |
| Cast data | `castData` | Types that an object must honour | Scenario 3; `StructuralValueHeader.cpp:196-397` |
| Result casts of entries | `castKind`, `specArgs` | The four ways in which an entry checks a result | Scenarios 3 and 6; `NomIMTResultCast.cpp:110-382` |
| Field typing and late initializers | `declType`, `pendingInit`, values `Uninit` and `WrongType` | The window in which a field does not have its type | Scenario 5; `CodeTransformer.cs:835-860, 959-969` |
| Captured variables | `captured` | Which fields outside code must not touch | Scenario 2; `StructTransformEnvironment.cs:435-438` |
| Type identity | `rtTypes`, `rtKeys`, `frameArgs`, operators `TypeEqPtr`, `TypeEqStruct` | Same object against same type | Scenario 4; `RTTypeEq.cpp`, `NomInterface.cpp:784-805` |
| Mode comparison | `mode`, `outcome`, operator `BaseOutcome` | Equal output of both modes, step by step | Scenario 6; `Runtime/IMT/CLAUDE.md:92` |
| Warm-up | `round` | State that survives a run | § 3.3; `Runtime.cpp:149-156` |

---

## 5. Proposed Invariants

| Invariant | Type | Description | Targets |
|-----------|------|-------------|---------|
| NoCrash | Safety | No reachable state is `Crash` (call through null, exception in the bridge). A program may only end normally or with an error message | All; D-2, D-3, D-10 |
| SlotEntryIsNode | Safety | Every slot of every published descriptor holds an entry that is a node of that structure's graph in that slot | Scenario 1; MC-4 |
| EntryAgreesWithDispatch | Safety | If the receiver's entry matches a tag, its target is the one that the lookup would find for that object now | Scenarios 1, 2; MC-1, MC-6 |
| LambdaEntryImpliesFrozen | Safety | If an object's descriptor holds a node with a lambda-field tag, that field of the object holds an invokable value and is frozen | Scenarios 1, 2; MC-1 |
| StartHoldsOnlyMethods | Safety | No node in a start descriptor has a lambda-field tag | Scenario 1; MC-2 |
| StartOnlyGains | Safety (action) | `start` changes from null to the structure's own descriptor, then only to descriptors whose nodes have a superset of the tags | Scenario 1; MC-2 |
| DescriptorImmutable | Safety (action) | `slots[d]` never changes after `d` was published | Scenario 1; `47f9db09` |
| BridgeNeverHits | Safety | The bridge never finds the tag in the receiver's node, and compiles at most once per (node, tag) | Scenario 1; MC-3 |
| DescriptorBound | Safety | The number of descriptors and nodes stays within the bound that follows from the number of tags and slots | Scenario 1; MC-5 |
| FrozenNeverChanges | Safety (action) | A frozen field keeps its value, and the mark is never removed | Scenario 2; MC-6, MC-7 |
| CapturedVariablePrivate | Safety | Only methods of the record read or write a captured variable | Scenario 2; D-12 |
| CastDataGrows | Safety (action) | No cast type of an object is ever lost | Scenario 3 |
| InterfaceValueIsCast | Safety | A record or lambda that typed code holds at interface type `I` has a subtype of `I` in its cast data | Scenario 3; D-1, MC-9 |
| TypedResultConforms | Safety | The result that a typed call returns fits the declared return type, and fits the return type of every interface in the cast data that has the method | Scenario 3; D-1, MC-8 |
| FieldHasDeclaredType | Safety | Every declared field holds a value of its type whenever MonNom code can read it | Scenario 5; D-7, D-8, D-9 |
| NoReadBeforeWrite | Safety | No read returns `Uninit` | Scenario 5; D-8, D-9, MC-13 |
| TypeEqIsStructural | Safety | The implemented type test gives the same answer as equality by structure, with both substitutions applied | Scenario 4; D-4, D-5, D-6, MC-11 |
| OneObjectPerType | Safety | Two type objects in `rtTypes` with equal arguments are the same object, and two with different arguments are not | Scenario 4; D-6 |
| CastIsDefined | Safety | Every type that a type variable can stand for has a cast function | Scenario 4; D-3, MC-12 |
| TransEqualsBase | Safety | Every call step with `--trans` has the outcome that base mode has from the same state: same target, same argument casts, same result or same error | Scenario 6; D-2, D-7, D-8, D-10, MC-10 |
| AnnotationPreservesOutcome | Safety | A call through `dyn` and the same call through an interface that the object honours run the same target | Scenario 6; D-11, MC-15 |
| ClassGetsKnownTag | Safety | A class object only receives interface call-tags of interfaces that its class implements. A slot with a single method does not compare the tag, so the wrong method would run. D-38 breaks this with a type argument outside its bound; the model gets no such program (§ 3.2) | Baseline; `IR/Data/NomClass.cpp:969-1114` |

The known defects violate NoCrash, InterfaceValueIsCast, TypedResultConforms, FieldHasDeclaredType, NoReadBeforeWrite, CapturedVariablePrivate, TypeEqIsStructural, OneObjectPerType, CastIsDefined, TransEqualsBase and AnnotationPreservesOutcome in the faithful model. To look past a known defect, restrict the *environment* in the model-checking wrapper (for example: pass only values of the declared type to `Construct`), not the runtime's steps.

No liveness property is proposed. One thread runs, nothing waits, and the one path that could repeat (no match → tag → RCT → bridge) goes through once per call, because the RCT tail-calls the target and not the slot.

---

## 6. Findings Pending Verification

### 6.1 Model-Checkable

Questions about the current code. Where a defect of § 6.2 already answers a part, the question asks for the rest.

| ID | Description | Expected invariant violation | Scenario |
|----|-------------|----------------------------|------------|
| MC-1 | Can an object run the lambda branch of an entry while its field is not frozen or holds no lambda? The paths to try: known edges, the extra edges between nodes, descriptors reused through `FindDescriptor`, a start descriptor taken by an object that is created later | LambdaEntryImpliesFrozen, EntryAgreesWithDispatch | Scenario 1 |
| MC-2 | Can the start descriptor be null after an object has moved, or hold a lambda-field tag, for any order of the first transitions of several objects and slots? | StartHoldsOnlyMethods, StartOnlyGains | Scenario 1 |
| MC-3 | Can a nested call on the same object and slot make the bridge find the tag already in the node, or compile the same tag twice for one node? | BridgeNeverHits | Scenario 1 |
| MC-4 | Is the entry in the receiver's slot always a node of the receiver's graph, so that `GetIMTNode` never throws? Also after a warm-up round | SlotEntryIsNode, NoCrash | Scenario 1 |
| MC-5 | Descriptors are keyed by the step (descriptor, slot, entry) and not by their content, so equal tables that were reached in different orders stay separate, and nothing is ever freed. How many nodes and descriptors can `k` tags on `n` slots create? | DescriptorBound | Scenario 1 |
| MC-6 | Does the target of a tag on one object stay the same after its first interface call, for writes through `dyn`, through `this`, from an argument and from the body, and for a dictionary field created after entries exist? | EntryAgreesWithDispatch, FrozenNeverChanges | Scenario 2 |
| MC-7 | Is a write that the called lambda makes to its own field always rejected after an interface call, and is a write made inside an argument always seen by the call? | FrozenNeverChanges, TransEqualsBase | Scenario 2 |
| MC-8 | For which shapes of cast data (empty, one type, list, sub-interface, generic) and which of the four entry casts can a typed result pass unchecked, also when the body casts the receiver? D-1 covers unnamed methods | TypedResultConforms | Scenario 3 |
| MC-9 | Which steps other than D-1 give typed code an interface value without cast data? Candidates: fields, captured variables, list elements, results that an entry does not cast | InterfaceValueIsCast, NoCrash | Scenario 3 |
| MC-10 | What are all the states in which base mode and `--trans` give different outcomes? Five are known (Scenario 6) | TransEqualsBase | Scenario 6 |
| MC-11 | For which orders of instantiation, stack depths and warm-up rounds does the run-time type table return the wrong type, and which casts then change their answer? | TypeEqIsStructural, OneObjectPerType | Scenario 4 |
| MC-12 | Does a cast to a type variable give the same answer as the cast to the type it stands for, for `dyn`, primitive, class, interface and run-time types? | CastIsDefined, TypeEqIsStructural | Scenario 4 |
| MC-13 | Which reads can a program make between the construction and the last late write, and can an entry that is compiled in that window stay wrong afterwards? | NoReadBeforeWrite, TransEqualsBase | Scenario 5 |
| MC-14 | Are entries, descriptors and recorded targets of one warm-up round valid in the next one, when the tables of run-time types were cleared? Specialised casts compare addresses of type arguments | EntryAgreesWithDispatch, TransEqualsBase | Scenario 1 |
| MC-15 | In which cases other than D-11 does a type annotation change which target a call runs or whether a later write succeeds? | AnnotationPreservesOutcome | Scenario 6 |

### 6.2 Defect Ledger

68 rows. 12 are modeled by a Scenario (`MC`), the other 56 are for Bug Confirmation alone (`CR`). 54 rows were seen in runs of the installed build, whose object files are identical to a fresh compilation of the analysed sources. 11 rest on reading (D-52 to D-61 and D-67), and 3 could not be ruled out by reading (D-62 to D-64). D-65 to D-68 are known and left open by the project; they are listed for completeness. The report has the program for each reproduced row.

| ID | Location | Trigger | Wrong behavior | Evidence | Category | Verification | Scenario | Known |
|----|----------|---------|----------------|----------|----------|--------------|----------|-------|
| D-1 | `IR/Data/NomInterface.cpp:76-83`, `IR/Data/NomInterface.cpp:665-771`, `IR/CallTags/NomInterfaceCallTag.cpp:376-438`, `IR/CallTags/NomInterfaceCallTag.cpp:441-496` | A lambda, or a record with a `this` method, is cast to two unrelated interfaces with a `this` method, or only to a sub-interface that inherits `this`. It is then called through the interface that declares `this` | The declared return type is not enforced. A `String` returned through `fun this(Int) : Int` is used as an `Int` (the program prints an address and exits 0), and a returned lambda does not get its interface type (a later call exits 139) | Reproduced in both modes; with a single direct cast, or with `--nolambdaopt`, the same programs end with `Cast failed!`. With lambda optimization, unnamed methods get no method-table entry (`NomInterface.cpp:77`). The check function `NOM_RT_CRT_*`, which the mismatch path and the cast-list loop call, is built from that table, so no branch matches the call-tag. Introduced by 65918e56 | protocol | MC | Scenario 3 | none |
| D-2 | `IR/CallTags/NomInterfaceCallTag.cpp:305-341`, `Runtime/IMT/NomIMTResultCast.cpp:261-266` | A typed interface call whose result needs a cast reaches a record or lambda whose cast data is still null | The cast function treats null as a single cast type, because the low bit is 0, and reads the class descriptor through address 0: exit 139 | Reproduced in both modes with a value that D-1 leaves without cast data (checked with gdb). The guard in the IMT entry tests for null, but then calls the same cast function. An entry for a closed return type never reads the cast data: when another record of the same literal has made the entry first, base mode exits 139 and `--trans` prints the right result | protocol | MC | Scenario 3 | none |
| D-3 | `Runtime/Typing/RTCast.cpp:545-555`, `IR/Data/NomInterface.cpp:772-776`, `IR/Data/NomClass.cpp:788-792` | A value is cast to a type variable that stands for a type instantiated at run time, e.g. after `new Caster<IBox<T>>()` in generic code | The cast calls a null function pointer: exit 139 with the instruction pointer at 0 | Reproduced in both modes in a class, a static method, an `ArrayList` and a field. The cast function of such a type comes from the interface or class descriptor, where `GetCastFunction` returns null; only static types get a compiled one | protocol | MC | Scenario 4 | none |
| D-4 | `Runtime/Typing/RTTypeEq.cpp:89-93`, `Runtime/Typing/RTCast.cpp:239-245`, `IR/Types/NomClassType.cpp:376-391` | A method of `class Q<T> implements J<T>` casts a `dyn` value to `J<T>`, and the value is a `Q` with another type argument | `Q<String>` accepts a `Q<Int>` as a `J<String>`; using its element as a `String` exits 139 | Reproduced in both modes, with 8 control programs that behave correctly. `RT_NOM_TypeEQ` answers true for pointer-equal types without looking at the two substitution stacks, although `T` is bound differently on the two sides. The same shortcut in `RTSubtyping.cpp:65-69` requires both stacks to be null | protocol | MC | Scenario 4 | none |
| D-5 | `Runtime/Typing/RTTypeEq.cpp:350-353`, `Runtime/Typing/RTCast.cpp:193-204`, `IR/Types/NomClassType.cpp:333-339` | A value of type `C<X>` is cast to the class type `C<dyn>` | The cast succeeds for every `X`. A `String` stored through `Box<dyn>` in a `Box<Int>` is read back as an `Int` (an address), and an `Int` stored in a `Box<String>` exits 139 when it is read | Reproduced in both modes, also with `ArrayList<dyn>`. A cast to an interface type with a `dyn` argument, and a cast of `C<dyn>` to `C<X>`, are rejected. The inline check accepts every type argument when the target's argument is `dyn`. `README.md:146` says that the two types do not match at run time | protocol | MC | Scenario 4 | none |
| D-6 | `IR/Data/NomInterface.cpp:784-805`, `IR/Data/NomInterface.h:20-38`, `Runtime/NomTypeRegistry.cpp:126-129`, `Runtime/NomTypeRegistry.cpp:175-179`, `IR/Types/NomClassType.cpp:253-256`, `IR/Types/NomType.h:131-150` | Two instantiations of one generic interface whose argument lists have the same hash are made at run time, e.g. with classes named `Abcda` and `BbcdB`, or `IDuo<Int, IBox<String>>` and `IDuo<String, IBox<Int>>` | The second one gets the type object of the first: a correct cast ends with `Cast failed!`, and a wrong cast is accepted | Reproduced in both modes, with controls. The key kept in `runtimeInstantiations` points to the stack array of the call that created it. A later lookup from the same stack depth compares the new array with itself, so only the hash decides. A lookup from another depth misses and creates a duplicate that is never freed (2,000 recursion levels gave 2,000 type objects) | low-level | MC | Scenario 4 | none |
| D-7 | `RuntimeData/Headers/RecordHeader.cpp:180-184`, `../TypeChecker/CodeTransformer.cs:844-860` | A record literal gives a declared field a `dyn` value of another type: `new (Int w = s) {...}` where `s` is a `String`; the same for `Float`, `Bool`, `String` and class-typed fields | The value is stored without a cast. A `String` is read as an `Int` (an address), an `Int` and a `Float` are read as each other's bits, an object of class `B` is read with the layout of `A`, and a `String` or `Bool` field that holds an `Int` exits 139 | Reproduced in both modes. Only interface-typed fields are cast. The comment in the compiler justifies this for generic class types, but the code skips the cast for every type that is not an interface. These values have never been cast since the first version (5e995b06); 641c0a38 added the cast for interface types. The modes can differ: a method that returns a `String` field holding an `Int` ends with `Cast failed!` in base mode, and with `--trans` the `Int` passes as a `String` (exit 139), because an entry skips the cast when the declared type fits (`NomIMTResultCast.cpp:110-114`) | protocol | MC | Scenario 5 | partly: the comment at `CodeTransformer.cs:849-853` accepts it for generic class types; not fixed |
| D-8 | `../TypeChecker/CodeTransformer.cs:835-840`, `../TypeChecker/CodeTransformer.cs:959-969`, `RuntimeData/Headers/RecordHeader.cpp:180-184` | The initializer of a record field refers to the record, so it runs after the construction. A method called during that time reads a field whose initializer has not run yet | The field holds a `null` placeholder of the wrong type: class and `String` fields exit 139, `Int`, `Float` and `Bool` fields read `0`, `0.0` and `false`, and a call through an interface field prints `Called invalid IMT method!` | Reproduced in both modes for seven kinds of fields. The modes can differ: when a record method returns a `String` field that is still the placeholder, base mode ends with `Cast failed!` and `--trans` lets `null` through as a `String`. The placeholders came with a33ec7b3 | protocol | MC | Scenario 5 | none |
| D-9 | `../TypeChecker/CodeTransformEnvironment.cs:945-950`, `../TypeChecker/CodeTransformEnvironment.cs:1335-1425`, `../TypeChecker/TypeChecker.cs:792-847` | A class constructor calls a method on `this` before it has assigned all fields | The method reads a field that was never written: a null pointer for an object field (exit 139), 0 for a primitive field | Reproduced for a class-typed field, by reading for the others. The compiler checks no assignment order for `this` | protocol | MC | Scenario 5 | partly: `gtp-benchmark-monnom/README.md:169` tells programs to avoid it; not fixed |
| D-10 | `Runtime/IMT/NomIMTUtils.cpp:77-83` | With `--trans`, a record method is called through an interface method of the same name with another number of parameters | The message goes to stderr and an uncaught C++ exception ends the program with exit 134. Base mode prints `Called record method F with invalid number of arguments!` and exits 1 | Reproduced; `Runtime/IMT/CLAUDE.md:92` states that the output of this error is the same in every mode | protocol | MC | Scenario 6 | none |
| D-11 | `Instructions/EnsureDynamicMethodInstruction.cpp:129-268`, `Instructions/CallCheckedInstanceMethod.cpp:290`, `../TypeChecker/TypeExtensions.cs:191`, `Runtime/IMT/NomIMTUtils.cpp:264`, `Runtime/IMT/NomIMTUtils.cpp:276` | An argument of a call replaces the lambda field that is being called: `o.Scale(Reassign(o))` | A `dyn` receiver runs the old lambda and an interface-typed receiver the new one, so a type annotation changes the result (40 and 1004 in the test) | Reproduced; base and transition mode agree. A dynamic call finds its target before it evaluates the arguments, an interface call after it | protocol | MC | Scenario 6 | partly: `Instructions/CLAUDE.md` documents the dispatcher pair, not this difference |
| D-12 | `../TypeChecker/TDStructField.cs:15-23`, `../TypeChecker/StructTransformEnvironment.cs:341-346`, `../TypeChecker/StructTransformEnvironment.cs:435-438`, `IR/NomField.cpp:250-254`, `IR/Data/NomRecord.cpp:270-371` | A record method captures a local variable `secret`, and code outside the record writes `r.secret = 100`, or adds a field with that name and another type | The write replaces the captured variable and changes the method's result; with another type the program ends with `Cast failed!` | Reproduced in both modes; the variable can also be read from outside. A captured variable becomes an ordinary field of the record. `CaptureField` passes `isReadOnly = true`, but the `TDStructField` constructor drops the argument, so the bytecode always says 0. The runtime stores the flag and no write path tests it. If the captured variable has the name of a record method, a write to that name is accepted too, although it is an error without the capture (`NomRecord.cpp:326-328`) | protocol | MC | Scenario 2 | none |
| D-13 | `RuntimeData/Headers/RefValueHeader.cpp:345-347`, `RuntimeData/Headers/RefValueHeader.cpp:443-447`, `IR/Types/NomClassType.cpp:622-627`, `IR/Types/NomTypeVar.cpp:33-35`, `IR/Types/NomTopType.cpp:25-27` | Generic code calls a method on an `IComparable<T>` value that is a packed `Int` or `Float`, e.g. `Util.Cmp<Int>(5, 6)` | The packed value is used as an object pointer: exit 139 | Reproduced in both modes for `Int`, `Float` and a field of type `T`; an `Int` too large to be packed works. The generated code assumes that a value of this type is never primitive, because it tests the type with `T` unsubstituted | low-level | CR | — | none |
| D-14 | `Runtime/Typing/RTCast.cpp:359`, `Runtime/Typing/RTCast.cpp:374`, `Runtime/Typing/RTCast.cpp:389`, `Runtime/Typing/RTCast.cpp:404`, `Runtime/Typing/RTCast.cpp:419` | Generic code casts a `dyn` value `5` to `IComparable<T>` with `T` = `Int` | A correct cast ends with `Cast failed!`, exit 1 | Reproduced in both modes for `Int`; `Float` takes the same code, by reading. The code generator asks `IsDisjoint` with `T` unsubstituted, gets true, and emits the failing branch. The modes can differ: the result of `fun Get(Int k) : IComparable<T>` called through `ICmp<Int>` is rejected in base mode and accepted with `--trans`, where the entry's cast is specialised to `Int` | low-level | CR | — | none |
| D-15 | `RuntimeData/Headers/RefValueHeader.cpp:288-317`, `Instructions/BinOpInstruction.cpp:549-553`, `Instructions/BinOpInstruction.cpp:650-654`, `Instructions/BinOpInstruction.cpp:760-764`, `Instructions/BinOpInstruction.cpp:853-857`, `Instructions/BinOpInstruction.cpp:956-959` | `==` has an `Int` or a `dyn` value on the left and a comparison on the right, `i == (x < y)` or `d == (x < y)`, or the comparison on the left and an `Int` on the right | The runtime prints `Basic Block ... does not have terminator!` and aborts while it compiles the method (exit 134) | Reproduced in both modes; `(x < y) == d` and two comparisons work. The shared blocks `neqblock` and `errorBlock` are passed as out-parameters, and the switch overwrites the variable with the current block when it knows the kind of the value | low-level | CR | — | none |
| D-16 | `Runtime/Typing/RTCast.cpp:502`, `Runtime/Typing/RTCast.cpp:521` | A program casts a value that may be primitive to `IComparable<dyn>` | The code generator calls `getTerminator()` on a block without a terminator and dereferences null: the runtime crashes while it compiles the method (exit 139) | Reproduced in both modes, before any output | low-level | CR | — | none |
| D-17 | `Instructions/EnsureDynamicMethodInstruction.cpp:34-127`, `Instructions/CallDispatchBestMethod.cpp:52`, `Instructions/CallDispatchBestMethod.cpp:104` | A program calls a value that the code generator knows to be primitive: `dyn x = 5; x(3)`, `(1 < 2)(3)` or `(1 + 2)(3)` | No dispatcher pair is generated and its null value is used: the runtime crashes while it compiles the method (exit 139), also when the call is never executed | Reproduced in both modes | low-level | CR | — | none |
| D-18 | `IR/NomField.cpp:131-141`, `RuntimeData/Headers/ObjectHeader.cpp:263-284` | A field is read from a `dyn` value that holds a packed `Int` or `Float`: `d.foo` with `d` = 5 | The vtable is read from the packed value without a tag check: exit 139 without a message | Reproduced in both modes; a method call on the same value ends with an error message | low-level | CR | — | none |
| D-19 | `RuntimeData/Headers/ObjectHeader.cpp:274-283`, `IR/NomField.cpp:216-224` | A field is read or written on a value that the code generator knows to be primitive: `dyn d = 5; d.foo` | A C++ exception ends the runtime while it compiles the method (exit 134), before `Main` prints anything | Reproduced in both modes | low-level | CR | — | none |
| D-20 | `RuntimeData/Headers/RTDictionary/RTDictionary.cpp:52-60`, `IR/Data/NomClass.cpp:648-650` | A field that the object does not have is read: `r.missing` | The runtime prints `Dictionary entry not found: missing` without a newline and continues with a C++ null pointer, which is not MonNom's `null`: `r.missing == null` is false, and every other use exits 139 | Reproduced in both modes | low-level | CR | — | none |
| D-21 | `IR/Data/NomClass.cpp:648-655`, `IR/Data/NomClass.cpp:740-756` | A field is written or read on an object of a built-in class such as `String` or `Bool` | The write is dropped without an error. The read gives a C++ null pointer without a message, and using it exits 132 or 139 | Reproduced in both modes; `null` behaves in the same way | low-level | CR | — | none |
| D-22 | `IR/Data/NomClass.cpp:320-361`, `IR/AvailableExternally.h:20-33`, `IR/Data/NomClass.h:48-50` | A program declares a class `Object`, or a class `Range` and also uses a range such as `[1..3]` | Both classes use the symbol `NOM_CD_<name>`, so objects of the program's class get the descriptor of the built-in one, or the other way round: exit 139, `Called invalid IMT method!` or `No such method!` | Reproduced in both modes. Programs with their own `Timer`, `ArrayList` or `Fun`, and a `Range` without a range expression, work | low-level | CR | — | none |
| D-23 | `Common/TypeOperations.cpp:425-437` | `-0.0` is converted to `dyn` | It becomes `+0.0`: `1.0 / n` is `-inf` in typed code and `inf` after the conversion | Reproduced in both modes. Introduced by 6ab77a44 | low-level | CR | — | none |
| D-24 | `Instructions/BinOpInstruction.cpp:1379-1384` | An integer division or remainder has the divisor 0, or divides -2^63 by -1 | `sdiv` and `srem` are emitted without a check, which LLVM treats as undefined: `7 / 0` ends with a signal (exit 136) at `-o0`. At `-o1` it prints 0 or a number that changes from run to run, and at `-o2` and `-o3` it prints 0 (exit 0) | Reproduced in both modes | low-level | CR | — | none |
| D-25 | `Instructions/BinOpInstruction.cpp:73-97` | NaN is compared with itself | `dyn` values are equal, because equal bits answer true at once; typed `Float` values are not, so a type annotation changes the result | Reproduced in both modes | low-level | CR | — | none |
| D-26 | `Instructions/BinOpInstruction.cpp:72-85`, `IR/NomField.cpp:264-269` | A typed `Int` field and a typed `Float` field of a record are compared, e.g. `r.i == r.f` with 5 and 5.0 | The result is false; the same values as `dyn`, in local variables or in class fields are equal | Reproduced in both modes. Record fields are read as references, and the comparison of two references with disjoint types only compares the pointers | low-level | CR | — | none |
| D-27 | `../TypeChecker/CodeTransformer.cs:472-486`, `Instructions/BinOpInstruction.cpp:1516-1540` | A program compares two `Bool` values with `<` | `nomc` accepts it, and the program ends with `Invalid operation on given operands!`, exit 1 | Reproduced in both modes | low-level | CR | — | none |
| D-28 | `Library/ArrayListClass.cpp:47-49`, `Library/ArrayListClass.cpp:78-84`, `Library/ArrayListClass.cpp:140-142`, `Library/ArrayListClass.cpp:153-155`, `Library/RangeClass.cpp:74-76` | An `ArrayList` is read or written outside its range or changed while it is iterated, or an enumerator is asked for a value past its end | An uncaught C++ exception ends the program with exit 134 instead of a MonNom error; printed text that is still buffered is lost | Reproduced in both modes for `Get(5)` on a list with one element, by reading for the others | low-level | CR | — | none |
| D-29 | `Library/ArrayListClass.cpp:117-132` | `ArrayList.Contains` looks for a value that is equal to an element but is another object, e.g. an `Int` too large to be packed | It compares pointers and answers false, although `==` answers true | Reproduced in both modes | low-level | CR | — | none |
| D-30 | `Library/ArrayListClass.cpp:156`, `Library/ArrayListClass.cpp:247` | Any call of `ArrayList.Set` | The method is declared `Void` and returns the value that was set: `dyn r = l.Set(0, "x")` prints `x` | Reproduced in both modes | low-level | CR | — | none |
| D-31 | `Library/RangeClass.cpp:60` | A range ends less than one step below the largest `Int`, e.g. `[9223372036854775800..9223372036854775807:3]` | `start += step` overflows, and the loop continues with -9223372036854775807 and does not end | Reproduced in both modes | low-level | CR | — | none |
| D-32 | `Library/FloatClass.cpp:20-27` | A `Float` with a large magnitude, e.g. `1e80`, or a small one, e.g. `1e-9`, is converted to a `String` | `%f` is cut after 63 characters, so `1e80` prints as a number with 63 digits; `1e-9` prints as `0.000000` | Reproduced in both modes | low-level | CR | — | none |
| D-33 | `IR/NomString.h:33-37`, `IR/NomString.h:52-58` | A `String` contains characters outside ASCII | Each character is cut to its low byte, so the output is not valid UTF-8 | Reproduced in both modes | low-level | CR | — | none |
| D-34 | `Instructions/ErrorInstruction.cpp:16-32` | An `ERROR` statement gets a `dyn` value that is a `String` | It prints only `ERROR!`, not the text | Reproduced in both modes; with a typed `String` it prints the text | low-level | CR | — | yes: in the project's old bug list (`BUGS.md`, removed since), not fixed |
| D-35 | `IR/Data/NomInterface.cpp:475-506`, `../TypeChecker/TDClass.cs:147-156` | A class implements one generic interface twice: `implements ISink<Int>, ISink<String>` | `nomc` accepts it and the runtime drops the second instantiation without an error: a cast to it ends with `Cast failed!` | Reproduced in both modes, for both orders | low-level | CR | — | none |
| D-36 | `IR/Callables/NomCallable.cpp:94-116`, `IR/Data/NomClass.cpp:129-136`, `Instructions/CallCheckedStaticMethod.cpp:50`, `../TypeChecker/TDClass.cs:147-156`, `../TypeChecker/TDClass.cs:198-215` | A class has a static method and an instance method with the same name and parameters | `nomc` accepts it. Both methods get the same LLVM symbol, and the runtime aborts with `Incorrect number of arguments passed to called function!` (exit 134) | Reproduced in both modes | low-level | CR | — | none |
| D-37 | `IR/Data/NomClass.cpp:706-737`, `IR/NomField.cpp:75-106`, `../TypeChecker/CodeTransformEnvironment.cs:616-627` | A private field of a class object is read or written through `dyn`, or a `readonly` field of a class object is written after the construction | Both succeed. `nomc` rejects the private access on a typed receiver and checks `readonly` only for static fields; the runtime checks neither flag | Reproduced in both modes; the `readonly` field also with a typed receiver | low-level | CR | — | none |
| D-38 | `IR/Data/NomClass.cpp:836-938`, `IR/Data/NomRecord.cpp:586-650`, `IR/Data/NomClass.cpp:1026-1043` | A call through `dyn` passes a type argument that does not meet the bound: `c.Get<String>("text")` with `Get<T extends INum<>>` | The bound is not checked, and the body calls a method of `INum` on the object. Either the program ends with `Called invalid IMT method!`, or another method of the object's class runs: a `String` method in place of an `Int` method, so that an address is printed and the exit code is 0 | Reproduced in both modes; `nomc` rejects the call on a typed receiver. The wrong method runs when the slot of the called method holds a single method of the object's class, because such a slot does not compare the call-tag. This happened for 2 of 25 interface names | low-level | CR | — | yes: commit 04fedc54 states that the runtime does not check bounds; not fixed |
| D-39 | `IR/NomField.cpp:211-215` | A field is written on a `dyn` value that holds a packed `Float` | The message is `Integers have no dictionary fields to write to!` | Reproduced in both modes; only the message is wrong | low-level | CR | — | none |
| D-40 | `IR/Data/NomRecord.cpp:569-576` | A declared `Int` or `Float` field of a record is called like a method | The message is `Dictionary entry not found: Scale`, although the field exists; it should say that the field is not callable | Reproduced in both modes; only the message is wrong. Only fields stored as references enter the dispatch list | low-level | CR | — | none |
| D-41 | `IR/Data/NomClass.cpp:1026-1043`, `IR/Data/NomClass.cpp:1092-1109` | `nom --alwayscheckcalltags` runs any program | The last block of an IMT function of a class has no terminator, so the runtime aborts at load (exit 134) | Reproduced with a program that prints one line (`MONNOM_RT_IMT_Object_0_0`) | low-level | CR | — | none |
| D-42 | `IR/Data/NomClass.cpp:945-955`, `RuntimeData/Headers/ObjectHeader.cpp:44-51`, `RuntimeData/Headers/ObjectHeader.cpp:164-167`, `RuntimeData/Headers/ObjectHeader.cpp:179-183`, `Instructions/CallConstructor.cpp:58-62`, `Instructions/CallConstructor.cpp:110-114` | `nom --nolambdaopt` runs a program that calls a lambda field `F` through `dyn`, on an object whose class has a `this` method | The call runs the lambda of the next field: 300 instead of 4 in the test. For the last field the run stops with `Tried to load invokable value from field, but value has no lambda method!`, exit 1 | Reproduced. The dispatch list adds 1 to the field index for the raw-invoke slot whenever the class has a `this` method; the other places add it only with lambda optimization | low-level | CR | — | none |
| D-43 | `Runtime/NomJIT.cpp:492-522`, `Runtime/NomJIT.cpp:526-625`, `Runtime/IMT/NomIMTUtils.cpp:391-392` | `nom -f3`, `-s2` or higher, or `-d` instruments a function that ends with a `musttail` call | Calls are inserted between the `musttail` call and its `ret`, after the last verification. LLVM requires the `ret` to follow directly | Seen in the `-v` output: 18 of 36 `musttail` calls of a small program are followed by another instruction. The program still prints the right result | low-level | CR | — | none |
| D-44 | `Runtime/NomJIT.cpp:641-644`, `Runtime/Statistics/FunctionTimings.cpp:23-26`, `Runtime/Statistics/FunctionTimings.cpp:99-114`, `Runtime/Statistics/CastStats.cpp:475-489` | `nom --trans -f3` runs a program that compiles an IMT entry while functions are active | Every compiled module replaces the timing buffer. The active functions then leave through the new buffer, the position moves below its start, and the next write exits 139 | Reproduced with two programs (the crash is in `NOM_RT_FT_EnterFunction`). By reading, the buffers of `-s2` are replaced in the same way, which only loses samples | low-level | CR | — | none |
| D-45 | `Runtime.cpp:149-156`, `RuntimeData/RTModule.cpp:43-53`, `RuntimeData/RTModule.cpp:180` | `nom -w<n>` runs warm-up rounds of a program that changes a static field | The measured run starts with the values that the warm-up rounds left: `-w2` prints 3 instead of 1 | Reproduced in both modes | low-level | CR | — | none |
| D-46 | `Runtime/Config/RTConfig.cpp:68-71`, `Runtime/Config/RTConfig.cpp:114-119`, `Runtime/Config/RTConfig.cpp:140-145`, `Runtime/Config/RTConfig.cpp:184-204`, `Runtime/Config/RTConfig.cpp:217-227`, `Runtime/Config/RTConfig.cpp:231-232`, `Runtime/Config/RTConfig.cpp:267-275` | `nom` gets no argument, only `--version`, an unknown option or an invalid value, e.g. `--imtsize abc` | The message is printed without a flush, and a thrown `std::exception*` ends the runtime with exit 134, so the message is lost when the output is not a terminal. Other invalid values are ignored without a message (`-s9`, `-f9`, `--varargscount 0`), and `-f2` sets level 1 | Reproduced for `--imtsize abc`, an unknown option, no argument, and `--version` alone, which prints the version and then tries to load a program; by reading for the rest | low-level | CR | — | none |
| D-47 | `Runtime.cpp:140-146`, `Parse/Loader.cpp:54`, `Parse/Loader.cpp:81`, `Parse/LibrarySource.cpp:190`, `Parse/LibrarySource.cpp:206`, `Parse/LibrarySource.cpp:265`, `Parse/LibrarySource.cpp:270`, `IR/Data/NomClass.cpp:220`, `Parse/BytecodeReader.cpp:269` | The program, a library or a class file is missing | An uncaught C++ exception (`std::string*`, `NomString*` or `std::exception*`) ends the runtime with exit 134, without a message that names what is missing | Reproduced for an unknown program name and a missing class file | low-level | CR | — | none |
| D-48 | `IR/NomConstants.cpp:33-38`, `IR/NomConstants.cpp:421-543`, `IR/NomConstants.cpp:576-579`, `Parse/BytecodeReader.cpp:277`, `Parse/BytecodeReader.cpp:781`, `Instructions/ReadFieldInstruction.cpp:44-47`, `Instructions/WriteFieldInstruction.cpp:50-57` | A bytecode file is damaged or truncated | Constant numbers, counts and field names are used without a check: null pointers are dereferenced, and a count from the file sets the size of an `alloca` | Reproduced: of 160 runs with one changed byte, 18 ended with exit 139 and 19 with an uncaught exception; a truncated file ends with an uncaught `char const*` | low-level | CR | — | none |
| D-49 | `Parse/ManifestReader.cpp:70`, `Parse/Loader.cpp:81`, `Parse/LibraryVersion.h:39-42` | A program depends on a library whose version has a build number other than 0 | The manifest reader asks for the attribute `buld`, so the required build number is always 0 and the library is never found (exit 134) | Reproduced; with build number 0 in the library's manifest the same program runs. `nomc` writes build number 0 so far | low-level | CR | — | none |
| D-50 | `Parse/Loader.cpp:73-77` | A library depends on itself, or two libraries depend on each other | The loader registers a library only after it has loaded its dependencies, so it recurses until the stack overflows (exit 139) | Reproduced with a self-dependency in the manifest | low-level | CR | — | none |
| D-51 | `Runtime/NomJIT.cpp:401-408`, `RuntimeData/RTModule.cpp:150-158` | The LLVM verifier reports an error for a module and `-v` is not given | The error is printed on the program's output and the invalid module is compiled and run; only `-v` makes it fatal | Reproduced in both modes with `new ArrayList<Int?>()`: exit 0 without `-v`, exit 134 with it | low-level | CR | — | none |
| D-52 | `Common/CharStream.cpp:11-36` | A bytecode file cannot be opened, or a read fails | The results of `open` and `read` are not checked and the file is never closed. `read` returns -1, which counts as data, so the reader takes bytes from an uninitialised buffer | By reading; the missing class file above takes this path | low-level | CR | — | none |
| D-53 | `IR/Data/NomInterface.cpp:687-688`, `IR/Data/NomLambda.cpp:75-104`, `IR/CallTags/NomInterfaceCallTag.cpp:419-423`, `IR/CallTags/NomInterfaceCallTag.cpp:487-491`, `RuntimeData/Headers/ObjectHeader.cpp:306`, `Instructions/CallCheckedInstanceMethod.cpp:298` | Generated code calls a return-type check function (`NOM_RT_CRT_*`) or a lambda's field read, field write or IMT function | The callers use the fast calling convention and the functions are created with the C one, which is undefined behaviour in LLVM; no visible effect is known | By reading. 89faad07 created the mismatch of the check functions: it changed the caller and not the function | low-level | CR | — | none |
| D-54 | `Runtime/Statistics/CastStats.cpp:439-447` | A program crashes with the cast listing switched on | The listing pairs the newest function name with the oldest line number | By reading, not run | low-level | CR | — | none |
| D-55 | `IR/NomString.cpp:17-25` | Any `String` object is allocated | The allocation asks for 16 bytes, the object starts 8 bytes into it, and its field is written at offset 16, past the size that was asked for | By reading. The collector rounds the size up, so nothing is overwritten today | low-level | CR | — | none |
| D-56 | `Common/TypeOperations.cpp:109-120` | `EnsureType` is called for a `Float` value | It tests whether the type is a subtype of `Int` (copied from the branch above), so a value that already is a `Float` is cast again | By reading; only an unnecessary cast was found | low-level | CR | — | none |
| D-57 | `RuntimeData/Headers/RefValueHeader.cpp:347` | The code generator asks whether a value can be a `Bool` | It tests the `Float` class instead of the `Bool` class | By reading. `dyn` values pass both tests, and no type was found for which the answers differ | low-level | CR | — | none |
| D-58 | `Instructions/ReturnInstruction.cpp:54-63`, `Instructions/CallCheckedInstanceMethod.cpp:300-311` | A method returns the result of an interface call that returns `Int` or `Float` | The value is marked as a call but is the conversion of the call's result. It is cast to `llvm::CallInst*` with a C-style cast and asked for its calling convention, which is undefined behaviour in C++ | By reading; the bits that are read are 0 today, so the instruction is left alone | low-level | CR | — | none |
| D-59 | `Runtime/Typing/RTSubtyping.cpp:362-370`, `Runtime/Typing/RTSubtyping.cpp:386-388`, `Runtime/Typing/RTSubtyping.cpp:443` | A subtype test walks the super-instances of an instance type | It uses the substitution stack of the sub-type instead of the one it has just built, and the argument count of the wrong type | By reading; no program that reaches this path was found | low-level | CR | — | none |
| D-60 | `Runtime/NomTypeRegistry.cpp:224` | `RT_NOM_EnsureUniquedType` gets an instance type (`RTInstanceType`) | The loop ends at index 0 instead of -1 and writes one element past two stack arrays; the branch for class types ends at -1 | By reading; no caller passes an instance type today | low-level | CR | — | none |
| D-61 | `Runtime/IMT/NomVMIMTInterface.cpp:84-89` | `malloc` fails while a descriptor is copied | The result is not checked; the copy writes to an address near 0 | By reading, not run | low-level | CR | — | none |
| D-62 | `IR/Types/NomClassType.cpp:40-53`, `IR/Types/NomClassType.cpp:228-234`, `IR/Callables/NomMethod.cpp:319-326` | A garbage collection runs after a generic type was substituted for a method of a built-in generic interface | The type arguments are in a GC buffer that only plain `malloc` memory points to, so the collector can free them while the type is in use | Not ruled out. Only built-in interface methods keep the result in memory the GC does not scan; no program that hits it was found | low-level | CR | — | none |
| D-63 | `Runtime/NomJIT.cpp:341-393` | A function that calls itself has a realigned frame for another reason than a dynamic `alloca` | The inline assembly that clears registers before the call can overwrite `rbp` or `rbx`, because only dynamic `alloca`s are looked for; it also does not declare that it changes the flags | Not ruled out by reading | low-level | CR | — | none |
| D-64 | `Runtime/Typing/RTSubstStack.cpp:33-60`, `Runtime/Typing/RTCast.cpp:234`, `IR/Types/NomClassType.cpp:377`, `Common/CompileHelpers.cpp:271-320` | One stack slot for a substitution stack is written with different values, e.g. in a loop | The stores and loads carry `invariant.group` metadata, which lets LLVM reuse the first value | Not ruled out by reading; no wrong result was seen | low-level | CR | — | none |
| D-65 | `IR/Data/NomClass.cpp:320-361` | A class extends another class and the program calls an inherited method | The runtime crashes (exit 139) | Reproduced in both modes; it was the recorded bug folder 1216, removed since | low-level | CR | — | yes: class inheritance is not supported, by decision of the project |
| D-66 | `RuntimeData/Types/RTMaybeType.cpp:61-69` | A nullable type is a type argument, e.g. `new ArrayList<Int?>()` | The cast function of nullable types calls a function of two parameters with four arguments. LLVM reports invalid IR, and the code runs anyway | Reproduced in both modes (`Incorrect number of arguments passed to called function!`). `README.md:179` lists what else of `T?` does not work | low-level | CR | — | yes: README TODO; nullable types are not supported for now, by decision of the project |
| D-67 | `Instructions/UnaryOpInstruction.cpp:71-72`, `Instructions/UnaryOpInstruction.cpp:84-85` | `nom` is built with GCC and a program uses the unary minus | The generated IR does not pass verification | `.claude/CLAUDE.md`, section Build. `addIncoming(PackInt(...), builder->GetInsertBlock())` relies on the order in which the compiler evaluates the arguments | low-level | CR | — | yes: documented; the supported build uses clang-12 |
| D-68 | `RuntimeData/Headers/StructuralValueHeader.cpp:249-258`, `RuntimeData/Headers/StructuralValueHeader.cpp:268-276`, `Runtime/Config/RTConfig.cpp:239-240` | `nom --dolambdasigchecks` runs a program that casts to an interface with a `this` method | The block for the signature check is empty, so the runtime aborts with `Basic Block ... does not have terminator!`; the test that a record can be called is also skipped | Reproduced in both modes; `README.md` lists the option as a TODO | low-level | CR | — | yes: README TODO, unfinished by decision of the project |

---

## 7. Reference Pointers

- **Full analysis**: [`analysis-report.md`](analysis-report.md), with the program and the output for each reproduced row, the coverage numbers and the excluded candidates.
- **Project notes** (accurate except where the report says otherwise): `Runtime/IMT/CLAUDE.md` (bridge, graph, entries, rules), `Instructions/CLAUDE.md` (call instructions, call-tags, receivers), `.claude/CLAUDE.md` in the repository root.
- **Tests of the mechanism**: `experiments/monnom/function/` in the repository: `imttransition`, `imtshare`, `imtlambda`. Run the programs in a scratch copy, in both modes. `--imtsize 1` puts all methods in one slot.

**Source files with the lines to read first**

| File | Lines | Content |
|---|---|---|
| `Runtime/IMT/NomVMIMTInterface.cpp` | 71-215 | bridge and move of an object |
| `Runtime/IMT/NomIMTransition.cpp` | 77-172 | nodes, edges, descriptor map |
| `Runtime/IMT/NomIMTUtils.cpp` | 56-454 | recorded targets, body of an entry |
| `Runtime/IMT/NomIMTResultCast.cpp` | 69-382 | the four result casts |
| `IR/CallTags/NomInterfaceCallTag.cpp` | 68-260, 300-500 | ICT and its result cast |
| `IR/CallTags/NomRecordCallTag.cpp` | 74-190 | RCT: lookup, bridge, target |
| `RuntimeData/VTables/RTVTable.cpp` | 167-466 | lookup and freezing |
| `RuntimeData/Headers/StructuralValueHeader.cpp` | 28-59, 196-397 | cast data and monotonic cast |
| `RuntimeData/Headers/RecordHeader.cpp` | 97-116, 160-220 | written tags, construction |
| `IR/Data/NomRecord.cpp` | 269-371, 377-545, 583-725 | writes by name, default entry, dispatchers |
| `IR/Data/NomInterface.cpp` | 76-83, 665-771, 784-806 | method table, check function, run-time types |
| `IR/Data/NomLambda.cpp` | 403-465 | lambda body: tag, arity, argument casts |
| `IR/Data/NomClass.cpp` | 969-1114 | IMT entries of classes |
| `IR/NomField.cpp` | 264-297 | typed reads and writes |
| `Instructions/CallCheckedInstanceMethod.cpp` | 138-347 | the typed calls |
| `Instructions/EnsureDynamicMethodInstruction.cpp`, `CallDispatchBestMethod.cpp` | 129-268, 36-112 | the two halves of a dynamic call |
| `Runtime/Typing/RTTypeEq.cpp`, `RTCast.cpp`, `RTSubtyping.cpp` | 89-93 and 343-353, 193-245 and 545-555, 65-69 | type identity |
| `Runtime/NomTypeRegistry.cpp` | 126-185 | instantiation at run time |
| `../TypeChecker/CodeTransformer.cs` | 835-860, 953-975 | initial values and late initializers |

The 29 files behind the number in § 1 are the `.cpp` files of this table without the compiler, and `CallConstructor`, `NomLambdaCallTag`, `ObjectHeader`, `RefValueHeader`, `LambdaHeader`, `RTRecord`, `RTSubstStack` and `NomJIT`.

**Observation points for traces**
- `CPP_NOM_GetIMTTransition`, `MoveToNextDescriptor`, `RT_NOM_AddStructuralCastType` and `RT_NOM_DictionaryFreeze` are C++ functions, so one print line in each gives bridge, move, cast and freeze events.
- Generated code can print through `GetPrint(mod)`. Commented-out examples are in `NomInterfaceCallTag.cpp` and `NomRecordCallTag.cpp`. Useful places: start of the ICT, the matching branch of an entry, the result cast, the write of a written tag.
- `nom -s` prints counters: entries compiled, installed, hit, graph transitions, descriptor copies, fallback calls and result casts by kind.

**Commits by Scenario**

| Scenario | Commits |
|---|---|
| 1 | `47f9db09`, `c149e52f`, `8b341e6e`, `35fba780`, `70603d03`, `ba789aa5`, `4d961c09`, `c31ca4e8`, `ac57559e`, `65f9ee78`, `e3b6f7bc` |
| 2 | `c69b1b75`, `360d9a45`, `1c79d3f8`, `466fef8d`, `f0e77d2b` |
| 3 | `155e0614`, `8214e890`, `e47a9eea`, `74414dd3`, `9a0fa38f`, `176bea79`, `65918e56` |
| 4 | `c8bfab2e`, `145d545b`, `fd9eca6f`, `2daef596`, `a753995f`, `43b95f8b`, `b6ad12bc`, `f83269b1`, `ab583c94`, `74414dd3` |
| 5 | `641c0a38`, `a33ec7b3`, `227b6fcb`, `3c9fab6d`, `97262fc7` |
| 6 | `9b2e6e2c`, `e5b16fcd`, `375f8d17`, `ccb4f565`, `fa63ff85`, `1c79d3f8`, `7d4f1fdd` |

**Regression targets** (fixed; useful to test the specification, not new findings): the shared descriptor that was patched in place (`47f9db09`), lost nodes (`35fba780`), results of typed invokes without a cast under `--trans` (`155e0614`, fixed by `8214e890`), primitive results of entries without a cast (`e47a9eea`), a method name shadowed by a dictionary field (`360d9a45`). Label such checks as historical. The guard that keeps lambda entries out of the start descriptor came together with these entries (`8b341e6e`), so removing it is a mutation test and not a past defect.

**Issues and pull requests**: none. The repository has no issue tracker that this analysis could reach, and the task names no GitHub project. Known problems come from the README's TODO list, the project notes and the old bug list in the history.
