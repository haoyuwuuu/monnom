# Analysis Report: the MonNom runtime (`nom`)

| | |
|---|---|
| Target | `/data/workspace/monnom/sourcecode/Runtime`, branch `sync`, commit `fd223bca` (2026-12-17) |
| Analysis | 2026-12-20 and 2026-12-21. Nothing in the repository was changed |
| Companion files | [`modeling-brief.md`](modeling-brief.md): the result, to work from. [`defect-ledger.json`](defect-ledger.json): the defect rows |

This report is the audit trail behind the brief: what was read, what was run, which suspicions were dropped and why. Use it to check a row of the ledger, or to see whether a suspicion has already been examined.

Paths are relative to `sourcecode/Runtime/`. `../TypeChecker/` is `sourcecode/TypeChecker/`, part of the compiler `nomc`. "Both modes" means without flags and with `--trans`. D-n, MC-n and Scenario n are those of the brief. An exit code above 128 is a signal: 132 illegal instruction, 134 abort, 136 arithmetic error, 139 segmentation fault.

Words with a fixed meaning:

| Word | Meaning here |
|---|---|
| Reproduced | A program showed the wrong behaviour in a run of the installed build during this analysis. Bug Confirmation still has to judge the row |
| By reading | The code was followed from the trigger to the effect, and no program was run |
| Not ruled out | Reading found a possible effect and no proof for or against it |
| Excluded | A suspicion that the code or a run refuted (§ 5.1 and § 7) |
| Historical | Fixed in an earlier commit (§ 4). These are reference material, not new findings |

---

## 1. Summary

- The ledger has **68 rows**: 54 were seen in runs, 11 rest on reading, 3 could not be ruled out. 12 rows belong to a Scenario of the brief, 56 go to Bug Confirmation alone. 4 of the 68 (D-65 to D-68) are known and left open by the project.
- **Most serious**: programs that `nomc` accepts and that print a wrong value, or crash, in both modes.
  - D-1: the result of a `this` method is not checked when the object has been cast to more than one interface.
  - D-4, D-5, D-6: two different generic types count as the same type.
  - D-7, D-8: a record field holds a value that does not have the field's type.
  - D-38: it is known that the runtime does not check the bound of a type argument. New is the effect: the wrong method can run, and its `String` is used as an `Int`.
- **The two modes differ** in five cases, although the tests of the project require equal output (D-10, D-2, D-7, D-8, D-14; § 5.6).
- **No defect was found in the IMT transitions themselves**: graph, shared descriptors, start descriptor, freezing. Their argument holds by reading and in all runs, but it depends on the order of steps of several objects. That is why they are Scenario 1 and Scenario 2 of the brief. One part next to them is broken: captured variables can be written from outside (D-12).
- **History**: 55 of the 102 commits that touch the runtime fix a defect of the runtime. Only 24 of them say so with a usual word such as "fix", "bug" or "crash", so a search for such words would have missed more than half.

---

## 2. Scope and method

### 2.1 Target and category

The analysis covers all folders of the runtime except the bundled `pugixml`. Of the compiler it covers the parts that the runtime relies on: the bytecode writer, class definitions, record literals, constructors, captured variables and calls. The category is B (concurrent, lock-free, runtime). The reasons and the concurrency model are in § 1 of the brief.

The task gave no GitHub project and no reference algorithm. The runtime's base mode served as the reference for `--trans`.

### 2.2 Who read what

Thirteen readers (agents) worked in parallel, each on one part, and reported findings, refuted suspicions, contracts and open questions. I then checked every finding myself (§ 2.3). "Programs" counts the MonNom programs that were written or taken from the old records and run.

| Reader | Part | Programs |
|---|---|---|
| H1 | Commits of December 2026 | 38 |
| H2 | Commits of October 2026 | 53 |
| H3 | Commits of November 2026, other branches | 0 |
| H4 | Commits up to September 2026 | 8 |
| H5 | Old bug lists, bug folders, recorded tests | 152 |
| D1 | IMT transitions, call-tags, shared descriptors | 0 |
| D2 | Casts and run-time types | 17 |
| D3 | Records, fields, freezing, dictionaries | 70 |
| D4 | Call instructions and dispatch | 123 |
| D5 | Classes, interfaces, generics | 15 |
| D6 | Values, operators, built-in classes | 37 |
| D7 | Memory, JIT, options, statistics | 6 |
| D8 | Bytecode reader, manifest, loader, constants | 9 |
| Check | Findings of all readers, then short programs for the rows (Appendix A) | 133 |
| **Sum** | | **661** |

### 2.3 How a finding was checked

1. Open the cited lines and follow the code from the trigger to the effect, including the checks on the way that could prevent it.
2. Write a program, compile it with `nomc`, and run it in both modes. Each wrong result has a control program that differs in one point and behaves correctly, where such a program exists.
3. If no program reaches the effect, keep the row only with its status "by reading" or "not ruled out" and say what is missing (§ 5.8).
4. If the code or a run refutes it, record it in § 5.1 or § 7.
5. At the end, run every program of Appendix A again in a fresh folder. The outputs in the appendix are from that run.

All runs were in a scratch folder. The benchmark scripts were not used, because they delete measured runs.

### 2.4 The binary

The installed `nom` is a build of the analysed sources: all 162 object files were compiled again and are byte-identical to those of the build. `nomc` is newer than its sources.

### 2.5 Coverage in numbers

| What | Number |
|---|---|
| Commits on all branches | 171, of which 141 on `sync` |
| Commits that change files of the runtime | 102 |
| of these: read as a full diff | 98 |
| of these: compared token by token | 1 (`91c029c9`, which reformatted and moved 336 files; 4 of them differ in meaning) |
| of these: not read | 3 (§ 9) |
| Commits whose message has a bug keyword | 43, of which 26 touch the runtime |
| Commits that fix a runtime defect (§ 4.2) | 55 |
| Commits that only fix the compiler, the generator or the parser | 10 (§ 4.7) |
| Issues and pull requests | 0 collected, 0 read: none can be reached (§ 4.8) |
| Old bug records read | 38 entries of the former `BUGS.md`, and the bug folders 1027, 1030, 1031, 1101, 1102 and 1216 |
| Recorded tests run again | 48, and the 8 function tests in both modes |
| Source lines | 42,116 in 341 files, all folders read (§ 3) |
| Programs run | 661 |
| Ledger rows | 68: 54 reproduced, 11 by reading, 3 not ruled out |
| Suspicions excluded (§ 5.1 and § 7) | 53 |

---

## 3. Structure of the runtime

The state, the steps of a call and the difference between the modes are in § 1.1 to § 1.3 of the brief. This table shows the size of each folder and who read it.

| Folder | Files | Lines | Read by |
|---|---|---|---|
| root folder | 1 | 250 | D7, D8 |
| `Common/` | 30 | 3,069 | D6, D7 |
| `FileSystem/` | 7 | 135 | D8 |
| `IR/` | 31 | 3,747 | D3, D4, D8 |
| `IR/CallTags/` | 6 | 828 | D1, D2 |
| `IR/Callables/` | 16 | 2,413 | D4, D5 |
| `IR/Data/` | 15 | 4,536 | D3, D4, D5 |
| `IR/Types/` | 15 | 2,310 | D2, D5 |
| `Instructions/` | 62 | 5,070 | D4, D6 |
| `Library/` | 34 | 2,535 | D6 |
| `Parse/` | 21 | 2,021 | D8 |
| `Runtime/` | 12 | 1,575 | D2, D7 |
| `Runtime/Config/` | 3 | 326 | D7 |
| `Runtime/IMT/` | 10 | 1,760 | D1 |
| `Runtime/Memory/` | 10 | 242 | D7 |
| `Runtime/Statistics/` | 4 | 1,252 | D7 |
| `Runtime/Typing/` | 10 | 2,449 | D2, D5 |
| `RuntimeData/` | 54 | 7,598 | D3, D4, D7 |
| **Sum** | 341 | 42,116 | |

The protocol that the brief models is in 29 `.cpp` files with 12,865 lines. They are listed in § 7 of the brief.

The sources have 23 `TODO` comments. Three of them mark the unfinished signature check of `--dolambdasigchecks` (D-68). Four are about memory that is never freed for constants, which live as long as the process. The others mark functions without a caller (for example the run-time disjointness test in `Runtime/Typing/RTDisjointness.cpp:38-40`), texts of errors, and cases that `nomc` rejects before, such as several constructors.

---

## 4. Bug archaeology

Everything in this section is **historical**: fixed before this analysis. It shows which places and mechanisms deserve attention now.

### 4.1 Coverage by month

| Month | Commits | Of these on the runtime | Fixes of a runtime defect |
|---|---|---|---|
| 2021-07 | 23 | 5 | 1 |
| 2021-08 | 5 | 5 | 2 |
| 2021-09 | 24 | 8 | 6 |
| 2021-12 | 1 | 0 | 0 |
| 2024-05 | 2 | 2 | 1 |
| 2026-08 | 1 | 1 | 0 |
| 2026-09 | 19 | 18 | 3 |
| 2026-10 | 51 | 32 | 23 |
| 2026-11 | 15 | 12 | 3 |
| 2026-12 | 30 | 19 | 16 |
| **Sum** | **171** | **102** | **55** |

The runtime was a prototype in 2021 and 2024. `--trans` was built from September to November 2026. December 2026 fixed generic code.

### 4.2 The fixes

Severity: *Critical* means a wrong result or damaged memory without an error. *High* means a crash, an abort, or a correct program that is rejected. *Medium* means a rare case, a measurement or the configuration. *Low* means portability, statistics or unused code. "See" names the Scenario that uses the commit, or a ledger row that is connected with it.

