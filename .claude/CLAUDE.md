# MonNom — CLAUDE.md

## Project overview

MonNom is a gradually typed language with **monotonic** semantics. Untyped
(`dyn`) objects, records and lambdas can be used where an interface type is
expected. Once a value has been used at an interface type it keeps that type,
so the runtime knows more and more about the types of values while the
program runs.

The repository has the compiler `nomc`, the generator of partly typed
configurations `nombench` and the project tool `nomproj` (C#, .NET 8), and
the runtime `nom`, an LLVM 12 JIT compiler (C++17, Clang 12) in
`sourcecode/Runtime/`. [README.md](../README.md) describes the tools, the
configurations and the scripts.

More detailed notes:

- [sourcecode/Runtime/Instructions/CLAUDE.md](../sourcecode/Runtime/Instructions/CLAUDE.md):
  the call instructions, the call-tag protocol and the generated functions
  that receive calls.
- [sourcecode/Runtime/Runtime/IMT/CLAUDE.md](../sourcecode/Runtime/Runtime/IMT/CLAUDE.md):
  IMT transitions (`--trans`), the IMT graph and the shared descriptors.
- [gtp-benchmark-monnom/README.md](../gtp-benchmark-monnom/README.md): the
  GTP ports, and the rules a MonNom program must follow so that all of its
  configurations work.

## Build

```bash
. ./setpath.sh        # in every new shell: PATH, MONNOMBASE, oneAPI
./build.sh            # nomc, nombench and nomproj, into monnombuild/
cd sourcecode/Runtime/build
cmake .. -DCMAKE_C_COMPILER=clang-12 -DCMAKE_CXX_COMPILER=clang++-12
make -j$(nproc)       # nom, into sourcecode/Runtime/
```

- Build `nom` with clang-12. A plain `cmake ..` in a new build folder takes
  GCC, and a `nom` built with GCC fails on a unary minus with an IR
  verification error.
- Dependencies: LLVM 12; Intel oneAPI TBB and VTune in `/opt/intel/oneapi`
  (CMake stops without VTune); Boehm GC (`libgc-dev`); pugixml
  (`libpugixml-dev`).
- Options: `-DCMAKE_BUILD_TYPE=Release|Debug` (default `Release`) and
  `-DNOM_BUILD_TYPE=Static|Shared` (default `Static`).
- CMake collects the sources with `GLOB_RECURSE`, so run `cmake` again after
  adding a file.

## Code style

- C++: `clang-format -style=file -i <file>` (clang-format 12) reads
  `sourcecode/Runtime/.clang-format`: LLVM style with 75 columns, 2-space
  indent, attached braces, `*` next to the name. Until commit `83dbbd71`
  the file was misspelled and never read, so the code was formatted at 80
  columns. Formatting a file again rewraps its lines that are longer than
  75 columns; keep those changes out of unrelated commits.
- MonNom (`.mn`): tabs, braces on their own lines. Comments start with `#`.
  `//` is not a comment, and `nomc` crashes on it.

## Runtime layout (`sourcecode/Runtime/`)

```
Runtime.cpp     — entry point
Common/         — NomBuilder, compile helpers, value conversions, CompileEnv
FileSystem/     — file I/O helpers
Instructions/   — one class per bytecode instruction; Compile() emits LLVM IR
IR/             — the loaded program
  CallTags/     — interface, record and lambda call-tags
  Callables/    — methods, static methods, constructors, record methods
  Data/         — classes, interfaces, records, lambdas, modules
  Types/        — type representations
Library/        — built-in classes: Int, Float, Bool, String, ArrayList, Timer, ...
Parse/          — bytecode and manifest reader, loader
Runtime/        — runtime subsystems
  Config/       — command-line flags (RTConfig)
  IMT/          — IMT transitions: bridge, graph, entry compiler
  Memory/       — Boehm GC allocators
  Statistics/   — cast statistics and function timings (-s, -t)
  Typing/       — casts, subtyping, disjointness
RuntimeData/    — run-time layout: headers, vtables, descriptors, IMT types
pugixml/        — bundled pugixml sources
```

## Key concepts

### Calls and call-tags

A call whose target is not known statically uses the IMT function type
`i8* (i8* callTag, i8* receiver, i8* slot1, ..., i8* slotN)`. Argument 0,
the call-tag, tells the callee which convention the caller used:

| Call-tag | Class | Role |
|---|---|---|
| Interface call-tag, the function `MONNOM_RT_ICT_<key>` | `NomInterfaceCallTag` | Passed by typed interface calls and typed raw invokes; one per interface method and signature. Called when the receiver has no direct implementation, it packs the arguments, calls the record call-tag (or, for a `this` method, the receiver back) and casts the result |
| Record call-tag, the function `MONNOM_RT_RCT_<name>/<typeargs>/<args>` | `NomRecordCallTag` | Called by the interface call-tag for a named method of a record. Finds the target by dynamic dispatch (`GenerateFindDynamicDispatcherPair`); with `--trans` it also calls the IMT bridge |
| Lambda call-tag, an odd constant | `NomLambdaCallTag` | Passed by dynamic calls; it only encodes the number of arguments and is never called |

All three derive from `CallTagExternally` (→ `AvailableExternally`), whose
`GetLLVMElement(mod)` defines the function in the first module that asks for
it and gives later modules an `available_externally` copy.

Class objects have complete IMTs (`MONNOM_RT_IMT_<class>_<slot>`). A
record's IMT starts with the default entries
`MONNOM_RT_RECORDIMT_<record>_<slot>`, which tail-call the call-tag. So a
typed interface call on a record goes: IMT slot → interface call-tag →
record call-tag → dynamic dispatch → method.

### IMT transitions (`--trans`)

Because of monotonicity, once a record has been used at an interface, the
method found for a call-tag stays valid. With `--trans` the record call-tag
calls the bridge `CPP_NOM_GetIMTTransition`
(`Runtime/IMT/NomVMIMTInterface.cpp`), which prepares an IMT entry that
calls the target directly:

- `NomIMTGraph`: one per record structure (`NomRecord`), shared by all
  records with that structure. `NomIMTNode`: a state of one IMT slot, with
  its entry, the call-tags the entry handles, and transitions to the nodes
  that handle one more call-tag.
- An entry `MONNOM_RT_RECORDIMT_<record>_<slot>_<n>` compares the incoming
  call-tag with each tag it handles, calls the matching target, and
  otherwise tail-calls the call-tag. It is compiled once per (node,
  call-tag), at once, on the thread whose call fell back
  (`IMTUtils::CompileIMTEntryFunction`). The background compiler
  (`NomIMTAsyncCompiler`) is disabled, and `--sync` has no effect.
- The object moves to a copy of its descriptor that holds the new entry
  (`MoveToNextDescriptor`). Descriptors are shared and never change once
  published. New records start on `NomRecord::StartDescriptor`, which gains
  every entry that is installed from it for a record method, so later
  records do not take that fallback again.

The tests and benchmarks use two modes: base (no flags) and transition
(`--trans --sync`; the scripts still pass `--sync`, which changes nothing
now).

## Conventions

- Namespaces: everything is in `Nom::Runtime`; IMT helpers are in
  `Nom::Runtime::IMTUtils`.
- IR is built with `NomBuilder` (a wrapper around `llvm::IRBuilder<>`).
  Calling convention `NOMCC` (`llvm::CallingConv::Fast`).
- Stack arrays in generated code: `CreateEntryAlloca`
  (`Common/CompileHelpers.h`) puts the `alloca` in the entry block; mark its
  use with `CreateLifetimeStart` and `CreateLifetimeEnd`. A
  `builder->CreateAlloca` in a method body reserves new stack space each time
  it runs, so a loop overflows the stack.
- `makealloca(T, n)` (`Common/Defs.h`) is a C++ `alloca` in the runtime's own
  stack frame, for temporary arrays while generating code. It emits no IR.
- Constants: `MakeInt32`, `MakeUInt(bits, value)`, `MakeInt<T>(value)`.
- `EnsurePacked`, `EnsurePackedUnpacked` and `WrapAsPointer`
  (`Common/TypeOperations.h`) convert between packed `dyn` values, the `i8*`
  argument slots and raw `i64`, `double` and `i1` values.
- `MakeInvariantLoad` and `MakeInvariantStore` add invariant metadata. Under
  `--trans`, IMT slots and the current vtable pointer must be read with plain
  loads (see the IMT notes).
- An error call in a hot generated function is a tail call to a `noinline`
  helper, so that the normal path needs no stack frame (see the Instructions
  notes).
- Memory: Boehm GC (`Runtime/Memory/`: `NomAlloc.h`, `BoehmAllocator.h`).
  IMT graphs, nodes and descriptors are plain memory that lives for the whole
  process.
- `nom -v` prints the generated LLVM IR. The Instructions notes list which
  code generates each function name.

## Testing

The scripts are in the root folder; [README.md](../README.md#tests-and-benchmarks)
describes their options.

- `./run-function.sh --compare` runs the function tests in
  `experiments/monnom/function` in both modes. Run it after every runtime
  change.
- `./run-benchmark.sh <test>` (`experiments/monnom`) and `./run-gtp.sh <test>`
  (`gtp-benchmark-monnom`) generate the configurations of a benchmark, run
  each once and compare the output with `expected.txt`.
- These two delete the benchmark's configurations and `results.csv` first,
  and with `--compare` they replace its measured times in `charts/`. Those
  folders hold the user's measured runs. To check correctness, copy
  `setpath.sh`, the run scripts, `collect.rkt`, `collect.sh`, `scripts/`,
  `monnombuild/`, `sourcecode/Runtime/nom` and the benchmark folders to a
  scratch folder and run there.
- A code-generation change that should not change behaviour: compare the
  `nom -v` output of the old and the new build on a few programs. Identical
  IR needs no further run.
- `run-selected.sh` measures performance and runs for days. Start it only
  when asked.

## Git workflow

- The default branch is `perf`; pull requests target it. Work happens on
  topic branches (now `sync`).
- `gtp-benchmarks` (the Typed Racket originals) and `gtp-benchmark-monnom`
  (the MonNom ports) are submodules. Never change `gtp-benchmarks`.
