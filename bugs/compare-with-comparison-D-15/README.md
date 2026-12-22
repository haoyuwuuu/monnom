# D-15: `==` between an `Int` or `dyn` value and a comparison makes invalid IR

| | |
|---|---|
| Ledger row | D-15, low-level |

**What goes wrong.** The runtime prints `Basic Block ... does not have terminator!` and aborts while it compiles the method (exit 134).

**When.** `==` has an `Int` or a `dyn` value on the left and a comparison on the right, `i == (x < y)` or `d == (x < y)`, or the comparison on the left and an `Int` on the right.

**What should happen.** The method should compile and run. `(x < y) == x`, with the operands swapped, and `==` between two comparisons work.

**From the analysis.** Reproduced in both modes; `(x < y) == d` and two comparisons work. The shared blocks `neqblock` and `errorBlock` are passed as out-parameters, and the switch overwrites the variable with the current block when it knows the kind of the value.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/RuntimeData/Headers/RefValueHeader.cpp:288-317`](../../sourcecode/Runtime/RuntimeData/Headers/RefValueHeader.cpp#L288-L317)
- [`sourcecode/Runtime/Instructions/BinOpInstruction.cpp:549-553`](../../sourcecode/Runtime/Instructions/BinOpInstruction.cpp#L549-L553)
- [`sourcecode/Runtime/Instructions/BinOpInstruction.cpp:650-654`](../../sourcecode/Runtime/Instructions/BinOpInstruction.cpp#L650-L654)
- [`sourcecode/Runtime/Instructions/BinOpInstruction.cpp:760-764`](../../sourcecode/Runtime/Instructions/BinOpInstruction.cpp#L760-L764)
- [`sourcecode/Runtime/Instructions/BinOpInstruction.cpp:853-857`](../../sourcecode/Runtime/Instructions/BinOpInstruction.cpp#L853-L857)
- [`sourcecode/Runtime/Instructions/BinOpInstruction.cpp:956-959`](../../sourcecode/Runtime/Instructions/BinOpInstruction.cpp#L956-L959)

## Program

`bugs/run.sh D-15` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### An `Int` is compared with a comparison

```text
$ nom -p . T
exit 134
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

EQ:                                               ; No predecessors!
  br label %REFEQOUT

errorBlock:                                       ; No predecessors!
  %0 = call %RT_NOM_RefValueHeader* @NOM_RT_Fail(i8* inttoptr (i64 5628898 to i8*))
  unreachable

REFEQOUT:                                         ; preds = %NEQ, %EQ
  %1 = phi i1 [ true, %EQ ], [ false, %NEQ ]
  %2 = zext i1 %1 to i32
  %3 = getelementptr [2 x { [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [1 x %RT_NOM_RefValueHeader*] }], [2 x { [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [1 x %RT_NOM_RefValueHeader*] }]* @RT_NOM_BOOLEANS, i32 0, i32 %2, i32 1
  %4 = call fastcc %RT_NOM_RefValueHeader* @"Bool_0$$$ToString$$0$$"(%RT_NOM_RefValueHeader* %3)
  %5 = call fastcc %RT_NOM_RefValueHeader* @"String_0$$$Print$$0$$"(%RT_NOM_RefValueHeader* %4)
  %6 = call fastcc %RT_NOM_RefValueHeader* @"String_0$$$Print$$0$$"(%RT_NOM_RefValueHeader* getelementptr inbounds ({ [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [1 x %RT_NOM_RefValueHeader*] }, { [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [1 x %RT_NOM_RefValueHeader*] }* @NOM_STR_0, i32 0, i32 1))
  ret %RT_NOM_RefValueHeader* getelementptr inbounds ({ [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [0 x %RT_NOM_RefValueHeader*] }, { [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [0 x %RT_NOM_RefValueHeader*] }* @RT_NOM_VOIDOBJ, i32 0, i32 1)
}
--- stderr
terminate called after throwing an instance of 'std::__cxx11::basic_string<char, std::char_traits<char>, std::allocator<char> >'

$ nom -p . --trans T
exit 134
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

EQ:                                               ; No predecessors!
  br label %REFEQOUT

errorBlock:                                       ; No predecessors!
  %0 = call %RT_NOM_RefValueHeader* @NOM_RT_Fail(i8* inttoptr (i64 5628898 to i8*))
  unreachable

REFEQOUT:                                         ; preds = %NEQ, %EQ
  %1 = phi i1 [ true, %EQ ], [ false, %NEQ ]
  %2 = zext i1 %1 to i32
  %3 = getelementptr [2 x { [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [1 x %RT_NOM_RefValueHeader*] }], [2 x { [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [1 x %RT_NOM_RefValueHeader*] }]* @RT_NOM_BOOLEANS, i32 0, i32 %2, i32 1
  %4 = call fastcc %RT_NOM_RefValueHeader* @"Bool_0$$$ToString$$0$$"(%RT_NOM_RefValueHeader* %3)
  %5 = call fastcc %RT_NOM_RefValueHeader* @"String_0$$$Print$$0$$"(%RT_NOM_RefValueHeader* %4)
  %6 = call fastcc %RT_NOM_RefValueHeader* @"String_0$$$Print$$0$$"(%RT_NOM_RefValueHeader* getelementptr inbounds ({ [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [1 x %RT_NOM_RefValueHeader*] }, { [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [1 x %RT_NOM_RefValueHeader*] }* @NOM_STR_0, i32 0, i32 1))
  ret %RT_NOM_RefValueHeader* getelementptr inbounds ({ [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [0 x %RT_NOM_RefValueHeader*] }, { [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [0 x %RT_NOM_RefValueHeader*] }* @RT_NOM_VOIDOBJ, i32 0, i32 1)
}
--- stderr
terminate called after throwing an instance of 'std::__cxx11::basic_string<char, std::char_traits<char>, std::allocator<char> >'
```