| Commit | Date | Message | Root cause | Mechanism | Component | Severity | See |
|---|---|---|---|---|---|---|---|
| `83f32ac4` | 2021-07-22 | fixed casting stats and unified unboxing calls | Two copies of the unboxing code had drifted apart, and cast times were summed with an integer division. The merge of the copies inverted a check and used the `Int` descriptor for `Float` | representation | Value conversion, statistics | Low | repaired by `6ab77a44` |
| `e4da1a90` | 2021-08-29 | Fixed varargs paramter count in NomPartialApplication | Three argument slots were hard-coded | argument position | Partial application | Low | unused code now |
| `bb651ac3` | 2021-08-29 | more PartialApplication fixes | The index of a parameter type was off by one | argument position | Partial application | Low | unused code now |
| `9ffe41f5` | 2021-09-12 | Working casts, optimization would be good | The environment of a lambda did not skip the receiver, so the first argument was the receiver. Also: missing argument casts, record call-tags without the arity in their name, a wrong allocation size | argument position | Lambdas, casts, call-tags | Critical | — |
| `7453deb7` | 2021-09-13 | Field access fixes | Reading and writing a field by name only worked for class objects; a cast instruction returned the value before the cast | missing case | Fields | High | — |
| `176bea79` | 2021-09-14 | More casting fixes | Cast functions did not handle packed numbers, and a list of cast types ended in `UNIMPLEMENTED!` | missing case | Casts | High | Scenario 3 |
| `6ab77a44` | 2021-09-18 | Better primitive representations | Repaired the two mistakes of `83f32ac4`. The same commit introduced D-23 | representation | Value conversion | Critical | D-23 |
| `80231061` | 2021-09-19 | Updated Benchmarking | The offset of the fields in the dispatch list of a record was computed with the wrong type, since `65918e56` | layout | Records | High | § 4.5 |
| `923fa8e8` | 2021-09-20 | Initial commit - part 2 | Code that only MSVC accepts | portability | Build | Low | — |
| `ad632f00` | 2024-05-04 | updated oopsla-release to work on 2024 ubuntu 22 | Missing includes (`f2969ea9` is the same change on `main`) | portability | Build | Low | — |
| `854c99fa` | 2026-09-16 | re-added dictionary usage | Reading or writing an undeclared field of a record did nothing and returned a dummy value (`f8cc26cc` is the same change on `dev`) | missing case | Records, dictionaries | Critical | — |
| `cf52a667` | 2026-09-25 | 12 | The IMT array was loaded instead of addressed | layout | Descriptors | High | — |
| `b6b5edba` | 2026-09-28 | 15 | The prefix data of a call-tag pointed to an `llvm::Function` that is freed after the compilation | LLVM IR | Call-tags | High | — |
| `70603d03` | 2026-10-04 | 19 | The graph of a record was never stored, so every miss made a new one, and nodes were looked up by the address of the call-tag instead of the entry | shared state | IMT transitions | High | Scenario 1 |
| `35fba780` | 2026-10-12 | 21 | New nodes went into a copy of the list, a known transition returned the node instead of its entry, and a size difference was unsigned | shared state | IMT transitions | High | Scenario 1 |
| `4d961c09` | 2026-10-13 | 23 | Alias symbols were defined in several JIT modules; the descriptor was a constant although its table was patched; an entry expected packed arguments | LLVM IR | IMT transitions | High | Scenario 1 |
| `68e4d949` | 2026-10-20 | some minor changes | The flag for warm-up rounds was a `static` in a header, one copy per file, so the output of warm-up rounds was printed (a regression of `91c029c9`) | shared state | Configuration | Medium | D-45 |
| `c31ca4e8` | 2026-10-20 | Add dictionary lookup && add NomRecord field in RTVTable | An unknown field name on a record ended in `UNIMPLEMENTED`; a dictionary read returned the address instead of the value; the slot load was invariant under `--trans` | missing case | Records, IMT lookup | High | Scenario 1 |
| `155e0614` | 2026-10-20 | Call IMT Transition in fallacked RCT | Reading an unknown field of a record returned a dummy value. The same commit switched off the cast of reference results under `--trans` | missing case | Records, call-tags | High | Scenario 3 |
| `360d9a45` | 2026-10-21 | wrap integer ret-value as REFTYPE & add check when assign to a declared function | A lambda returned a raw number where a pointer is expected; a dictionary field could shadow a record method | representation | Lambdas, fields | Critical | Scenario 2 |
| `1c79d3f8` | 2026-10-21 | Allows to call overwritten lambda fields | The value of a field was used as an object without a test for null and packed numbers; a field that had been written could not be called | missing check | Lookup | High | Scenarios 2, 6 |
| `375f8d17` | 2026-10-22 | Fix unpack first argument corner case | The interface call-tag packed the first argument one position too far | argument position | Call-tags | Critical | Scenario 6 |
| `c69b1b75` | 2026-10-22 | check whether a lambda field is invoke as an interface method before for interface call … | A field could be replaced after a call through an interface had used it | missing check | Fields | Critical | Scenario 2 |
| `39771698` | 2026-10-23 | Add dictionary for loaded class | Objects of program classes had no dictionary for undeclared fields | missing case | Classes | High | D-21 |
| `46ee7c50` | 2026-10-27 | R7+R8+R9 add/fix binary/unary operations R10+R11 add string concat & make GC scans … | Bit operations, shifts and powers gave undefined values, and the unary minus was wrong; strings were in memory that the collector does not scan | missing case | Operators, strings | Critical | — |
| `7d4f1fdd` | 2026-10-27 | R6 all the arguments in lambda are referred by POINTERTYPE this change unpacks … | The body of a lambda ignored the result of its argument casts, so primitive arguments were pointers | representation | Lambdas | Critical | Scenario 6 |
| `ccb4f565` | 2026-10-27 | R1+R2+R3 fix wrong argument placement in varargs array update alignment to byte + make … | The array in the last slot was addressed with the wrong type and alignment, and lambda bodies ignored it | argument position | Calls | Critical | Scenario 6 |
| `5a9d1b4e` | 2026-10-28 | R4+R5+R12 some change boolean float and loader | `Bool` arguments were not packed; the comparison of an `Int` and a `Float` used the wrong operand; the loader kept a pointer to the caller's string | representation | Operators, loader | Critical | — |
| `74414dd3` | 2026-10-28 | R13+R14 fix generic type resolution | Argument types were resolved in the callee's context; the check of inherited return types was a TODO; a loop did not advance | type variables | Generic methods | High | Scenarios 3, 4 |
| `ab583c94` | 2026-10-28 | G1 fix generic instance methods | Type arguments of generic instance methods were treated as value arguments | type variables | Generic methods | High | Scenario 4 |
| `7f598e05` | 2026-10-28 | K11 add ToString for bool & String; update tests | A raw `Bool` was packed as an `Int` | representation | Value conversion | Critical | — |
| `9a0fa38f` | 2026-10-29 | K1+K12 add multi-imposition & call class method in lambda without Cls-Name | A second cast to an unrelated interface was not implemented | missing case | Casts | High | Scenario 3 |
| `3c9fab6d` | 2026-10-29 | B1+G1+U2 fix record allocation function where the size of RecordHeader wrong miss one … | The allocation size of a record left out the written tags, so the constructor wrote past the object. Two callers passed a `bool` as the number of fields since `65918e56`, which gives a wrong offset. Static initializers never ran | layout | Records | Critical | Scenario 5 |
| `fa63ff85` | 2026-10-29 | B4+S4 allow record invokable with 'this' method | A record with a `this` method could not be invoked | missing case | Records | High | Scenario 6 |
| `641c0a38` | 2026-10-31 | Fix all rest bugs in GTP base mode | The dispatcher of a record method did not cast its arguments; a captured variable of a method was not passed to the record | missing check | Records | Critical | Scenario 5, D-7 |
| `8214e890` | 2026-10-31 | Fix RE when enable transition | Results of typed invokes were not cast under `--trans`; the table of type instances was in memory that the collector could free | missing check | Call-tags | Critical | Scenario 3 |
| `47f9db09` | 2026-11-01 | Share imt arrary among record; copy when a new entry comes | The bridge wrote a new entry into the descriptor that all objects of the structure share | shared state | IMT transitions | High | Scenario 1 |
| `c149e52f` | 2026-11-02 | Move IMT compilation back to main thread to avoid thread-GC record transitted RTVTable … | The worker thread was registered with the collector, which locks its allocator for the whole run, so `--trans` ran with another collector setup than base mode | memory | IMT transitions | Medium | Scenario 1 |
| `e47a9eea` | 2026-11-02 | add checks back to new IMT entry to avoid redundant cast | Primitive results of compiled entries were not checked | missing check | IMT entries | Critical | Scenario 3 |
| `9b2e6e2c` | 2026-12-06 | fix: check before calling call-tag in Lambda & add doc for call-insts | The body of a lambda called every call-tag that it did not know, also the odd constants, which are no functions | missing check | Lambdas | High | Scenario 6 |
| `4c6fa6fc` | 2026-12-16 | Boehm allocator for NomString; compare vtable of oprands | The text of a string was only reachable from memory that the collector does not scan; boxed numbers were compared with the wrong descriptor | memory | Strings, operators | Critical | — |
| `97262fc7` | 2026-12-16 | declare raw invoke function on request | A method that creates an object of its own class asked for the invoke function before it existed | LLVM IR | Classes | High | Scenario 5 |
| `b8c4fc75` | 2026-12-16 | fix crash of a comparison passed to a constructor; add expected outputs | The raw result of a comparison was packed as an `Int` when it was passed to a constructor | representation | Constructors | High | D-15 |
| `f83269b1` | 2026-12-17 | allow type parameters on record methods | Record methods read their type arguments before the receiver, and calls passed placeholder types | type variables | Generic records | High | Scenario 4 |
| `145d545b` | 2026-12-17 | fix crash of a record that uses a type variable of the surrounding code | The type variables that a record captures were numbered like those of the surrounding code | type variables | Generic records | High | Scenario 4 |
| `fd9eca6f` | 2026-12-17 | fix wrong type for a type variable inside a lambda | A lambda got a placeholder instead of the actual type for a type variable of the surrounding code | type variables | Generic lambdas | High | Scenario 4 |
| `a753995f` | 2026-12-17 | fix crash of a call to a static method of a generic class | A static call of a generic class resolved its type arguments in the wrong context | type variables | Static calls | High | Scenario 4 |
| `2daef596` | 2026-12-17 | fix crash of a static call with a nested type variable | A type variable nested in a type argument of a static call was not instantiated | type variables | Static calls | High | Scenario 4 |
| `43b95f8b` | 2026-12-17 | fix use of an interface that extends a generic interface | An indirect super interface kept the type variables of the direct one | type variables | Interfaces | High | Scenario 4 |
| `b6ad12bc` | 2026-12-17 | fix crash of a generic method in a generic interface | The signature of a generic method of a generic interface was built without the method's own variables | type variables | Interfaces | High | Scenario 4 |
| `23d2d91a` | 2026-12-17 | fix abort of a cast from an unpacked Int, Float or Bool | A cast of an unpacked number kept the raw LLVM type, and a constant was treated as a call | representation | Casts | High | D-16 |
| `e5b16fcd` | 2026-12-17 | check the arguments of a lambda with typed parameters | Arguments of a lambda were labelled with the parameter type before the cast, so nothing was checked | missing check | Lambdas | Critical | Scenario 6 |
| `eede028c` | 2026-12-17 | fix abort in transition mode when a cast needs a class with strings | A string constant of one module was used in another one | LLVM IR | IMT entries | High | — |
| `cdfbf83e` | 2026-12-17 | reserve the stack space of calls and casts once per method call | Stack arrays were reserved at the call site, so a loop overflowed the stack | memory | Calls, casts | High | — |
| `c8bfab2e` | 2026-12-17 | fix the type argument check of casts to generic types | A cast compared only the first type argument, and resolved nested arguments in the wrong context | type variables | Casts | Critical | Scenario 4 |

Five commits look like fixes and are not counted, because the code before them did not have the fault:
- `802dae76` (2021-07-23) moves argument arrays from a shared instruction object to the stack. No wrong behaviour of the old code is known.
- `98f10cff` (2021-07-22) switches `NOMCC` from the C to the fast calling convention and sets it where it was missing.
- `89faad07` (2021-08-30) aligns descriptors for a later change and adds options.
- `65918e56` (2021-09-18) introduces the written tags.
- `3886d0bc` (2026-10-20) adds a lock for a background compiler that did not exist yet.

### 4.3 Mechanisms

Each fix is counted once, by its main mechanism. The last column lists the rows of the ledger in which the same mechanism is still at work.

