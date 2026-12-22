# Bugs found by Specular

Each folder `<name>-D-<nn>` holds one defect of the runtime `nom`
(`sourcecode/Runtime/`) that Specular found: a MonNom program that shows it,
the output that program printed on 2026-12-22, and a README that says what
goes wrong, what should happen, and where the code is. The names `D-1` to
`D-68` are the rows of Specular's defect ledger.

Specular 1.7.1 analysed commit `fd223bca` (branch `sync`) in run
`20261220-154842-644b`, from 2026-12-20 to 2026-12-22, with these phases:

| Phase | Result |
|---|---|
| 1, code analysis | the ledger of 68 rows; a report whose appendices reproduce most rows with a program or a run; a modeling brief |
| 2, TLA+ specification | a model of the brief's six scenarios: calls in both modes, IMT transitions, frozen fields, result casts, run-time types, fields during construction |
| 2.5, trace harness | 86 traces of real runs |
| 3, validation and model checking | the model accepts all 86 traces; model checking finds 12 bugs, which are rows D-1 to D-12 |

Phases 4a (confirmation) and 4b (classification) were not run. The programs
here run the real runtime for every row that has a folder, D-1 to D-12
included.

## Running the programs

```bash
bugs/run.sh                  # every program, one line each
bugs/run.sh D-7              # the programs of D-7, with their whole output
bugs/run.sh D-7b D-12        # single programs and bugs
bugs/run.sh -j 4             # at most 4 programs at once (default 8)
bugs/run.sh --record D-7     # write the output of D-7 to its output.txt
```

`run.sh` loads `setpath.sh`, so it works in a new shell, and takes `nom`,
`nomc` and `nomproj` from the `PATH` that `setpath.sh` sets
(`sourcecode/Runtime/nom` and `monnombuild/`). For each program it copies the
program's folder to a temporary folder, compiles it there with

```bash
nomproj create T "*.mn" && nomproj setmain T Main && nomc -p . --project T
```

runs its commands, and compares what they print with `output.txt`. Each
command has 60 seconds. All 61 programs take about a minute with the
default `-j 8`.

- `as recorded`: the program printed what `output.txt` holds, so the bug is
  still there.
- `DIFFERS from output.txt`: the behaviour changed. After a fix this is the
  expected verdict. Check the new output against "What should happen" in the
  bug's README, then write it to `output.txt` with `--record`. From then on
  the program checks that the fix stays.

`run.sh` exits with 1 when a program differs.

In `output.txt`, each command is a block: `$ command`, `exit N`, the lines
printed on stdout, and after `--- stderr` the lines printed on stderr, at
most 40 of each. `<address>` matches any integer: `--record` runs each
program twice and writes `<address>` for the integers that differ between
the two runs, such as addresses printed as numbers.

To run a program by hand, which leaves `T.manifest`, `T.mnp` and
`Main_0.mnil` in its folder:

```bash
. ./setpath.sh
cd bugs/cast-to-dyn-type-argument-D-05
nomproj create T "*.mn" && nomproj setmain T Main && nomc -p . --project T
nom -p . T
nom -p . --trans T
```

## A bug folder

| File | Content |
|---|---|
| `README.md` | the ledger row (what goes wrong, when, what the analysis found), what should happen, links to the code, and the recorded output |
| `Main.mn` | the program, as Specular wrote it in Appendix A of `specular/analysis-report.md` |
| `a/`, `b/`, `c/` | for a bug with several programs, one folder each with its own `Main.mn` and `output.txt`. Each shows another case of the bug, except D-1 `b/`, a control that shows the right behaviour |
| `output.txt` | the output recorded on 2026-12-22 |
| `commands` | only for a bug that needs other commands than `nom -p . T` and `nom -p . --trans T`: one command per line, `#` starts a comment |
| `count-musttail.py`, `library.sh` | helpers that the commands of D-43 and D-49 use |

D-44 runs the program of D-43 with other options. D-46 to D-50 run the
program of D-41, which prints `hello`, with wrong options, a missing or
damaged class file, or a changed manifest, as Appendix B of the report does.
The code links in the READMEs point to the line numbers of `fd223bca`.

## The bugs

The column Phase 3 names the bug in `specular/spec/bug-report.md` and the
severity that Specular gave it. Specular rated only those 12.

