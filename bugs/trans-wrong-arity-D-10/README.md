# D-10: With `--trans`, a record method called with the wrong number of arguments throws an uncaught C++ exception

| | |
|---|---|
| Ledger row | D-10, protocol, Scenario 6 of the modeling brief |
| Phase 3 | model checking found it: Bug 10 of [`bug-report.md`](../specular/spec/bug-report.md), severity Medium, invariant `TransEqualsBase`, config `hunt-variants/s6_modes_v2.cfg` |

**What goes wrong.** The message goes to stderr and an uncaught C++ exception ends the program with exit 134. Base mode prints `Called record method F with invalid number of arguments!` and exits 1.

**When.** With `--trans`, a record method is called through an interface method of the same name with another number of parameters.

**What should happen.** Both modes should print `Called record method F with invalid number of arguments!` and exit 1. `sourcecode/Runtime/Runtime/IMT/CLAUDE.md` says that this output is the same in every mode.

**From the analysis.** Reproduced; `Runtime/IMT/CLAUDE.md:92` states that the output of this error is the same in every mode.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Runtime/IMT/NomIMTUtils.cpp:77-83`](../../sourcecode/Runtime/Runtime/IMT/NomIMTUtils.cpp#L77-L83)

## Program

`bugs/run.sh D-10` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### Wrong arity; base mode and `--trans` differ

```text
$ nom -p . T
exit 1


ERROR!
Called record method F with invalid number of arguments!Aborting...

------------------------------------------------------

$ nom -p . --trans T
exit 134
--- stderr
Called record method F with invalid number of arguments
terminate called after throwing an instance of 'std::exception*'
```
