# D-22: A program class named like a built-in class (`Object`, or `Range` with a range) shares its descriptor

| | |
|---|---|
| Ledger row | D-22, low-level |

**What goes wrong.** Both classes use the symbol `NOM_CD_<name>`, so objects of the program's class get the descriptor of the built-in one, or the other way round: exit 139, `Called invalid IMT method!` or `No such method!`.

**When.** A program declares a class `Object`, or a class `Range` and also uses a range such as `[1..3]`.

**What should happen.** A program class named `Object` should work like any other class and print `7`, or `nomc` should reject the name.

**From the analysis.** Reproduced in both modes. Programs with their own `Timer`, `ArrayList` or `Fun`, and a `Range` without a range expression, work.

**Note.** `nomc` sees the clash: it prints `Object<> is an ambiguous reference. Object_0 chosen. Other potential candidates are: Object_0`, takes the program's class (only that one has the constructor `Object(Int)` and the method `N`), and compiles. `bugs/run.sh` does not show this warning, because it prints the output of `nomc` only when compiling fails. With the class renamed to `Counter`, the same program prints `7` in both modes.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/IR/Data/NomClass.cpp:320-361`](../../sourcecode/Runtime/IR/Data/NomClass.cpp#L320-L361)
- [`sourcecode/Runtime/IR/AvailableExternally.h:20-33`](../../sourcecode/Runtime/IR/AvailableExternally.h#L20-L33)
- [`sourcecode/Runtime/IR/Data/NomClass.h:48-50`](../../sourcecode/Runtime/IR/Data/NomClass.h#L48-L50)

## Program

`bugs/run.sh D-22` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### A program class with the name `Object`

```text
$ nom -p . T
exit 139

$ nom -p . --trans T
exit 139
```