| Row | Bug | Phase 3 |
|---|---|---|
| [D-1](this-result-not-cast-D-01/) | A `this` method called through a sub-interface or a second interface skips the result cast | Bug 1, Critical |
| [D-2](null-cast-data-D-02/) | The result cast of an interface call reads null cast data | Bug 2, High |
| [D-3](cast-to-runtime-type-variable-D-03/) | A cast to a type variable that stands for a type made at run time calls a null cast function | Bug 3, High |
| [D-4](type-equality-ignores-substitution-D-04/) | Type equality answers true for pointer-equal types without comparing their substitutions | Bug 4, Critical |
| [D-5](cast-to-dyn-type-argument-D-05/) | A cast to `C<dyn>` accepts every `C<X>` | Bug 5, Critical |
| [D-6](type-hash-collision-D-06/) | Two run-time instantiations with the same argument hash share one type object | Bug 6, High |
| [D-7](record-field-not-cast-D-07/) | A record literal stores a `dyn` value in a field of a declared non-interface type without a cast | Bug 7, Critical |
| [D-8](late-field-placeholder-D-08/) | A method called before a late field initializer has run reads a `null` placeholder | Bug 8, Medium |
| [D-9](constructor-calls-method-early-D-09/) | A class constructor can call a method on `this` before all fields are assigned | Bug 9, Medium |
| [D-10](trans-wrong-arity-D-10/) | With `--trans`, a record method called with the wrong number of arguments throws an uncaught C++ exception | Bug 10, Medium |
| [D-11](dyn-call-target-before-arguments-D-11/) | A dynamic call finds its target before it evaluates the arguments, an interface call after them | Bug 11, Medium |
| [D-12](captured-variable-writable-D-12/) | Code outside a record can write a variable captured by a record method | Bug 12, High |
| [D-13](packed-int-as-icomparable-D-13/) | A packed `Int` or `Float` used as `IComparable<T>` in generic code is taken for an object pointer |  |
| [D-14](icomparable-cast-fails-D-14/) | A correct cast of a small `Int` to `IComparable<T>` fails in generic code |  |
| [D-15](compare-with-comparison-D-15/) | `==` between an `Int` or `dyn` value and a comparison makes invalid IR |  |
| [D-16](cast-to-icomparable-dyn-D-16/) | A cast of a possibly primitive value to `IComparable<dyn>` crashes the code generator |  |
| [D-17](call-of-known-int-D-17/) | A call of a value known to be primitive crashes the code generator, even in code that never runs |  |
| [D-18](field-of-packed-int-D-18/) | Reading a field of a packed `Int` or `Float` crashes without a message |  |
| [D-19](field-of-known-int-D-19/) | Reading a field of a value known to be primitive throws while the method is compiled |  |
| [D-20](missing-field-D-20/) | Reading a missing field goes on with a C++ null pointer |  |
| [D-21](field-of-builtin-object-D-21/) | A field write on a built-in object is dropped, and a read gives a C++ null pointer |  |
| [D-22](class-named-object-D-22/) | A program class named like a built-in class (`Object`, or `Range` with a range) shares its descriptor |  |
| [D-23](negative-zero-D-23/) | `-0.0` loses its sign when it becomes `dyn` |  |
| [D-24](division-by-zero-D-24/) | An integer division by zero is undefined in the generated code |  |
| [D-25](nan-equality-D-25/) | NaN is equal to itself as `dyn`, but not as `Float` |  |
| [D-26](int-float-field-equality-D-26/) | An `Int` field and a `Float` field of a record with equal values are not equal |  |
| [D-27](bool-less-than-D-27/) | `nomc` accepts `<` on two `Bool` values, which fails at run time |  |
| [D-28](arraylist-index-error-D-28/) | An `ArrayList` index error ends with an uncaught C++ exception |  |
| [D-29](arraylist-contains-D-29/) | `ArrayList.Contains` compares references, not values |  |
| [D-30](arraylist-set-returns-value-D-30/) | `ArrayList.Set`, declared `Void`, returns the value that was set |  |
| [D-31](range-overflow-D-31/) | A range that ends near the largest `Int` overflows and does not end |  |
| [D-32](float-to-string-D-32/) | `Float.ToString` cuts large numbers and prints small ones as `0.000000` |  |
| [D-33](non-ascii-string-D-33/) | Characters outside ASCII are cut to their low byte |  |
| [D-34](error-with-dyn-string-D-34/) | `ERROR` with a `dyn` string prints only `ERROR!` |  |
| [D-35](generic-interface-twice-D-35/) | A class that implements one generic interface twice loses the second instantiation |  |
| [D-36](static-and-instance-method-D-36/) | A static and an instance method with the same name and parameters get one symbol |  |
| [D-37](private-readonly-unchecked-D-37/) | `private` is not checked through `dyn`, and `readonly` is not checked on instance fields |  |
| [D-38](type-bound-unchecked-D-38/) | The bound of a type argument is not checked in a call through `dyn` |  |
| [D-39](packed-float-write-message-D-39/) | A field write on a packed `Float` reports an error about integers |  |
| [D-40](call-of-int-field-message-D-40/) | Calling a declared `Int` field reports a missing dictionary entry |  |
| [D-41](alwayscheckcalltags-D-41/) | `--alwayscheckcalltags` makes every program abort at load |  |
| [D-42](nolambdaopt-field-index-D-42/) | `--nolambdaopt` calls the wrong lambda field of a class that has a `this` method |  |
| [D-43](musttail-instrumented-D-43/) | `-f3`, `-s2` and `-d` put calls between a `musttail` call and its `ret` |  |
| [D-44](trans-f3-crash-D-44/) | `--trans -f3` crashes when an IMT entry is compiled while functions are active |  |
| [D-45](warmup-static-field-D-45/) | Warm-up rounds (`-w`) leave static fields changed for the measured run |  |
| [D-46](option-errors-D-46/) | Option errors end with an uncaught exception and lose their message |  |
| [D-47](missing-file-D-47/) | A missing program or class file ends with an uncaught exception |  |
| [D-48](damaged-class-file-D-48/) | A damaged class file is read without checks |  |
| [D-49](manifest-build-number-D-49/) | The manifest reader reads the attribute `buld`, so a library with a build number is never found |  |
| [D-50](self-dependency-D-50/) | A library that depends on itself overflows the stack |  |
| [D-51](verifier-error-not-fatal-D-51/) | An LLVM verifier error is fatal only with `-v` |  |

