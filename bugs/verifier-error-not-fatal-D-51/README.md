# D-51: An LLVM verifier error is fatal only with `-v`

| | |
|---|---|
| Ledger row | D-51, low-level |

**What goes wrong.** The error is printed on the program's output and the invalid module is compiled and run; only `-v` makes it fatal.

**When.** The LLVM verifier reports an error for a module and `-v` is not given.

**What should happen.** A verifier error should stop the run also without `-v`, and the message should not go to the program's output.

**From the analysis.** Reproduced in both modes with `new ArrayList<Int?>()`: exit 0 without `-v`, exit 134 with it.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/Runtime/NomJIT.cpp:401-408`](../../sourcecode/Runtime/Runtime/NomJIT.cpp#L401-L408)
- [`sourcecode/Runtime/RuntimeData/RTModule.cpp:150-158`](../../sourcecode/Runtime/RuntimeData/RTModule.cpp#L150-L158)

## Program

`bugs/run.sh D-51` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### Invalid IR for `ArrayList<Int?>`; used for D-51 and D-66

The commands are in `commands`.

```text
$ nom -p . T
exit 0
Incorrect number of arguments passed to called function!
  %9 = musttail call fastcc %RT_NOM_RefValueHeader* %castfun(%LLVMRTTypeHead* %7, %RT_NOM_RefValueHeader* %1, i8* null, i8* null)
define fastcc %RT_NOM_RefValueHeader* @MONNOM_RT_TYPECAST_MAYBE(%LLVMRTTypeHead* %0, %RT_NOM_RefValueHeader* %1) {
  %3 = ptrtoint %RT_NOM_RefValueHeader* %1 to i64
  %isNull = icmp eq i64 %3, ptrtoint (%RT_NOM_RefValueHeader* getelementptr inbounds ({ [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [0 x %RT_NOM_RefValueHeader*] }, { [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [0 x %RT_NOM_RefValueHeader*] }* @RT_NOM_NULLOBJ, i32 0, i32 1) to i64)
  %4 = call i1 @llvm.expect.i1(i1 %isNull, i1 true)
  br i1 %isNull, label %success, label %recurse, !prof !0

success:                                          ; preds = %2
  ret %RT_NOM_RefValueHeader* %1

recurse:                                          ; preds = %2
  %5 = bitcast %LLVMRTTypeHead* %0 to %LLVMRTMaybeType*
  %6 = getelementptr %LLVMRTMaybeType, %LLVMRTMaybeType* %5, i32 0, i32 1
  %7 = load atomic %LLVMRTTypeHead*, %LLVMRTTypeHead** %6 unordered, align 8
  %8 = getelementptr %LLVMRTTypeHead, %LLVMRTTypeHead* %7, i32 0, i32 3
  %castfun = load atomic %RT_NOM_RefValueHeader* (%LLVMRTTypeHead*, %RT_NOM_RefValueHeader*)*, %RT_NOM_RefValueHeader* (%LLVMRTTypeHead*, %RT_NOM_RefValueHeader*)** %8 unordered, align 8, !invariant.group !1
  %9 = musttail call fastcc %RT_NOM_RefValueHeader* %castfun(%LLVMRTTypeHead* %7, %RT_NOM_RefValueHeader* %1, i8* null, i8* null)
  ret %RT_NOM_RefValueHeader* %9
}
end
--- stderr
Incorrect number of arguments passed to called function!
  %9 = musttail call fastcc %RT_NOM_RefValueHeader* %castfun(%LLVMRTTypeHead* %7, %RT_NOM_RefValueHeader* %1, i8* null, i8* null)
Incorrect number of arguments passed to called function!
  %7 = musttail call fastcc %RT_NOM_RefValueHeader* %castfun(%LLVMRTTypeHead* %5, %RT_NOM_RefValueHeader* %1, i8* null, i8* null)

$ nom -p . --trans T
exit 0
Incorrect number of arguments passed to called function!
  %9 = musttail call fastcc %RT_NOM_RefValueHeader* %castfun(%LLVMRTTypeHead* %7, %RT_NOM_RefValueHeader* %1, i8* null, i8* null)
define fastcc %RT_NOM_RefValueHeader* @MONNOM_RT_TYPECAST_MAYBE(%LLVMRTTypeHead* %0, %RT_NOM_RefValueHeader* %1) {
  %3 = ptrtoint %RT_NOM_RefValueHeader* %1 to i64
  %isNull = icmp eq i64 %3, ptrtoint (%RT_NOM_RefValueHeader* getelementptr inbounds ({ [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [0 x %RT_NOM_RefValueHeader*] }, { [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [0 x %RT_NOM_RefValueHeader*] }* @RT_NOM_NULLOBJ, i32 0, i32 1) to i64)
  %4 = call i1 @llvm.expect.i1(i1 %isNull, i1 true)
  br i1 %isNull, label %success, label %recurse, !prof !0

success:                                          ; preds = %2
  ret %RT_NOM_RefValueHeader* %1

recurse:                                          ; preds = %2
  %5 = bitcast %LLVMRTTypeHead* %0 to %LLVMRTMaybeType*
  %6 = getelementptr %LLVMRTMaybeType, %LLVMRTMaybeType* %5, i32 0, i32 1
  %7 = load atomic %LLVMRTTypeHead*, %LLVMRTTypeHead** %6 unordered, align 8
  %8 = getelementptr %LLVMRTTypeHead, %LLVMRTTypeHead* %7, i32 0, i32 3
  %castfun = load atomic %RT_NOM_RefValueHeader* (%LLVMRTTypeHead*, %RT_NOM_RefValueHeader*)*, %RT_NOM_RefValueHeader* (%LLVMRTTypeHead*, %RT_NOM_RefValueHeader*)** %8 unordered, align 8, !invariant.group !1
  %9 = musttail call fastcc %RT_NOM_RefValueHeader* %castfun(%LLVMRTTypeHead* %7, %RT_NOM_RefValueHeader* %1, i8* null, i8* null)
  ret %RT_NOM_RefValueHeader* %9
}
end
--- stderr
Incorrect number of arguments passed to called function!
  %9 = musttail call fastcc %RT_NOM_RefValueHeader* %castfun(%LLVMRTTypeHead* %7, %RT_NOM_RefValueHeader* %1, i8* null, i8* null)
Incorrect number of arguments passed to called function!
  %7 = musttail call fastcc %RT_NOM_RefValueHeader* %castfun(%LLVMRTTypeHead* %5, %RT_NOM_RefValueHeader* %1, i8* null, i8* null)

$ nom -p . -v T > /dev/null
exit 134
--- stderr
terminate called after throwing an instance of 'std::exception*'
```