| Mechanism | Meaning | Fixes | Since October 2026 | Rows with the same mechanism today |
|---|---|---|---|---|
| type variables | A type variable or type argument is read in the wrong context, or not compared | 10 | 10 | D-3 to D-6, D-13, D-14, D-38 |
| missing case | A case was not implemented, or returned a dummy value | 9 | 6 | D-21, D-35, D-68 |
| representation | A packed, boxed or raw value is handled as another form | 8 | 6 | D-13 to D-19, D-23, D-26 |
| missing check | A check or a cast is missing, or wrong, on one of several paths | 7 | 7 | D-1, D-7, D-12 |
| argument position | An argument or parameter is taken from a wrong position | 5 | 2 | none |
| LLVM IR | Linkage, module, calling convention or order of generated functions | 4 | 3 | D-22, D-36, D-41, D-43, D-53, D-58 |
| shared state | State is shared or kept in the wrong place | 4 | 4 | D-6, D-45 |
| layout | Size, alignment or address of an object or a descriptor | 3 | 1 | D-42, D-55 |
| memory | Stack growth, and memory or threads that the collector must know about | 3 | 3 | D-62 |
| portability | Code that only one compiler accepts | 2 | 0 | D-67 |

What this says about the code today:

- **Type variables**: all ten fixes are from October and December 2026, and seven rows remain. The fixes repaired the context in which a type is read. The rows are about comparing types: pointer equality, `dyn` arguments, and disjointness with the variable left in. This is Scenario 4.
- **Missing checks**: the rule "check before use" is written out at each place that uses a value, so a new path can forget it. Scenarios 2, 3 and 6 each describe one such rule.
- **Representation**: a value has up to three forms (packed, boxed, raw), and each consumer converts on its own. The rows D-13 to D-19 are all of this kind. They need no model, because one program shows each of them.
- **Shared state**: three of the four fixes concern the transition graph and the descriptors (Scenario 1), the fourth the warm-up flag.

### 4.4 Hotspots

Files by the number of the 55 fix commits that change them. File names are those of today; older commits used a flat folder.

| File | Fix commits | Since October 2026 |
|---|---|---|
| `IR/Data/NomRecord.cpp` | 14 | 10 |
| `IR/CallTags/NomInterfaceCallTag.cpp` | 11 | 8 |
| `IR/Data/NomClass.cpp` | 10 | 7 |
| `IR/CallTags/NomRecordCallTag.cpp` | 9 | 6 |
| `Runtime/IMT/NomVMIMTInterface.cpp` | 8 | 6 |
| `RuntimeData/VTables/RTVTable.cpp` | 8 | 5 |
| `Runtime/Typing/RTCast.cpp` | 8 | 3 |
| `IR/Data/NomInterface.cpp` | 7 | 6 |
| `RuntimeData/Headers/RecordHeader.cpp` | 7 | 5 |
| `Instructions/CallCheckedInstanceMethod.cpp` | 6 | 5 |
| `IR/Data/NomLambda.cpp` | 6 | 5 |
| `IR/Types/NomClassType.cpp` | 6 | 3 |
| `Runtime/IMT/NomIMTUtils.cpp` | 5 | 5 |
| `Instructions/CallDispatchBestMethod.cpp` | 5 | 3 |
| `Runtime/NomVMInterface.cpp` | 5 | 3 |

13 of these 15 files are in the file list of § 7 of the brief. The other two are `IR/Types/NomClassType.cpp`, the types of Scenario 4, and `Runtime/NomVMInterface.cpp`, the functions that allocate.

### 4.5 Commits that introduced a defect

| Commit | What it introduced | Repaired by |
|---|---|---|
| `83f32ac4` (2021-07-22) | Inverted a check while two copies of the unboxing code were merged | `6ab77a44` (2021-09-18) |
| `89faad07` (2021-08-30) | The caller of the return-type check function got `NOMCC`, the function did not | open: D-53 |
| `6ab77a44` (2021-09-18) | The sign of `-0.0` is lost | open: D-23 |
| `65918e56` (2021-09-18) | The offset of record fields in the dispatch list was computed with a wrong type | `80231061` (2021-09-19) |
| `65918e56` | Two callers passed a `bool` where the number of fields is expected, so fields lay at a wrong offset | `3c9fab6d` (2026-10-29) |
| `65918e56` | Methods without a name are missing in the table from which the check function is built | open: D-1 |
| `91c029c9` (2026-08-26) | The warm-up flag moved to a header as a `static`, one copy per file | `68e4d949` (2026-10-20) |
| `70603d03` (2026-10-04), `e3b6f7bc` (2026-10-02) | New nodes went into a copy of the list; a known transition returned the node instead of its entry | `35fba780` (2026-10-12) |
| `155e0614` (2026-10-20) | `--trans` no longer cast results that are references | `8214e890` (2026-10-31), `e47a9eea` (2026-11-02) |
| `a33ec7b3` (2026-10-30) | Placeholders and late writes of record fields | open: D-8 |

### 4.6 Old bug records and recorded tests

- The former list `BUGS.md` (38 entries, removed in the meantime) was read in its last version. Its open entry on `ERROR` with a `dyn` value is D-34.
- The bug folder 1027 (12 programs) was read and run. The folders 1030, 1031, 1101 and 1102 were read; their notes say that everything in them is fixed. The folder 1216 (3 programs) was read and run. One of its programs needs class inheritance, which the project does not support (D-65).
- 48 recorded tests were run again: 43 pass. The other five are class inheritance, `ArrayList<T?>` in a generic class, `if (x : T)`, `ifobj`, and a cast from `T?` to `T`. The last three do not pass `nomc`. All five are known to the project (D-65, D-66 and the old bug list).
- The 8 function tests in `experiments/monnom/function` pass in both modes.

### 4.7 Other branches, and fixes outside the runtime

- Ten commits fix only the compiler (`227b6fcb`, `caee6654`, `1c8ec207`, `04fedc54`) or the generator and the parser (`e339e4e2`, `c64b5b24`, `22ee9783`, `090d1889`, `c24c7e9a`, `2c9dbe9d`).
- The branch for the background compiler is merged, and the background compiler is switched off. The branch that counts loads (`a4dfc1ac`) only adds instrumentation. `perf` (`b353976c`) and the release branch (`ad833ae1`) each have one commit that is not in `sync`, a temporary test program.
- `origin/main` has 3 commits and `origin/dev` 24 commits that are in `sync` in another form. No fix is missing on `sync`.

### 4.8 Issues and pull requests

None were collected. The task names no GitHub project, and no issue tracker could be reached. Known problems were taken from the TODO list in `README.md`, the project notes and the old bug records.

---

## 5. Findings

The ledger has the location, trigger, wrong behaviour and evidence of each row. This section adds what does not fit there: how the parts work together, the control programs, the variants that were tried, and where the evidence ends. The programs named like `D-1b` are in Appendix A.

### 5.1 Scenario 1: transitions over shared descriptors

No row. Each of these suspicions was followed through the code and refuted:

| Suspicion | Why it does not happen | Lines |
|---|---|---|
| An object gets a lambda entry without the check and the freeze of its own field | An object moves only by the tag that it has just dispatched itself. The lookup checks and freezes the field before the bridge runs | `IR/CallTags/NomRecordCallTag.cpp:143-163`, `RuntimeData/VTables/RTVTable.cpp:447-449` |
| The start descriptor holds a lambda entry, so a new object skips the check | It advances only from itself, and only when the target is a record method. The kind of a target is fixed per structure and name | `Runtime/IMT/NomVMIMTInterface.cpp:97-105` |
| The constructor takes an old start descriptor | It loads it after all initial values are known. An old one would only cost a fallback | `RuntimeData/Headers/RecordHeader.cpp:176-200` |
| `GetIMTNode` throws on the first fallback of a slot | The first use of a slot makes the root node from the entry that is there | `Runtime/IMT/NomIMTransition.cpp:84-91` |
| A slot gets two nodes with the same tags, or an edge is missing | Every new node is compared with all nodes of its slot | `Runtime/IMT/NomIMTransition.cpp:126-156` |
| An entry packs the caller's argument array in place, and somebody reads it again | Entries pack only in the branch that matched, which returns. The caller does not read the array after the call | `Runtime/IMT/NomIMTUtils.cpp:299-323, 384-392`, `Instructions/CallCheckedInstanceMethod.cpp:299-301` |
| A nested call moves the object and the running call continues with the wrong entry | After the load of the slot the running call uses only the receiver, the tag, the arguments and the result | `IR/CallTags/NomRecordCallTag.cpp:141-176` |
| A descriptor, node or entry of a warm-up round points to something that was freed | Descriptors live as long as the process and hold no pointer into the collector's heap. A type made at run time is never built into an entry | `RuntimeData/VTables/RTRecord.cpp:36-45`, `Runtime/IMT/NomIMTResultCast.cpp:88-97` |

Runs that agree with this: the function tests `imttransition`, `imtshare` and `imtlambda`, nested interface calls on one object and one slot (also with `--imtsize 1`), and 58 programs on records and fields in both modes.

Each line above depends on facts from another line, and no test covers more than a few orders of steps. MC-1 to MC-5 and MC-14 of the brief ask a model checker for all orders.

### 5.2 Scenario 2: frozen fields

The write paths for fields of records. Every path tests the frozen mark, except the construction:

| Path | Casts the value | Tests the mark |
|---|---|---|
| Construction, `RuntimeData/Headers/RecordHeader.cpp:180-184` | no: D-7 | not needed, the object is new |
| By name, declared field, `IR/Data/NomRecord.cpp:310-324`, then `IR/NomField.cpp:270-297` | yes | yes |
| By name, dictionary field, `IR/Data/NomRecord.cpp:342-350` | not needed, the field is `dyn` | yes |
| By name, name of a record method, `IR/Data/NomRecord.cpp:326-328` | — | ends with an error; gap: D-12c |
| `this.f = v` in a record method, `Instructions/WriteFieldInstruction.cpp:68-76` | yes | yes |
| The same for an undeclared field or a field whose type has type variables, `Instructions/WriteFieldInstruction.cpp:79` | as by name | as by name |
| Writes in a lambda that captured the record; late initializers, `../TypeChecker/CodeTransformer.cs:959-980` | as by name | as by name |

Only the lookup of the record call-tag sets a mark (`IR/CallTags/NomRecordCallTag.cpp:143-146`). It freezes before it checks whether the value can be called. That cannot be seen, because a failed check ends the process. Dynamic calls, typed invokes, casts and compiled entries never freeze.

**D-12** is a gap that this table does not show. A captured variable is an ordinary field with the name of the variable, so code outside the record can use it:
- D-12a overwrites it from outside: 42 becomes 101.
- D-12b adds a field of the same name with another type: the program ends with `Cast failed!`.
- D-12c has a captured variable with the name of a method. The test that protects method names then does not apply: the write succeeds, calls still go to the method, and reads give the captured value. The second half of D-12c is the control.
- Inside the record, `this.extra` reads the captured variable `extra`, against the comment at `../TypeChecker/StructTransformEnvironment.cs:435-438`.

### 5.3 Scenario 3: cast data and result casts