## Rows without a folder

D-52 to D-64 were found by reading the code. No program shows a wrong
result for them, so they have no folder; the report describes them in
section 5.8.

| Row | Finding | What the analysis says |
|---|---|---|
| D-52 | `CharStream` does not check `open` and `read`, and never closes the file | By reading; the missing class file of D-47 takes this path |
| D-53 | Return-type check functions and lambda field functions use the C calling convention, their callers the fast one | By reading. 89faad07 created the mismatch of the check functions: it changed the caller and not the function |
| D-54 | After a crash, the cast listing pairs the newest function name with the oldest line number | By reading, not run |
| D-55 | A `String` object is written past the size that was allocated for it | By reading. The collector rounds the size up, so nothing is overwritten today |
| D-56 | `EnsureType` tests `Int` instead of `Float` for a `Float` value | By reading; only an unnecessary cast was found |
| D-57 | The test whether a value can be a `Bool` checks the `Float` class | By reading. `dyn` values pass both tests, and no type was found for which the answers differ |
| D-58 | The result of an interface call that returns `Int` or `Float` is C-cast to `llvm::CallInst*` | By reading; the bits that are read are 0 today, so the instruction is left alone |
| D-59 | A subtype test of super-instances uses the substitution stack and argument count of the wrong type | By reading; no program that reaches this path was found |
| D-60 | `RT_NOM_EnsureUniquedType` writes one element past two stack arrays for an instance type | By reading; no caller passes an instance type today |
| D-61 | The result of `malloc` is not checked when a descriptor is copied | By reading, not run |
| D-62 | Type arguments of a substituted built-in interface method can be freed by the collector | Not ruled out. Only built-in interface methods keep the result in memory the GC does not scan; no program that hits it was found |
| D-63 | The inline assembly that clears registers before a self call can overwrite `rbp` or `rbx` | Not ruled out by reading |
| D-64 | `invariant.group` metadata on a substitution-stack slot that is written more than once | Not ruled out by reading; no wrong result was seen |

D-65 to D-68 were known before and are left open by decision of the
project. The report's Appendix A has programs for D-65 and D-68.

| Row | Finding | Status |
|---|---|---|
| D-65 | Calling an inherited method crashes | Class inheritance is not supported, by decision of the project |
| D-66 | A nullable type argument makes invalid IR | README TODO; nullable types are not supported for now, by decision of the project |
| D-67 | A `nom` built with GCC makes IR that fails verification on a unary minus | Documented; the supported build uses clang-12 |
| D-68 | `--dolambdasigchecks` aborts on a cast to an interface with a `this` method | README TODO, unfinished by decision of the project |

D-51 uses a nullable type argument only to get IR that fails verification;
its output therefore shows the verifier message of D-66.

## `specular/`

Copies of the Specular files that this folder was made from:

| File | Content |
|---|---|
| `analysis-report.md` | the Phase 1 report: the runtime's structure, the history of its fixes, the findings by scenario, the excluded candidates, Appendix A with the program and output of each reproduced row, and Appendix B with the runs that change options or files |
| `modeling-brief.md` | the Phase 1 brief for the TLA+ model: the protocol, the scenarios and the invariants |
| `defect-ledger.json` | the 68 ledger rows: location, trigger, wrong behaviour, evidence, and whether the row was known before |
| `spec/bug-report.md` | the Phase 3 report: for each of the 12 bugs a summary of the TLC trace, the root cause, the code and a recommendation |
| `spec/findings.json` | the 12 bugs of Phase 3 as JSON |
| `summary.md` | Specular's summary. It describes the last call of `specular run`, which ran Phase 3 alone, so it lists the other phases as skipped. Its table of tokens and costs covers all phases |
| `run.json` | the settings that the run started with: Specular version, model, effort, options |

The rest of the run stays in
`~/.specular/runs/20261220-154842-644b/monnom/.specular-output/`: the TLA+
model and its configurations (`spec/*.tla`, `spec/*.cfg`), the TLC output of
each bug (`spec/output/`), the trace harness (`harness/`), the traces
(`traces/`) and the logs. `pipeline.log` and `run.json` are in
`~/.specular/runs/20261220-154842-644b/`.
