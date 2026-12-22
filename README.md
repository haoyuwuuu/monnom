# MonNom

MonNom is a gradually typed, object-oriented language with monotonic semantics. A program can use untyped (`dyn`) values, records and lambdas where an interface type is expected. Once a value has been used as an interface, it keeps that type, so the runtime knows more and more about the types of the values while the program runs.

This repository has the compiler, the runtime, a generator for partly typed versions of a program, and the benchmarks and scripts that measure them.

- [Repository layout](#repository-layout)
- [Requirements](#requirements)
- [Building](#building)
- [Running a program](#running-a-program)
- [Typed and untyped configurations](#typed-and-untyped-configurations)
- [Tests and benchmarks](#tests-and-benchmarks)
- [TODO](#todo)
- [Bugs](#bugs)

## Repository layout

| Path | Contents |
|---|---|
| [sourcecode/NomC](sourcecode/NomC), [Parser](sourcecode/Parser), [TypeChecker](sourcecode/TypeChecker), [Language](sourcecode/Language), [Bytecode](sourcecode/Bytecode), [Common](sourcecode/Common) | `nomc`, the compiler (C#). It type-checks a project and writes a bytecode file (`.mnil`) for each class and interface, and a manifest |
| [sourcecode/BenchmarkGenerator](sourcecode/BenchmarkGenerator) | `nombench`, which makes the partly typed configurations of a program |
| [sourcecode/NomProject](sourcecode/NomProject) | `nomproj`, which creates and edits project files (`.mnp`) |
| [sourcecode/Runtime](sourcecode/Runtime) | `nom`, the runtime (C++17, LLVM 12). It loads the bytecode and compiles it with a JIT compiler. [.claude/CLAUDE.md](.claude/CLAUDE.md) gives an overview of its call tags and interface method tables (IMT); [Instructions/CLAUDE.md](sourcecode/Runtime/Instructions/CLAUDE.md) describes the calls and [Runtime/IMT/CLAUDE.md](sourcecode/Runtime/Runtime/IMT/CLAUDE.md) the IMT transitions in detail |
| [monnombuild](monnombuild) | The built C# tools, and the scripts `nomc`, `nombench` and `nomproj` that start them |
| [experiments/monnom](experiments/monnom) | The MonNom benchmarks deltablue, float, havlak, lambdas, richards, sieve, sort and splay. `function/` has the function tests |
| `experiments/csharp`, `java`, `node`, `higgs`, `racket`, `grift`, `reticulated`, `nom` | sieve, sort and float in other languages (not every program in every language), for comparison |
| [gtp-benchmarks](gtp-benchmarks) | Submodule: the Gradual Typing Performance benchmarks in Typed Racket |
| [gtp-benchmark-monnom](gtp-benchmark-monnom) | Submodule: the ports of these benchmarks to MonNom. [Its README](gtp-benchmark-monnom/README.md) describes the ports and how to check them |
| [scripts/python](scripts/python) | Charts, lattices and tables of the measured times |
| [scripts/shell](scripts/shell) | The comparison with other languages |
| [nom](nom) | Binaries of Nom, for `experiments/nom` |
| [documentation](documentation) | The guide to the OOPSLA 2021 artifact (`documentation.tex`, `documentation.pdf`). It describes that release, on the branch `release/oopsla21-2024`, with its VirtualBox image and the scripts that are now in `scripts/shell` |

## Requirements

Ubuntu 22.04 with:

- clang-12, LLVM 12 and CMake
- Boehm GC (`libgc-dev`) and pugixml (`libpugixml-dev`)
- Intel oneAPI with TBB and VTune, in `/opt/intel/oneapi`
- the .NET 8 SDK
- Racket, which `setpath.sh` calls. The Racket and Grift experiments also need it (`raco pkg install grift`)
- Python 3 with pandas, plotly and kaleido, for the charts

The [Dockerfile](Dockerfile) sets up this environment. [prerequisites.sh](prerequisites.sh) is older: it installs .NET Core 3.1, which the build does not use any more, and no CMake.

## Building

In the root folder:

```bash
. ./setpath.sh    # in every new shell
./build.sh        # nomc, nombench and nomproj, into monnombuild/
cd sourcecode/Runtime
mkdir -p build && cd build
cmake .. -DCMAKE_C_COMPILER=clang-12 -DCMAKE_CXX_COMPILER=clang++-12
make -j$(nproc)   # nom, into sourcecode/Runtime/
```

`setpath.sh` puts `monnombuild/` and `sourcecode/Runtime/` on the `PATH`, sets `MONNOMBASE` to the root folder and loads the oneAPI environment, which `nom` needs for `libtbb.so`.

Build `nom` with clang-12 as above. A plain `cmake ..` takes GCC, and a `nom` built with GCC fails on a unary minus with an IR verification error. Other CMake options: `-DCMAKE_BUILD_TYPE=Release|Debug` (default `Release`) and `-DNOM_BUILD_TYPE=Static|Shared` (default `Static`).

## Running a program

A program is a project: some `.mn` files and a project file `<Name>.mnp` that lists them and names the main class. A small example, `Main.mn`:

```
interface IPoint
{
	fun X() : Int;
}

class Point implements IPoint
{
	private Int x;
	public constructor(Int x0)
	{
		x = x0;
	}
	public fun X() : Int
	{
		return x;
	}
}

class Main
{
	public static fun Main() : Void
	{
		IPoint p = new Point(3);
		dyn r = new (Int x = 4)
		{
			fun X() : Int { return x; }
		};
		IPoint q = r;
		(p.X() + q.X()).ToString().Print();
	}
}
```

`p` is an object of a class. `r` is a record with a field and a method, and has no type. `IPoint q = r` makes it an `IPoint` for the rest of the run. Comments start with `#`; `//` is not a comment, and `nomc` crashes on it.

In the folder of `Main.mn`:

```bash
nomproj create Hello "*.mn"    # Hello.mnp with all .mn files of the folder
nomproj setmain Hello Main
nomc -p $PWD --project Hello    # IPoint_0.mnil, Main_0.mnil, Point_0.mnil, Hello.manifest
nom -p $PWD -o3 Hello           # prints 7
```

The options of `nom` come before the project name. Arguments after it go to the program.

| Option | Effect |
|---|---|
| `-p DIR` | The folder of the project |
| `-o0` to `-o3` | LLVM optimization level |
| `--trans` | IMT transitions: interface calls on records add entries to the record's interface method table while the program runs, so later calls skip the slow path. This includes methods that a lambda field of the record implements, but not calls on a lambda itself |
| `--sync` | Accepted but has no effect: IMT entries are always compiled at once, on the thread whose call needs them (the background compiler is disabled) |
| `-w`, `-wN` | Run the program 1 or N times before the measured run |
| `-v` | Print the LLVM IR that `nom` generates |
| `-t`; `-s`, `-s1` to `-s4` | Print timings; also cast statistics |

**Base mode** runs without these flags, **transition mode** with `--trans --sync`. The tests and benchmarks use these two modes. The scripts do not use `--trans` without `--sync`.

## Typed and untyped configurations

`nombench` takes a fully typed program and makes partly typed versions of it, called configurations:

```bash
nombench --path $PWD --project Hello --byfile
```

Each configuration goes into a folder `.BM_<letters>` in the project folder, compiled and ready for `nom`. The name has one letter for each class and interface, ordered by their full names:

| Letter | The class or interface is |
|---|---|
| `C`, `D` | a typed or untyped class |
| `S` | replaced by records where the program creates its objects |
| `L` | replaced by lambdas, which is possible for a class whose only method is `this` |
| `I`, `J`, `K` | a typed, untyped or removed interface |

With `--byfile`, the classes and interfaces of a file change together, and each file has up to three variants. Without it, every class and interface changes on its own, which gives many more configurations. With `-r N`, `nombench` also runs every configuration N times.

Where the program uses a type that a configuration removes, the configuration uses `dyn`. In a type argument, such as `Box<INum>`, it uses the bound of a type parameter that the program passes the type to, because `nomc` rejects `dyn` for a parameter with a bound. It uses the same type everywhere, because `Box<INum>` and `Box<dyn>` do not match at run time. `nombench` drops a configuration that it cannot write, and prints "INVALID CONFIGURATION... DROPPED!". An example is a class that implements `IList<INum>` in a configuration without `INum`.

The [README of the GTP ports](gtp-benchmark-monnom/README.md#rules-for-ports) lists the rules that a program has to follow so that all of its configurations work.

## Tests and benchmarks

The scripts are in the root folder. The comment at the top of each script lists its options.

| Script | What it does |
|---|---|
| [run-function.sh](run-function.sh) `[TEST...]` | Compiles and runs the function tests in `experiments/monnom/function`. With `--compare`, it runs each test in both modes and compares the outputs |
| [run-benchmark.sh](run-benchmark.sh) `<test\|all>` | Generates the configurations of a benchmark in `experiments/monnom`, runs each of them once, and compares the result with `expected.txt` |
| [run-gtp.sh](run-gtp.sh) `<test\|all>` | The same for the GTP ports in `gtp-benchmark-monnom` |
| [run-selected.sh](run-selected.sh) | Measures the chosen benchmarks: every configuration in both modes, several runs each, with charts and tables. It runs itself through `bench-cpus.sh` and takes days |
| [bench-cpus.sh](bench-cpus.sh) `COMMAND` | Runs a command on CPUs 0 and 1 at a fixed 2400 MHz and keeps other processes off these CPUs |

```bash
./run-function.sh --compare
./run-benchmark.sh sort                       # base mode
./run-benchmark.sh sort -- --trans --sync     # transition mode
./run-gtp.sh all --dry-run                    # only generate the configurations
./run-gtp.sh all --clean                      # delete what was generated
```

`run-benchmark.sh` and `run-gtp.sh` delete the configurations of a benchmark and generate them again. With `--compare`, they also replace the measured times of the benchmark in `charts/`. To check results without losing measurements, run them in a copy of the repository. `gtp-benchmark-monnom/tools/runall.sh` checks all GTP configurations in both modes, several at a time, and does not write to `charts/`.

The comparison with other languages uses `run-sieve.sh`, `run-sort.sh` and `run-float.sh` in `scripts/shell`.

## TODO

Features that are missing or only partly implemented. There is no plan to work on them now.

- [ ] **Type test `if (x : T)`.** It parses, but `nomc` crashes with `NotImplementedException`: `VisitIfTypeStmt` in [CodeTransformer.cs](sourcecode/TypeChecker/CodeTransformer.cs) is not written.
- [ ] **Nullable types (`T?`).** Fields, local variables and return types such as `String?` work. `ifobj` and `ifnull`, casts from `T?` to `T`, nullable parameters of instance and record methods, and `T?` with a type variable in generic code do not. Use `dyn` for a value that can be `null`.
- [ ] **Signature check of lambdas at a cast (`--dolambdasigchecks`).** The check was never written: `GenerateMonotonicStructuralCast` in [StructuralValueHeader.cpp](sourcecode/Runtime/RuntimeData/Headers/StructuralValueHeader.cpp) creates a block for it and leaves the block empty. With the flag, `nom` aborts with "Basic Block in function … does not have terminator!" when it compiles a cast to an interface with a `this` method, such as `F f = (Int x) => x + 1`. The flag is off by default.

## Bugs

Bugs that have to be fixed. The list is empty at the moment.