**D-1**, step by step:
1. With lambda optimization (the default), a method without a name gets no entry in the method table of its interface (`IR/Data/NomInterface.cpp:76-83`).
2. The check function of an interface, `NOM_RT_CRT_<interface>`, is a chain of comparisons over this table (`:665-771`). A tag that it does not know means "nothing to check".
3. The interface call-tag casts the result itself only if the cast data is exactly its own interface (`IR/CallTags/NomInterfaceCallTag.cpp:350-374`). For another interface (`:376-438`) and for a list (`:441-496`) it relies on the check functions.
4. So nothing is cast. The caller takes the value for the declared type, and `UnpackInt` skips its own test because the value is labelled `Int` (`Common/TypeOperations.cpp:297`).

Variants that were run: a lambda and a record with a `this` method; two unrelated interfaces and a sub-interface; results of type `Int` and of an interface type. Controls: D-1b (one direct cast) and `--nolambdaopt` (unnamed methods are in the table) both end with `Cast failed!`. Interfaces with *named* methods are not affected.

**D-2** needs a value of an interface type without cast data, and D-1 is the only known source of such values. D-2a shows a difference between the modes: the first record makes an entry whose return type is closed, and this entry never reads the cast data of the second one. D-2b, without the first record, crashes in both modes. MC-9 asks for other sources.

### 5.4 Scenario 4: identity of run-time types

| Row | Variants that were run | Controls |
|---|---|---|
| D-3 | The cast in a class, a static method, a field, and through `ArrayList<T>`. The debugger shows a jump to address 0 in two of them | The same cast with a type that the source names works (first line of D-3) |
| D-4 | `Q<String>` against `Q<Int>` | 8 programs: other bindings, a class that does not implement the interface with its own variable, and casts outside the class. All correct |
| D-5 | `Box<dyn>` and `ArrayList<dyn>`, writes in both directions | A cast to `IBox<dyn>` and a cast of `Box<dyn>` to `Box<Int>` are rejected |
| D-6 | Class names with equal hashes, and two instantiations in which the arguments are swapped. The hash is the name's hash plus 31 times the hash of the arguments (`IR/Types/NomClassType.cpp:253-256`), so a swap across a nested type gives the same number | Names with another hash, and the same program without the first instantiation. Both correct. 2,000 recursion levels made 2,000 objects for one type |

### 5.5 Scenario 5: declared field types and the construction window

**D-7**: what typed code sees when a `dyn` value goes into a declared field of a record literal:

| Field type | Value | Read as |
|---|---|---|
| `Int` | `String` | the address of the text object |
| `Int` | `Float`, and the reverse | the other number's bits |
| `Int` | `null` | 0 |
| class `A` | object of class `B` | fields of `B` at the positions of `A` |
| `ArrayList<Int>` | `ArrayList<dyn>` with a `String` | an address |
| `String`, `Bool` | `Int` | exit 139 |
| interface | a class without it | `Cast failed!`, which is correct |

Whether a value is checked depends on its position. A value that refers to the record is written later, by name, and that write casts (§ 5.2). A value that does not is passed to the constructor and is not cast.

**D-8** was run for seven kinds of fields. **D-9** was run with a class-typed field. Inside a class constructor the fields are local variables, and the writes to the object come after all statements of the body (`../TypeChecker/CodeTransformEnvironment.cs:1335-1425`). So a method that the constructor calls sees an unwritten field even if the assignment stands earlier in the text.

### 5.6 The five differences between the modes

| Row | Program | Base mode | `--trans` | Right is |
|---|---|---|---|---|
| D-10 | D-10 | message on stdout, exit 1 | message on stderr, exit 134 | base mode |
| D-2 | D-2a | exit 139 | the right result, 30 | `--trans` |
| D-7 | D-7b | `Cast failed!` | the `Int` passes as a `String`, then exit 139 | base mode, but the cast should fail earlier |
| D-8 | D-8b | `Cast failed!` | `null` passes as a `String`, exit 0 | neither: the field should not be readable yet |
| D-14 | D-14b | a correct value is rejected | accepted | `--trans` |

In D-7 and D-8 the cause is the shortcut of the compiled entries: if the method declares a subtype of the interface's return type, the entry does not cast the result (`Runtime/IMT/NomIMTResultCast.cpp:110-114`). That is right as long as fields hold values of their types. In D-2 and D-14 the entry does better than the generic cast of base mode: it needs no cast data for a closed type, and it was compiled for `T` = `Int`.

### 5.7 Rows outside the model: what else was run

Some of these variants ran in base mode only. The programs of Appendix A ran in both modes.

| Row | Variants and controls beyond the ledger |
|---|---|
| D-13, D-14 | `Cmp<Int>` and `Cmp<Float>`, a field of type `IComparable<T>`. An `Int` that is too large to be packed, and the non-generic `IComparable<Int>`, work. `T extends IComparable<T>` works |
| D-15 | A `dyn` value that holds `true`, 5, 2.5, a `String` or `null` on the left of `== (x < y)` aborts. The same values on the right, two comparisons, and a `Bool` parameter on either side work. So removing the type of a `Bool` parameter turns a working program into an abort |
| D-16 | A typed `Int`, and `dyn` values 5, 5.5, a large `Int`, `true`, a `String` and `null` |
| D-17 | 5, 5.5, `1 < 2` and `1 + 2` crash. Packed numbers that the code generator does not know, `true`, strings, `null` and records give a clean error |
| D-18, D-19 | 12 programs that read or write a field on a value that is no record |
| D-20 | `r.missing == null` is false. Arithmetic, a cast or a call on the value crashes, storing it in another field does not. A field that was set to `null` behaves correctly. A call `r.missing(3)` ends with a clean error |
| D-22 | `Range` with a range expression and `Object` fail. The same programs with the class renamed work |
| D-24 | `-o0` to `-o3`, and two programs. At `-o1` one of them prints 0 and the other a number that changes from run to run |
| D-37 | Read and write of a private field through `dyn` succeed; `nomc` rejects both on a typed receiver |
| D-38 | 25 programs in which the object's class has one other method, in an interface with another name each time. For two names (`ID` and `IQ`) this method lies in the slot of the called one and runs in its place (D-38b). With `--imtsize 1` it also runs for `IA` |
| D-48 | 160 runs with one changed byte each: 123 ended with exit 1, 19 with 134 and 18 with 139 (Appendix B) |

### 5.8 Rows that no run shows

| Row | Status | What would decide it |
|---|---|---|
| D-52 | By reading | A program with more class files than the limit of open files, and a file that cannot be read |
| D-53 | By reading | Nothing visible today, because the callers load the function from a descriptor. LLVM may remove a call with the wrong convention once it knows the callee |
| D-54 | By reading | A crash with the cast listing switched on, compared with the expected order |
| D-55 | By reading | Reading is enough: the collector rounds 16 bytes up, so the write stays in the object |
| D-56, D-57 | By reading | A type for which the two tests give different answers. None was found |
| D-58 | By reading | Another compiler or a sanitizer build |
| D-59 | By reading | A program in which the inline subtype test gets a type variable on the right (`Runtime/Typing/RTSubtyping.cpp:589-626`). The other callers are the second version of the cast (§ 7) and the signature check, and neither runs today |
| D-60 | By reading | A caller that passes an instance type. There is none today |
| D-61 | By reading | A run in which `malloc` fails |
| D-62 | Not ruled out | A run that collects often and uses a built-in generic interface whose return type has a nested type argument. Only methods of built-in interfaces take this path |
| D-63 | Not ruled out | The machine code of a function that calls itself and has a realigned frame |
| D-64 | Not ruled out | A loop in generic code that casts objects with different type arguments, compiled with and without the metadata |
| D-67 | Documented | A build with GCC. It was not repeated here |

---

## 6. Checked and correct

Areas that were examined and gave no row, beyond the exclusions in § 7:

- **All other ways from `dyn` to a type cast the value.** 40 programs end with the same error and exit 1 in both modes: arguments and results of static, instance, record and lambda calls; constructor arguments; writes to class, generic, static and record fields; `ArrayList.Add` and `Set`; results of interface calls on a method, a declared lambda and a dictionary lambda; conditions, operators and `++`.
- **Errors of calls** are clean and equal in both modes, except D-10: wrong arity on lambdas, lambda fields, `this` methods and class objects; missing methods on records, classes, lambdas and numbers; fields that cannot be called; `null` as the receiver.
- **Freezing**: a field that was called through an interface cannot be replaced between calls, in an argument, or inside the called lambda, also not by the same value.
- **Arguments**: three and four arguments, and type arguments together with values, arrive in the right order through `dyn`.
- **Nested calls** on one object and one slot give the same result in both modes, also with one slot for all methods.
- **Sub-interfaces** that narrow a return type, and interfaces with overloaded methods, give the same correct output in both modes.
- **Class IMTs**: each slot holds the named methods of all inherited interfaces. A slot with one method skips the tag comparison (`IR/Data/NomClass.cpp:969-1114`). This is safe as long as a class object reaches a typed interface call only after a successful cast. The one exception that was found is a type argument outside its bound (D-38).
- **Bytecode**: everything that `nomc` writes is read with the same width, order and count.

---

## 7. Excluded candidates

"Run" means that a program in both modes refuted the suspicion, "read" that the code does.

### Calls

| Suspicion | Why it is excluded | How |
|---|---|---|
| Two interface methods get the same call-tag | The key has the names of interface and method, the separated argument types and the return type (`IR/Callables/NomCallable.cpp:94-116`, `IR/CallTags/NomInterfaceCallTag.cpp:44-54`) | read |
| A typed invoke jumps through a raw-invoke pointer that was never written, because the cast to a sub-interface does not see an inherited `this` method | `nomc` copies inherited methods into the sub-interface (`../TypeChecker/ATDNamed.cs:128-152`). A record without `this` ends with `Cast failed!`, a lambda with a message about a non-functional interface | run |
| The raw-invoke pointer changes although it is read with invariant loads | Only constructors write it. The function that would replace it, `GenerateWriteRawInvokeCMPXCHG`, has no caller | read |
| The pair that a dynamic call keeps goes stale when the object moves | It holds a function and the receiver, no descriptor | read |
| Dispatch by name takes the first of several overloads | `nomc` rejects overloads in classes and records (`../TypeChecker/TDClass.cs:147-156, 198-215`, `../TypeChecker/CodeTransformer.cs:891-894`) and a field and a method with one name. For overloads in an interface, a program gives the right results | run |
| `null` as a receiver crashes | `null` is an object. A call of a method and an invoke end with a message, and a cast of `null` to an interface or a class ends with `Cast failed!`. `nomc` rejects `A a = null` | run |
| A field value that cannot be called crashes the call | `Int`, `Float`, `Bool`, `String`, `null` and records without `this`, in declared and dictionary fields, give a clean error | run |
| The argument index in lambda bodies is off by one | It follows the same slot rule as all receivers (`IR/Data/NomLambda.cpp:391-402`) | read |
| A `Bool` is passed as a raw bit | Only `Int` and `Float` have raw types in slots (`IR/Types/NomClassType.cpp:258-266`) | read |
| Remaining `alloca` calls grow the stack in loops | `GetLocalTypeArgumentArray` (`Common/CompileEnv.cpp:90-94`) has no caller. The others run once per call of their function (`IR/CallTags/NomInterfaceCallTag.cpp:383, 451`, `Runtime/Typing/RTSubtyping.cpp:435`, `Runtime/NomTypeRegistry.cpp:127-200`) | read |
| Partial application has wrong indices and dead branches | Nothing creates it (`IR/Callables/NomPartialApplication.cpp`) | read |

