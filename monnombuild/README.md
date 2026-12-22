# monnombuild

The built C# tools and the scripts that start them. `./build.sh` in the root folder builds the tools into this folder, and `setpath.sh` puts it on the `PATH`. Only the three scripts and this README are in git.

| Script | Starts |
|---|---|
| `nomc` | the compiler, `NomC/bin/Release/netcoreapp8.0/nomc.dll` |
| `nombench` | the generator of configurations, `BenchmarkGenerator/bin/Release/netcoreapp8.0/BenchmarkGenerator.dll` |
| `nomproj` | the project tool, `NomProject/Release/netcoreapp8.0/NomProject.dll` |

The scripts find the folder through `MONNOMBASE`, which `setpath.sh` sets. The other folders hold the libraries the tools are built from (`Parser`, `TypeChecker`, `Bytecode`, ...).