### Casts and types

| Suspicion | Why it is excluded | How |
|---|---|---|
| A cast that fails leaves a type in the cast data | The checks come before the write (`RuntimeData/Headers/StructuralValueHeader.cpp:260-282, 311-328`) | read |
| A type is lost when the cast data changes at the same time | The write is a CAS with a retry (`RuntimeData/Headers/StructuralValueHeader.cpp:28-59`), and one thread runs | read |
| Cast data is read with an invariant load | It is a plain acquire load (`RuntimeData/Headers/StructuralValueHeader.cpp:167-173`) | read |
| The result cast picks the wrong type of a list | It does not pick. It runs the check function of every type | read |
| A cast to a static type and to a type variable follow different rules | The second version of the cast (`RuntimeData/Headers/StructuralValueHeader.cpp:398-646`) has no caller | read |
| `--trans` skips the check of a sub-interface with a narrower return type | `PerfectOverrideMatch` always answers no (`IR/NomMethodTableEntry.cpp:14-17`), so every check is made | run |
| An entry compares a type address that was freed and used again | Only types that the source names are built into entries (`Runtime/IMT/NomIMTResultCast.cpp:88-97`) | read |
| The collector frees the map of run-time types | The map is registered as a root (`IR/Data/NomInterface.cpp:418-422`) | read |
| The lock of that map can block itself | The function called under the lock does not call back (`IR/Data/NomInterface.cpp:786-796`) | read |
| Writes by name drop the result of the cast (`IR/Data/NomRecord.cpp:318-322`, `IR/Data/NomClass.cpp:714`) | The cast itself ends the program when it fails | run |
| A constructor constant keeps the type arguments of its first use (`IR/NomConstants.cpp:199-207`) | No caller passes two different contexts for one constant | read |
| `Foo` and `Foo<T>` share a symbol | Names carry the number of type parameters (`Foo_0`, `Foo_1`) | read |

### Records, fields and memory

| Suspicion | Why it is excluded | How |
|---|---|---|
| `this` escapes from an initializer before the object has a descriptor | `nomc` moves such initializers behind the construction. 7 programs that read, write, cast and call in that window work. What remains is D-8 | run |
| Other initializers run on a half-built record | Their instruction lists are empty (`../TypeChecker/CodeTransformer.cs:839, 859`) | read |
| A dictionary field that is added later changes the target of a tag | Names of methods and declared fields are taken, and an invoked dictionary field is frozen | read |
| The key of a frozen mark collides with another key | Name numbers are dense from 1 (`IR/NomNameRepository.cpp:15-24`), so they never reach the top bit | read |
| A dictionary pointer goes stale | Only the store in the constructor is invariant, all loads are plain (`RuntimeData/Headers/RecordHeader.cpp:53`) | read |
| The collector does not see dictionaries | The table and its nodes are allocated with the collector's allocator | read |
| The allocation of a record is too small for its written tags | It matches the layout since `3c9fab6d` (`Runtime/NomVMInterface.cpp:142-155`) | read |
| A raw `Int` field of a class is called as a pointer | Such fields are not in the dispatch list (`IR/Data/NomClass.cpp:824-828`) | read |
| Dictionary fields of class objects are never frozen | Intended: class objects never reach the record call-tag (`IR/Data/NomClass.cpp:746-750`) | read |
| A collection frees a cast node while it is being added | It is on the stack until the CAS succeeded | read |
| `GetClassTypeAlloc` looks up one name and declares another (`Runtime/NomVMInterface.cpp:82-91`) | It has no caller | read |
| Functions kept in C++ statics are used in a second module (`RuntimeData/Headers/ObjectHeader.cpp:342-380`) | The code runs once, for the main module (`RuntimeData/RTModule.cpp:100`) | read |
| The JIT blocks itself under the context lock | The lock is recursive, and the casts are compiled before | read |

### Values, operators, loader

| Suspicion | Why it is excluded | How |
|---|---|---|
| Packed numbers have a wrong range or sign | -2^61 to 2^61-1, and both forms are handled (`Common/TypeOperations.cpp:214-349`) | read |
| A record is not equal to itself after it moved, because `==` compares descriptors (`Instructions/BinOpInstruction.cpp:170`) | The object pointers are compared first. The descriptors only tell boxed `Int` and `Float` apart | read |
| Shifts by 64 and more are undefined | The amount is masked with 63 (`Instructions/BinOpInstruction.cpp:1412-1422`) | read |
| `&&` and `\|\|` evaluate both sides | They are compiled to branches (`../TypeChecker/CodeTransformer.cs:381-384`) | read |
| The text of a large `Float` overflows its buffer | `snprintf` stops at the size. D-32 is the cut text | read |
| A reference is unpacked to a `Bool` with `UnpackFloat` (`Common/TypeOperations.cpp:184-186`) | No type of the language has the raw type `i1`, so no call asks for it | read |
| Constants are used before they are defined | The writer emits what a constant needs first | read |
| Lambdas or records of two files get the same number | Constants are numbered for the whole process | read |
| Names outside ASCII are cut to equal strings | The lexer accepts only ASCII names | read |

---

## 8. Notes that are not defects

- **Project notes.** Three statements do not agree with the code, and no others were found. `Runtime/IMT/CLAUDE.md:92` says that the arity error looks the same in every mode (D-10 shows that it does not). Line 99 says that the lambda branch packs a copy of the arguments. The code packs the arguments that lie in the caller's array in place (`Runtime/IMT/NomIMTUtils.cpp:214-230`), which is harmless (§ 5.1). `README.md:146` says that `Box<INum>` and `Box<dyn>` do not match at run time (D-5 shows a direction in which they do).
- **Stale comments.** `experiments/monnom/function/imttransition/Main.mn:10` expects 2 graph transitions, and `-s` reports 0; the program's output is right. `Runtime/IMT/NomIMTAsyncCompiler.h:17`, `IR/Data/NomRecord.cpp:101`, `RuntimeData/VTables/RTVTable.cpp:91-94` and `Runtime/NomJIT.h:78-85` describe the former background compiler, or slots that are patched in place.
- **Leftovers of the background compiler.** `Runtime/IMT/NomIMTAsyncCompiler.cpp` is still compiled, `ShutdownIMTCompiler` is called and does nothing (`Runtime.cpp:248`), and the context lock is still taken. If the background compiler comes back, entries that are *pending* need a place in the model.
- **Growth by design.** `k` tags that share a slot can lead to 2^k nodes, and different orders of first calls lead to separate descriptors with equal content. Nothing of this is freed. MC-5 asks for the bound.
- **Freezing depends on annotations.** A call through `dyn` does not freeze a field, the same call through an interface does. A later write succeeds or fails depending on a type annotation. This is intended (MC-15).
- **Project tool.** `nomproj adddep` writes the parts of a version as separate attributes, and the reader of project files expects one. So `nomc` aborts on the project file that `nomproj adddep` has changed (seen in a run).
- **An assertion that never runs.** `RTSubstStackValue` asserts in its destructor that it was released (`Runtime/Typing/RTSubstStack.cpp:62`). The release build removes assertions.

---

## 9. Limitations

- **Issues and pull requests**: none could be reached (§ 4.8).
- **Commits**: 3 runtime commits were not read as diffs: the initial import `5e995b06` (only looked up at single places), `c4dc5711` (2021-08-28) and `55591b64` (2021-09-12). Their code is covered as far as it still exists, because the present sources were read. The 69 commits that do not touch the runtime are known by title and file list, except the ten fixes of § 4.7, of which two were read in part.
- **Reading**: the readers read their folders, not every line of the compiler. Of the C# sources only the parts named in § 2.1 were read.
- **One platform**: x86-64 Linux, one release build with clang-12.
- **Options**: single runs with `--imtsize 1`, `--nolambdaopt`, `-o0` to `-o3`, `-w2`, `-f3`, `--alwayscheckcalltags` and `--dolambdasigchecks`. Combinations, and `--varargscount`, were not run.
- **Collector**: no run that forces many collections. D-62 needs one.
- **Severity and order of repair** of the ledger rows are not judged here. That is the task of Bug Confirmation.
- **Performance** was not measured.

---

## Appendix A: One program per reproduced row

Each program is a file `Main.mn`. The commands, with the tools of the repository on the path:

```bash
nomproj create T "*.mn"; nomproj setmain T Main
nomc -p . --project T
nom -p . T              # base mode
nom -p . --trans T      # transition mode
```

The outputs are from one run of all programs at the end of the analysis. `<address>` stands for a number that changes from run to run. Long output of the LLVM verifier is cut. The line of dashes that the runtime prints after an error message, and repeated blank lines, are left out. An exit code above 128 means that a signal ended the process: 139 is a segmentation fault, 134 an abort, 132 an illegal instruction and 136 a floating-point exception. Rows without a program here are in Appendix B, or have no program (§ 5.8). D-43 and D-44 use one program, and so do D-51 and D-66.

### D-1a: a `String` becomes an `Int`

```text
interface IntFn { fun this(Int x) : Int; }
interface StrFn { fun this(Int x) : String; }
class Main
{
	public static fun Main() : Void
	{
		dyn f = (Int x) => "a string";
		IntFn i = f;
		StrFn s = f;
		Int r = i(1);
		"Int result: ".Print(); r.ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
Int result: <address>
```

### D-1b: control: the same without the second cast

```text
interface IntFn { fun this(Int x) : Int; }
class Main
{
	public static fun Main() : Void
	{
		dyn f = (Int x) => "a string";
		IntFn i = f;
		Int r = i(1);
		"Int result: ".Print(); r.ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 1.

```text
ERROR!
Cast failed!Aborting...
```

### D-1c: only cast to a sub-interface that inherits `this`

```text
interface IntFn { fun this(Int x) : Int; }
interface SubFn extends IntFn { fun Other() : Int; }
class Main
{
	public static fun Main() : Void
	{
		dyn f = new { fun this(Int x) : dyn { return "a string"; } fun Other() : dyn { return 1; } };
		SubFn s = f;
		IntFn i = s;
		Int r = i(1);
		"Int result: ".Print(); r.ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
Int result: <address>
```

### D-2a: interface value without cast data; base mode and `--trans` differ

```text
interface IShape { fun Area(Int k) : Int; }
interface IMake { fun this(Int x) : IShape; }
interface IOther { fun this(Int x) : IShape; }
class Main
{
	public static fun MakeShape(Int s) : dyn { return new (Int Side = s) { fun Area(Int k) : dyn { return Side * k; } }; }
	public static fun Main() : Void
	{
		IShape first = Main.MakeShape(2);
		first.Area(10).ToString().Print(); " first shape\n".Print();
		dyn f = (Int x) => Main.MakeShape(x);
		IMake m = f;
		IOther o = f;
		IShape s = m(3);
		"got the second shape\n".Print();
		s.Area(10).ToString().Print(); "\n".Print();
	}
}
```

**Base mode**: exit 139.

```text
20 first shape
got the second shape
```

**`--trans`**: exit 0.

```text
20 first shape
got the second shape
30
```

### D-2b: the same without the first shape

```text
interface IShape { fun Area(Int k) : Int; }
interface IMake { fun this(Int x) : IShape; }
interface IOther { fun this(Int x) : IShape; }
class Main
{
	public static fun MakeShape(Int s) : dyn { return new (Int Side = s) { fun Area(Int k) : dyn { return Side * k; } }; }
	public static fun Main() : Void
	{
		dyn f = (Int x) => Main.MakeShape(x);
		IMake m = f;
		IOther o = f;
		IShape s = m(3);
		"got the shape\n".Print();
		s.Area(10).ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 139.

```text
got the shape
```

### D-3: cast to a type variable that stands for a run-time type

```text
interface IBox<T> { fun Get() : T; }
class Caster<X> { public constructor() { } public fun Cast(dyn v) : X { X r = v; return r; } }
class Maker<T> { public constructor() { } public fun Make() : Caster<IBox<T>> { return new Caster<IBox<T>>(); } }
class Main
{
	public static fun Rec(dyn v) : dyn { return new (dyn V = v) { fun Get() : dyn { return V; } }; }
	public static fun Main() : Void
	{
		Caster<IBox<Int>> a = new Caster<IBox<Int>>();
		a.Cast(Main.Rec(1)).Get().ToString().Print(); " with the static type\n".Print();
		Caster<IBox<Int>> b = new Maker<Int>().Make();
		b.Cast(Main.Rec(2)).Get().ToString().Print(); " with the run-time type\n".Print();
	}
}
```

**Both modes**: exit 139.

```text
1 with the static type
```

### D-4: a `Q<Int>` passes as a `J<String>`

```text
interface J<T> { fun Get() : T; }
class Q<T> implements J<T>
{
	private T val;
	public constructor(T v) { val = v; }
	public fun Get() : T { return val; }
	public fun AsJ(dyn x) : J<T> { J<T> j = x; return j; }
}
class Main
{
	public static fun Main() : Void
	{
		dyn qi = new Q<Int>(42);
		J<String> js = new Q<String>("text").AsJ(qi);
		"cast accepted\n".Print();
		String s = js.Get();
		s.Print();
	}
}
```

**Both modes**: exit 139.

```text
cast accepted
```

### D-5: writes through `Box<dyn>`

```text
class Box<T>
{
	public T v;
	public constructor(T v) { this.v = v; }
	public fun Get() : T { return v; }
	public fun Set(T x) : Void { v = x; }
}
class Main
{
	public static fun Main() : Void
	{
		Box<Int> b = new Box<Int>(42);
		Box<dyn> bd = b;
		bd.Set("str");
		Int i = b.Get();
		"Int plus 1: ".Print(); (i + 1).ToString().Print(); "\n".Print();
		Box<String> bs = new Box<String>("x");
		bd = bs;
		bd.Set(5);
		String s = bs.Get();
		s.Print();
	}
}
```

**Both modes**: exit 139.

```text
Int plus 1: <address>
```

### D-6a: a correct cast is rejected

```text
interface IBox<T> { fun Get() : T; }
class Box<T> implements IBox<T> { private T v; public constructor(T x) { v = x; } public fun Get() : T { return v; } }
class Abcda { public constructor() { } public fun Name() : String { return "I am Abcda"; } }
class BbcdB { public constructor() { } public fun Name() : String { return "I am BbcdB"; } }
class Maker<T> { public constructor() { } public fun Make(T x) : IBox<IBox<T>> { return new Box<IBox<T>>(new Box<T>(x)); } }
class Main
{
	public static fun Id(dyn x) : dyn { return x; }
	public static fun Main() : Void
	{
		dyn a = Id(new Maker<Abcda>().Make(new Abcda()));
		dyn b = Id(new Maker<BbcdB>().Make(new BbcdB()));
		IBox<IBox<Abcda>> ta = a;
		ta.Get().Get().Name().Print(); "\n".Print();
		IBox<IBox<BbcdB>> tb = b;
		tb.Get().Get().Name().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 1.

```text
I am Abcda

ERROR!
Cast failed!Aborting...
```

### D-6b: a wrong cast is accepted: `b` holds a `BbcdB`

```text
interface IBox<T> { fun Get() : T; }
class Box<T> implements IBox<T> { private T v; public constructor(T x) { v = x; } public fun Get() : T { return v; } }
class Abcda { public constructor() { } public fun Name() : String { return "I am Abcda"; } }
class BbcdB { public constructor() { } public fun Name() : String { return "I am BbcdB"; } }
class Maker<T> { public constructor() { } public fun Make(T x) : IBox<IBox<T>> { return new Box<IBox<T>>(new Box<T>(x)); } }
class Main
{
	public static fun Id(dyn x) : dyn { return x; }
	public static fun Main() : Void
	{
		dyn a = Id(new Maker<Abcda>().Make(new Abcda()));
		dyn b = Id(new Maker<BbcdB>().Make(new BbcdB()));
		IBox<IBox<Abcda>> wrong = b;
		"cast accepted\n".Print();
		wrong.Get().Get().Name().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
cast accepted
I am BbcdB
```

### D-7a: a `String` in an `Int` field

```text
class Main
{
	public static fun Id(dyn x) : dyn { return x; }
	public static fun Main() : Void
	{
		dyn s = Id("hello");
		dyn r = new (Int w = s) { fun Get() : Int { return w + 1; } };
		r.Get().ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
<address>
```

### D-7b: an `Int` in a `String` field; base mode and `--trans` differ

```text
interface IName { fun Name(Int k) : String; }
class Main
{
	public static fun Mk(dyn s) : dyn { return new (String S = s) { fun Name(Int k) : String { return S; } }; }
	public static fun Main() : Void
	{
		IName a = Main.Mk("ok");
		a.Name(1).Print(); "\n".Print();
		IName b = Main.Mk(5);
		String t = b.Name(1);
		"the Int passed as a String\n".Print();
		t.Print();
	}
}
```

**Base mode**: exit 1.

```text
ok

ERROR!
Cast failed!Aborting...
```

**`--trans`**: exit 139.

```text
ok
the Int passed as a String
```

### D-8a: fields that are read before their initializer ran

```text
class Main
{
	public static fun Main() : Void
	{
		dyn r = new (Int a = this.Get(), Int b = 5) { fun Get() : Int { return b + 1; } };
		r.a.ToString().Print(); " ".Print(); r.b.ToString().Print(); "\n".Print();
		dyn s = new (Int a = this.Len(), String b = "five") { fun Len() : Int { b.Print(); return 4; } };
		s.a.ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 139.

```text
1 5
```

### D-8b: a placeholder leaves a typed call; base mode and `--trans` differ

```text
interface IName { fun Name(Int k) : String; }
class Main
{
	public static fun Mk(Bool early) : dyn
	{
		return new (Bool E = early, dyn First = this.Probe(), String S = "late")
		{
			fun Probe() : dyn { if (E) { IName n = this; return n.Name(1); } return 0; }
			fun Name(Int k) : String { return S; }
		};
	}
	public static fun Main() : Void
	{
		IName a = Main.Mk(false);
		a.Name(1).Print(); "\n".Print();
		dyn b = Main.Mk(true);
		dyn v = b.First;
		"First is null: ".Print(); (v == null).ToString().Print(); "\n".Print();
	}
}
```

**Base mode**: exit 1.

```text
late

ERROR!
Cast failed!Aborting...
```

**`--trans`**: exit 0.

```text
late
First is null: true
```

### D-9: a constructor calls a method before it has set all fields

```text
class A { public Int X; public constructor(Int x) { X = x; } public fun GetX() : Int { return X; } }
class C
{
	public Int a;
	public A b;
	public constructor() { a = this.Get(); b = new A(5); }
	public fun Get() : Int { return b.GetX(); }
}
class Main
{
	public static fun Main() : Void
	{
		C r = new C();
		r.a.ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 139.

No output.

### D-10: wrong arity; base mode and `--trans` differ

```text
interface IFoo { fun F(Int x) : Int; }
class Main
{
	public static fun Main() : Void
	{
		dyn r = new { fun F(dyn a, dyn b) : dyn { return a + b; } };
		IFoo f = r;
		f.F(1).ToString().Print();
	}
}
```

**Base mode**: exit 1.

```text
ERROR!
Called record method F with invalid number of arguments!Aborting...
```

**`--trans`**: exit 134.

On stderr:

```text
Called record method F with invalid number of arguments
terminate called after throwing an instance of 'std::exception*'
```

### D-11: the argument replaces the called field

```text
interface IScale { fun Scale(Int k) : Int; }
class Main
{
	public static fun Reassign(dyn r) : Int { r.Scale = (Int k) => k + 1000; return 4; }
	public static fun Main() : Void
	{
		dyn r = new (Scale = k => k * 10) { };
		"dyn: ".Print(); r.Scale(Reassign(r)).ToString().Print(); "\n".Print();
		dyn r2 = new (Scale = k => k * 10) { };
		IScale s = r2;
		"IScale: ".Print(); s.Scale(Reassign(r2)).ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
dyn: 40
IScale: 1004
```

### D-12a: a captured variable is overwritten

```text
class Main
{
	public static fun Make(Int secret) : dyn { return new (Int w = 1) { fun Get() : Int { return w + secret; } }; }
	public static fun Main() : Void
	{
		dyn r = Make(41);
		r.Get().ToString().Print(); "\n".Print();
		r.secret = 100;
		r.Get().ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
42
101
```

### D-12b: a new field has the name of a captured variable

```text
class Main
{
	public static fun Make(Int tag) : dyn { return new (Int w = 1) { fun Get() : Int { return w + tag; } }; }
	public static fun Main() : Void
	{
		dyn r = Make(41);
		r.tag = "a new field";
		r.tag.Print(); "\n".Print();
	}
}
```

**Both modes**: exit 1.

```text
ERROR!
Cast failed!Aborting...
```

### D-12c: a captured variable with the name of a method

```text
class Main
{
	public static fun Captured(dyn Get) : dyn
	{
		return new (Int w = 1) { fun Get() : Int { return 7; } fun Use() : dyn { return Get; } };
	}
	public static fun Control() : dyn { return new (Int w = 1) { fun Get() : Int { return 7; } }; }
	public static fun Main() : Void
	{
		dyn r = Captured(41);
		r.Get = 100;
		r.Get().ToString().Print(); " from the method\n".Print();
		r.Use().ToString().Print(); " from the captured variable\n".Print();
		dyn c = Control();
		c.Get = 100;
	}
}
```

**Both modes**: exit 1.

```text
7 from the method
100 from the captured variable

ERROR!
Cannot write field with the same name as a record method!
Aborting...
```

### D-13: a packed `Int` as an `IComparable<T>`

```text
class Util { public static fun Cmp<T>(IComparable<T> a, T b) : Int { return a.Compare(b); } }
class Main
{
	public static fun Main() : Void
	{
		Util.Cmp<Int>(5000000000000000000, 6).ToString().Print(); " for a large Int\n".Print();
		Util.Cmp<Int>(5, 6).ToString().Print(); " for a small Int\n".Print();
	}
}
```

**Both modes**: exit 139.

```text
1 for a large Int
```

### D-14a: a correct cast to `IComparable<T>` fails

```text
class Util { public static fun Cmp<T>(dyn a, T b) : Int { IComparable<T> c = a; "cast ok\n".Print(); return c.Compare(b); } }
class Main
{
	public static fun Main() : Void { Util.Cmp<Int>(5, 6).ToString().Print(); }
}
```

**Both modes**: exit 1.

```text
ERROR!
Cast failed!Aborting...
```

### D-14b: the same as a result cast; base mode and `--trans` differ

```text
interface ICmp<T> { fun Get(Int k) : IComparable<T>; }
class Main
{
	public static fun Mk(dyn s) : dyn { return new (dyn S = s) { fun Get(Int k) : dyn { return S; } }; }
	public static fun Main() : Void
	{
		ICmp<Int> a = Main.Mk(5000000000000000000);
		a.Get(1);
		"a large Int works\n".Print();
		ICmp<Int> b = Main.Mk(5);
		b.Get(1);
		"a small Int works\n".Print();
	}
}
```

**Base mode**: exit 1.

```text
a large Int works

ERROR!
Cast failed!Aborting...
```

**`--trans`**: exit 0.

```text
a large Int works
a small Int works
```

### D-15: an `Int` is compared with a comparison

```text
class Main
{
	public static fun Main() : Void
	{
		Int x = 1;
		Int y = 2;
		(x == (x < y)).ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 134.

```text
Basic Block in function 'Main_0$$$Main$$0$$' does not have terminator!
label %binOpOut
Could not verify static method!define fastcc %RT_NOM_RefValueHeader* @"Main_0$$$Main$$0$$"() {
"Main_0$$$Main$$0$$$start":
  br label %"binOpOut$leftInt"

binOpOut:                                         ; preds = %"binOpOut$leftInt"

"binOpOut$leftInt":                               ; preds = %"Main_0$$$Main$$0$$$start"
  br label %binOpOut

NEQ:                                              ; No predecessors!
  br label %REFEQOUT

… (16 more lines)
```

On stderr:

```text
terminate called after throwing an instance of 'std::__cxx11::basic_string<char, std::char_traits<char>, std::allocator<char> >'
```

### D-16: a cast to `IComparable<dyn>`

```text
class Main
{
	public static fun Main() : Void
	{
		"start\n".Print();
		dyn d = 5;
		IComparable<dyn> c = d;
		c.Compare(3).ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 139.

No output.

### D-17: a call of a known `Int` in code that never runs

```text
class Main
{
	public static fun Helper(Bool b) : Int
	{
		if (b) { dyn x = 5; x(3); }
		return 1;
	}
	public static fun Main() : Void { Helper(false).ToString().Print(); "\n".Print(); }
}
```

**Both modes**: exit 139.

No output.

### D-18: a field of a packed `Int`

```text
class Main
{
	public static fun Id(dyn x) : dyn { return x; }
	public static fun Main() : Void
	{
		dyn x = Id(5);
		"before\n".Print();
		dyn y = x.foo;
		"after\n".Print();
	}
}
```

**Both modes**: exit 139.

```text
before
```

### D-19: a field of a known `Int`

```text
class Main
{
	public static fun Main() : Void
	{
		"start\n".Print();
		dyn x = 5;
		dyn y = x.foo;
		"after\n".Print();
	}
}
```

**Both modes**: exit 134.

On stderr:

```text
terminate called after throwing an instance of 'std::exception*'
```

### D-20: a missing field

```text
class Main
{
	public static fun Main() : Void
	{
		dyn r = new (Int w = 1) { };
		dyn x = r.missing;
		"\nafter the read\n".Print();
		if (x == null) { "null\n".Print(); } else { "not null\n".Print(); }
		x.ToString().Print();
	}
}
```

**Both modes**: exit 139.

```text
Dictionary entry not found: missing
after the read
not null
```

### D-21: a field of a `String`

```text
class Main
{
	public static fun Id(dyn x) : dyn { return x; }
	public static fun Main() : Void
	{
		dyn x = Id("str");
		x.foo = 1;
		"written\n".Print();
		dyn y = x.foo;
		"read\n".Print();
		y.ToString().Print();
	}
}
```

**Both modes**: exit 132.

```text
written
read
```

### D-22: a program class with the name `Object`

```text
class Object
{
	private Int n;
	public constructor(Int n) { this.n = n; }
	public fun N() : Int { return n; }
}
class Main
{
	public static fun Main() : Void { Object r = new Object(7); r.N().ToString().Print(); "\n".Print(); }
}
```

**Both modes**: exit 139.

No output.

### D-23: `-0.0` loses its sign in `dyn`

```text
class Main
{
	public static fun Id(dyn x) : dyn { return x; }
	public static fun Main() : Void
	{
		Float n = 0.0 * (0.0 - 1.0);
		(1.0 / n).ToString().Print(); "\n".Print();
		Float m = Id(n);
		(1.0 / m).ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
-inf
inf
```

### D-24: an integer division by zero

```text
class Main
{
	public static fun Id(dyn x) : dyn { return x; }
	public static fun Main() : Void
	{
		Int z = Id(0);
		Int q = 7 / z;
		q.ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
0
```

### D-25: NaN compared with itself, typed and `dyn`

```text
class Main
{
	public static fun Id(dyn x) : dyn { return x; }
	public static fun Main() : Void
	{
		Float z = 0.0;
		Float n = z / z;
		(n == n).ToString().Print(); " typed\n".Print();
		dyn d = Id(n);
		(d == d).ToString().Print(); " dyn\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
false typed
true dyn
```

### D-26: an `Int` field compared with a `Float` field

```text
class Main
{
	public static fun Main() : Void
	{
		Int i = 5; Float f = 5.0;
		(i == f).ToString().Print(); " locals\n".Print();
		dyn r = new (Int a = 5, Float c = 5.0) { fun Eq() : Bool { return a == c; } };
		r.Eq().ToString().Print(); " record fields\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
true locals
false record fields
```

### D-27: `<` on two `Bool` values

```text
class Main
{
	public static fun Id(dyn x) : dyn { return x; }
	public static fun Main() : Void
	{
		Bool p = Id(false); Bool q = Id(true);
		(p < q).ToString().Print();
	}
}
```

**Both modes**: exit 1.

```text
ERROR!
Invalid operation on given operands!Aborting...
```

### D-28: a read past the end of an `ArrayList`

```text
class Main
{
	public static fun Main() : Void
	{
		ArrayList<Int> l = new ArrayList<Int>();
		l.Add(1);
		"before\n".Print();
		l.Get(5).ToString().Print();
	}
}
```

**Both modes**: exit 134.

```text
before
```

On stderr:

```text
terminate called after throwing an instance of 'std::exception*'
```

### D-29: `Contains` with a large `Int`

```text
class Main
{
	public static fun Id(dyn x) : dyn { return x; }
	public static fun Main() : Void
	{
		ArrayList<dyn> l = new ArrayList<dyn>();
		Int big = 5000000000000000000;
		l.Add(big);
		dyn a = Id(big); dyn b = Id(big);
		(a == b).ToString().Print(); " ==\n".Print();
		l.Contains(b).ToString().Print(); " Contains\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
true ==
false Contains
```

### D-30: `Set` returns the value

```text
class Main
{
	public static fun Main() : Void
	{
		dyn l = new ArrayList<dyn>();
		l.Add(1);
		dyn r = l.Set(0, "the new value");
		r.Print(); "\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
the new value
```

### D-31: a range near the largest `Int` (the test stops after five values)

```text
class Main
{
	public static fun Main() : Void
	{
		Int n = 0;
		foreach (Int i in [9223372036854775800..9223372036854775807:3])
		{
			i.ToString().Print(); "\n".Print();
			n = n + 1;
			if (n > 4) { return; }
		}
	}
}
```

**Both modes**: exit 0.

```text
9223372036854775800
9223372036854775803
9223372036854775806
-9223372036854775807
-9223372036854775804
```

### D-32: `1e80` and `1e-9` as text

```text
class Main
{
	public static fun Main() : Void
	{
		Float x = 1.0; Float y = 1.0;
		Int i = 0;
		while (i < 80) { x = x * 10.0; i = i + 1; }
		i = 0;
		while (i < 9) { y = y / 10.0; i = i + 1; }
		x.ToString().Print(); "\n".Print();
		y.ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
100000000000000013190646323278015613777155861640004848960018902
0.000000
```

### D-33: characters outside ASCII

```text
class Main { public static fun Main() : Void { "é λ €\n".Print(); } }
```

**Both modes**: exit 0. The output is the bytes `e9 20 bb 20 ac 0a`.

### D-34: `ERROR` with a `dyn` value

```text
class Main
{
	public static fun Id(dyn x) : dyn { return x; }
	public static fun Main() : Void { dyn m = Id("my message"); ERROR m; }
}
```

**Both modes**: exit 1.

```text
ERROR!
ERROR!Aborting...
```

### D-35: one generic interface implemented twice

```text
interface ISink<T> { fun Put(T x) : Int; }
class A implements ISink<Int>, ISink<String> { public constructor() { } public fun Put(dyn x) : Int { return 1; } }
class Main
{
	public static fun Id(dyn x) : dyn { return x; }
	public static fun Main() : Void
	{
		dyn a = Id(new A());
		ISink<Int> i = a; i.Put(1).ToString().Print(); " Int\n".Print();
		ISink<String> s = a; s.Put("x").ToString().Print(); " String\n".Print();
	}
}
```

**Both modes**: exit 1.

```text
1 Int

ERROR!
Cast failed!Aborting...
```

### D-36: a static and an instance method with one name

```text
class A
{
	public constructor() { }
	public fun F(Int x) : Int { return x + 1; }
	public static fun F(Int x) : Int { return x * 100; }
}
class Main
{
	public static fun Main() : Void { A a = new A(); a.F(5).ToString().Print(); A.F(5).ToString().Print(); }
}
```

**Both modes**: exit 134.

```text
Incorrect number of arguments passed to called function!
  %15 = call fastcc i64 @"A_0$$$F$$0$$CInt_0$$$"(%RT_NOM_RefValueHeader* %packedInt)
Could not verify static method!define fastcc %RT_NOM_RefValueHeader* @"Main_0$$$Main$$0$$"() {
"Main_0$$$Main$$0$$$start":
  %0 = call %RT_NOM_RefValueHeader* @CPP_NOM_NEWALLOC(i64 1, i64 0)
  %1 = getelementptr %RT_NOM_RefValueHeader, %RT_NOM_RefValueHeader* %0, i32 0, i32 0
  store atomic %RT_NOM_InterfaceVTable* getelementptr inbounds (<{ [1 x i64], [1 x i8*], %RT_NOM_ClassDescriptorType, %MONNOM_CLSDD_A_0, %MONNOM_CLSSU …
  %2 = call fastcc %RT_NOM_RefValueHeader* @"A_0$$$_Constructor_A_0_0$$0$$"(%RT_NOM_RefValueHeader* %0)
  %3 = getelementptr %RT_NOM_RefValueHeader, %RT_NOM_RefValueHeader* %2, i32 0, i32 0
  %4 = load atomic %RT_NOM_InterfaceVTable*, %RT_NOM_InterfaceVTable** %3 unordered, align 8, !invariant.group !0
  %5 = bitcast %RT_NOM_InterfaceVTable* %4 to %RT_NOM_ClassDescriptorType*
  %6 = bitcast %RT_NOM_ClassDescriptorType* %5 to %RT_NOM_InterfaceVTable*
  %7 = getelementptr %RT_NOM_InterfaceVTable, %RT_NOM_InterfaceVTable* %6, i32 0, i32 0, i32 -1
  %MethodPointer = load i8*, i8** %7, align 8, !invariant.group !0
… (26 more lines)
```

On stderr:

```text
terminate called after throwing an instance of 'std::__cxx11::basic_string<char, std::char_traits<char>, std::allocator<char> >'
```

### D-37: `private` through `dyn`, `readonly` on a typed receiver

```text
class A { public readonly Int X; private Int Y; public constructor() { X = 1; Y = 2; } public fun GetY() : Int { return Y; } }
class Main
{
	public static fun Main() : Void
	{
		A a = new A();
		a.X = 10;
		a.X.ToString().Print(); "\n".Print();
		dyn d = a;
		d.Y = 20;
		a.GetY().ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
10
20
```

### D-38a: a type argument that does not meet the bound

```text
interface INum { fun N() : Int; }
class One implements INum { public constructor() { } public fun N() : Int { return 1; } }
class C { public constructor() { } public fun Get<T extends INum<>>(T x) : Int { return x.N(); } }
class Main
{
	public static fun Main() : Void
	{
		dyn c = new C();
		c.Get<One>(new One()).ToString().Print(); "\n".Print();
		c.Get<String>("text").ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 1.

```text
1

ERROR!
RUNTIME ERROR: Called invalid IMT method!Aborting...
```

### D-38b: the same with a class that has another method in this slot: the wrong method runs

```text
interface INum { fun N() : Int; }
interface ID { fun Name() : String; }
class One implements INum { public constructor() { } public fun N() : Int { return 1; } }
class Other implements ID { public constructor() { } public fun Name() : String { return "a name"; } }
class C { public constructor() { } public fun Get<T extends INum<>>(T x) : Int { return x.N(); } }
class Main
{
	public static fun Main() : Void
	{
		dyn c = new C();
		c.Get<One>(new One()).ToString().Print(); "\n".Print();
		c.Get<Other>(new Other()).ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
1
<address>
```

### D-39: a write to a packed `Float` names integers

```text
class Main
{
	public static fun Id(dyn x) : dyn { return x; }
	public static fun Main() : Void { dyn x = Id(5.5); x.foo = 1; }
}
```

**Both modes**: exit 1.

```text
ERROR!
Integers have no dictionary fields to write to!Aborting...
```

### D-40: a declared `Int` field is called

```text
interface IScale { fun Scale(Int k) : Int; }
class Main
{
	public static fun Main() : Void { dyn r = new (Int Scale = 5) { }; IScale s = r; s.Scale(3).ToString().Print(); }
}
```

**Both modes**: exit 1.

```text
Dictionary entry not found: Scale

ERROR!
Tried to load invokable value from field, but value has no lambda method!Aborting...
```

### D-41: any program

Run with `--alwayscheckcalltags`.

```text
class Main { public static fun Main() : Void { "hello\n".Print(); } }
```

**Both modes**: exit 134.

```text
Basic Block in function 'MONNOM_RT_IMT_Object_0_0' does not have terminator!
label %4
Could not verify class IMT functionObject_0define fastcc i8* @MONNOM_RT_IMT_Object_0_0(i8* %0, i8* %1, i8* %2, i8* %3) {
}
```

On stderr:

```text
terminate called after throwing an instance of 'std::exception*'
```

### D-42: lambda fields of a class with a `this` method

Run with `--nolambdaopt`.

```text
class C
{
	public dyn F;
	public dyn G;
	public constructor() { F = k => k + 1; G = k => k * 100; }
	public fun this(Int x) : Int { return x; }
}
class Main
{
	public static fun Main() : Void
	{
		dyn c = new C();
		c.F(3).ToString().Print(); "\n".Print();
		c.G(3).ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 1.

```text
300

ERROR!
Tried to load invokable value from field, but value has no lambda method!Aborting...
```

### D-43: entries are compiled while functions are active; used for D-43 and D-44

Run with `-f3`.

```text
interface IScale { fun Scale(Int k) : Int; }
class Main
{
	public static fun Make(Int f) : dyn { return new (Int w = f) { fun Scale(dyn k) : dyn { return k * w; } }; }
	public static fun Main() : Void
	{
		Int sum = 0;
		Int i = 0;
		while (i < 2000) { IScale s = Main.Make(i); sum = sum + s.Scale(2); i = i + 1; }
		sum.ToString().Print(); "\n".Print();
	}
}
```

**Base mode**: exit 0.

```text
3998000

Function Timings:
```

**`--trans`**: exit 139.

No output.

### D-45: a static field that counts

Run with `-w2`.

```text
class S { public static dyn N; }
class Main
{
	public static fun Main() : Void
	{
		if (S.N == null) { S.N = 0; }
		S.N = S.N + 1;
		S.N.ToString().Print(); "\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
3
```

### D-51: invalid IR for `ArrayList<Int?>`; used for D-51 and D-66

```text
class Main
{
	public static fun Main() : Void
	{
		ArrayList<Int?> l = new ArrayList<Int?>();
		l.Add(1);
		l.Get(0);
		"end\n".Print();
	}
}
```

**Both modes**: exit 0.

```text
Incorrect number of arguments passed to called function!
  %9 = musttail call fastcc %RT_NOM_RefValueHeader* %castfun(%LLVMRTTypeHead* %7, %RT_NOM_RefValueHeader* %1, i8* null, i8* null)
define fastcc %RT_NOM_RefValueHeader* @MONNOM_RT_TYPECAST_MAYBE(%LLVMRTTypeHead* %0, %RT_NOM_RefValueHeader* %1) {
  %3 = ptrtoint %RT_NOM_RefValueHeader* %1 to i64
  %isNull = icmp eq i64 %3, ptrtoint (%RT_NOM_RefValueHeader* getelementptr inbounds ({ [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [0 x %RT_NOM_R …
  %4 = call i1 @llvm.expect.i1(i1 %isNull, i1 true)
  br i1 %isNull, label %success, label %recurse, !prof !0

success:                                          ; preds = %2
  ret %RT_NOM_RefValueHeader* %1

recurse:                                          ; preds = %2
  %5 = bitcast %LLVMRTTypeHead* %0 to %LLVMRTMaybeType*
  %6 = getelementptr %LLVMRTMaybeType, %LLVMRTMaybeType* %5, i32 0, i32 1
… (7 more lines)
```

On stderr:

```text
Incorrect number of arguments passed to called function!
  %9 = musttail call fastcc %RT_NOM_RefValueHeader* %castfun(%LLVMRTTypeHead* %7, %RT_NOM_RefValueHeader* %1, i8* null, i8* null)
Incorrect number of arguments passed to called function!
  %7 = musttail call fastcc %RT_NOM_RefValueHeader* %castfun(%LLVMRTTypeHead* %5, %RT_NOM_RefValueHeader* %1, i8* null, i8* null)
```

### D-65: a call of an inherited method

```text
class A { public constructor() { } public fun F() : Int { return 1; } }
class B extends A { public constructor() { } public fun G() : Int { return 2; } }
class Main
{
	public static fun Main() : Void { B b = new B(); b.G().ToString().Print(); "\n".Print(); b.F().ToString().Print(); "\n".Print(); }
}
```

**Both modes**: exit 139.

No output.

### D-68: a cast to an interface with a `this` method

Run with `--dolambdasigchecks`.

```text
interface IFn { fun this(Int x) : Int; }
class Main
{
	public static fun Main() : Void { dyn f = (Int x) => x + 1; IFn g = f; g(1).ToString().Print(); "\n".Print(); }
}
```

**Both modes**: exit 134.

```text
Basic Block in function 'Main_0$$$Main$$0$$' does not have terminator!
label %checkLambdaSignature
Could not verify static method!define fastcc %RT_NOM_RefValueHeader* @"Main_0$$$Main$$0$$"() {
"Main_0$$$Main$$0$$$start":
  %substStack27 = alloca %NOM_RT_TypeArgumentListStack, align 8
  %substStack = alloca %NOM_RT_TypeArgumentListStack, align 8
  %closure = call fastcc %RT_NOM_RefValueHeader* @RT_NOM_Lambda_7()
  %refAsInt = ptrtoint %RT_NOM_RefValueHeader* %closure to i64
  %tag = trunc i64 %refAsInt to i2
  switch i2 %tag, label %packedFloat [
    i2 0, label %refValue
    i2 -1, label %packedInt
  ], !prof !0

… (370 more lines)
```

On stderr:

```text
terminate called after throwing an instance of 'std::__cxx11::basic_string<char, std::char_traits<char>, std::allocator<char> >'
```


---

## Appendix B: Options, manifests and damaged files

The output of these commands went to a pipe, as in a script. `hello` is the program of D-41, which prints one line.

| Row | Command or change | Exit | Output |
|---|---|---|---|
| D-24 | program D-24 with `-o0` | 136 | none |
| D-24 | the same with `-o1`, `-o2`, `-o3` | 0 | `0` |
| D-43 | program D-43 with `-v -f3`: calls marked `musttail` in the listing | 0 | 36 calls, 18 of them not followed by `ret` but by `call void @NOM_RT_FT_LeaveFunction()` |
| D-44 | program D-43 with `--trans` | 0 | `3998000` |
| D-44 | the same with `-f3` | 0 | `3998000` and an empty table of timings |
| D-44 | the same with `--trans -f3` | 139 | none |
| D-45 | program D-45 without options | 0 | `1` |
| D-45 | the same with `-w2` | 0 | `3` |
| D-46 | `nom` without arguments | 134 | none on stdout; on stderr `terminate called after throwing an instance of 'std::exception*'` |
| D-46 | `nom --version` | 134 | none on stdout: the version is lost. On stderr an uncaught `std::string const*` |
| D-46 | `nom -p . --nosuch T` | 134 | as without arguments |
| D-46 | `nom -p . --imtsize abc T` | 134 | as without arguments |
| D-46 | `nom -p . -s9 T` | 0 | `hello`: the invalid level is ignored |
| D-47 | `nom -p . NoSuchProgram` | 134 | none on stdout; on stderr an uncaught `std::string const*` |
| D-47 | the class file `Main_0.mnil` is removed | 134 | none on stdout; on stderr an uncaught `std::exception*` |
| D-48 | `Main_0.mnil` is cut from 634 to 317 bytes | 134 | none on stdout; on stderr an uncaught `char const*` |
| D-48 | 160 runs, one byte of the class file changed in each | | 123 runs exit 1, 19 runs exit 134, 18 runs exit 139 |
| D-49 | `T` depends on library `L` 1.0.0 build 1, and the manifest of `L` has build 1 | 134 | none on stdout; on stderr an uncaught `std::string const*` |
| D-49 | control: the manifest of `L` has build 0 | 0 | `hello` |
| D-50 | the manifest of `T` names `T` itself as a dependency | 139 | none |
| D-51 | program D-51 without options | 0 | the message of the verifier, then the program runs |
| D-51 | the same with `-v` | 134 | the listing, then an uncaught `std::exception*` |
