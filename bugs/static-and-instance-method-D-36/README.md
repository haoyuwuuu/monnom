# D-36: A static and an instance method with the same name and parameters get one symbol

| | |
|---|---|
| Ledger row | D-36, low-level |

**What goes wrong.** `nomc` accepts it. Both methods get the same LLVM symbol, and the runtime aborts with `Incorrect number of arguments passed to called function!` (exit 134).

**When.** A class has a static method and an instance method with the same name and parameters.

**What should happen.** `nomc` should reject the two methods, or they should get different symbols, so that the program prints `6` and `500`.

**From the analysis.** Reproduced in both modes.

**Code** (commit `fd223bca`):

- [`sourcecode/Runtime/IR/Callables/NomCallable.cpp:94-116`](../../sourcecode/Runtime/IR/Callables/NomCallable.cpp#L94-L116)
- [`sourcecode/Runtime/IR/Data/NomClass.cpp:129-136`](../../sourcecode/Runtime/IR/Data/NomClass.cpp#L129-L136)
- [`sourcecode/Runtime/Instructions/CallCheckedStaticMethod.cpp:50`](../../sourcecode/Runtime/Instructions/CallCheckedStaticMethod.cpp#L50)
- [`sourcecode/TypeChecker/TDClass.cs:147-156`](../../sourcecode/TypeChecker/TDClass.cs#L147-L156)
- [`sourcecode/TypeChecker/TDClass.cs:198-215`](../../sourcecode/TypeChecker/TDClass.cs#L198-L215)

## Program

`bugs/run.sh D-36` compiles and runs it in a temporary folder and compares the output with `output.txt`. The output below was recorded on 2026-12-22 with the `nom` built from commit `fd223bca`. `<address>` stands for a number that changes from run to run.

### A static and an instance method with one name

```text
$ nom -p . T
exit 134
Incorrect number of arguments passed to called function!
  %15 = call fastcc i64 @"A_0$$$F$$0$$CInt_0$$$"(%RT_NOM_RefValueHeader* %packedInt)
Could not verify static method!define fastcc %RT_NOM_RefValueHeader* @"Main_0$$$Main$$0$$"() {
"Main_0$$$Main$$0$$$start":
  %0 = call %RT_NOM_RefValueHeader* @CPP_NOM_NEWALLOC(i64 1, i64 0)
  %1 = getelementptr %RT_NOM_RefValueHeader, %RT_NOM_RefValueHeader* %0, i32 0, i32 0
  store atomic %RT_NOM_InterfaceVTable* getelementptr inbounds (<{ [1 x i64], [1 x i8*], %RT_NOM_ClassDescriptorType, %MONNOM_CLSDD_A_0, %MONNOM_CLSSUPERS_A_0 }>, <{ [1 x i64], [1 x i8*], %RT_NOM_ClassDescriptorType, %MONNOM_CLSDD_A_0, %MONNOM_CLSSUPERS_A_0 }>* @NOM_CD_A_0, i32 0, i32 2, i32 0), %RT_NOM_InterfaceVTable** %1 unordered, align 8, !invariant.group !0
  %2 = call fastcc %RT_NOM_RefValueHeader* @"A_0$$$_Constructor_A_0_0$$0$$"(%RT_NOM_RefValueHeader* %0)
  %3 = getelementptr %RT_NOM_RefValueHeader, %RT_NOM_RefValueHeader* %2, i32 0, i32 0
  %4 = load atomic %RT_NOM_InterfaceVTable*, %RT_NOM_InterfaceVTable** %3 unordered, align 8, !invariant.group !0
  %5 = bitcast %RT_NOM_InterfaceVTable* %4 to %RT_NOM_ClassDescriptorType*
  %6 = bitcast %RT_NOM_ClassDescriptorType* %5 to %RT_NOM_InterfaceVTable*
  %7 = getelementptr %RT_NOM_InterfaceVTable, %RT_NOM_InterfaceVTable* %6, i32 0, i32 0, i32 -1
  %MethodPointer = load i8*, i8** %7, align 8, !invariant.group !0
  %8 = bitcast i8* %MethodPointer to i64 (%RT_NOM_RefValueHeader*, i64)*
  %"calling F" = call fastcc i64 %8(%RT_NOM_RefValueHeader* %2, i64 5)
  %9 = call fastcc %RT_NOM_RefValueHeader* @"Int_0$$$ToString$$0$$"(i64 %"calling F")
  %10 = call fastcc %RT_NOM_RefValueHeader* @"String_0$$$Print$$0$$"(%RT_NOM_RefValueHeader* %9)
  %11 = call i1 @llvm.expect.i1(i1 true, i1 true)
  br i1 true, label %maskIntBlock, label %boxIntBlock, !prof !1

maskIntBlock:                                     ; preds = %"Main_0$$$Main$$0$$$start"
  br label %packedIntBlock

boxIntBlock:                                      ; preds = %"Main_0$$$Main$$0$$$start"
  %boxedInt = call %RT_NOM_RefValueHeader* @CPP_NOM_NEWALLOC(i64 1, i64 0)
  %12 = getelementptr %RT_NOM_RefValueHeader, %RT_NOM_RefValueHeader* %boxedInt, i32 0, i32 0
  store atomic %RT_NOM_InterfaceVTable* getelementptr inbounds (<{ [7 x i64], [3 x i8*], %RT_NOM_ClassDescriptorType, %MONNOM_CLSDD_Int_0, %MONNOM_CLSSUPERS_Int_0 }>, <{ [7 x i64], [3 x i8*], %RT_NOM_ClassDescriptorType, %MONNOM_CLSDD_Int_0, %MONNOM_CLSSUPERS_Int_0 }>* @NOM_CD_Int_0, i32 0, i32 2, i32 0), %RT_NOM_InterfaceVTable** %12 unordered, align 8, !invariant.group !0
  %13 = bitcast %RT_NOM_RefValueHeader* %boxedInt to %RT_NOM_ObjectHeader*
  %14 = getelementptr %RT_NOM_ObjectHeader, %RT_NOM_ObjectHeader* %13, i32 0, i32 2, i32 0
  store atomic %RT_NOM_RefValueHeader* inttoptr (i64 5 to %RT_NOM_RefValueHeader*), %RT_NOM_RefValueHeader** %14 unordered, align 8
  br label %packedIntBlock

packedIntBlock:                                   ; preds = %boxIntBlock, %maskIntBlock
  %packedInt = phi %RT_NOM_RefValueHeader* [ inttoptr (i64 23 to %RT_NOM_RefValueHeader*), %maskIntBlock ], [ %boxedInt, %boxIntBlock ]
  %15 = call fastcc i64 @"A_0$$$F$$0$$CInt_0$$$"(%RT_NOM_RefValueHeader* %packedInt)
  %16 = call fastcc %RT_NOM_RefValueHeader* @"Int_0$$$ToString$$0$$"(i64 %15)
  %17 = call fastcc %RT_NOM_RefValueHeader* @"String_0$$$Print$$0$$"(%RT_NOM_RefValueHeader* %16)
  ret %RT_NOM_RefValueHeader* getelementptr inbounds ({ [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [0 x %RT_NOM_RefValueHeader*] }, { [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [0 x %RT_NOM_RefValueHeader*] }* @RT_NOM_VOIDOBJ, i32 0, i32 1)
}
--- stderr
terminate called after throwing an instance of 'std::__cxx11::basic_string<char, std::char_traits<char>, std::allocator<char> >'

$ nom -p . --trans T
exit 134
Incorrect number of arguments passed to called function!
  %15 = call fastcc i64 @"A_0$$$F$$0$$CInt_0$$$"(%RT_NOM_RefValueHeader* %packedInt)
Could not verify static method!define fastcc %RT_NOM_RefValueHeader* @"Main_0$$$Main$$0$$"() {
"Main_0$$$Main$$0$$$start":
  %0 = call %RT_NOM_RefValueHeader* @CPP_NOM_NEWALLOC(i64 1, i64 0)
  %1 = getelementptr %RT_NOM_RefValueHeader, %RT_NOM_RefValueHeader* %0, i32 0, i32 0
  store atomic %RT_NOM_InterfaceVTable* getelementptr inbounds (<{ [1 x i64], [1 x i8*], %RT_NOM_ClassDescriptorType, %MONNOM_CLSDD_A_0, %MONNOM_CLSSUPERS_A_0 }>, <{ [1 x i64], [1 x i8*], %RT_NOM_ClassDescriptorType, %MONNOM_CLSDD_A_0, %MONNOM_CLSSUPERS_A_0 }>* @NOM_CD_A_0, i32 0, i32 2, i32 0), %RT_NOM_InterfaceVTable** %1 unordered, align 8, !invariant.group !0
  %2 = call fastcc %RT_NOM_RefValueHeader* @"A_0$$$_Constructor_A_0_0$$0$$"(%RT_NOM_RefValueHeader* %0)
  %3 = getelementptr %RT_NOM_RefValueHeader, %RT_NOM_RefValueHeader* %2, i32 0, i32 0
  %4 = load atomic %RT_NOM_InterfaceVTable*, %RT_NOM_InterfaceVTable** %3 unordered, align 8, !invariant.group !0
  %5 = bitcast %RT_NOM_InterfaceVTable* %4 to %RT_NOM_ClassDescriptorType*
  %6 = bitcast %RT_NOM_ClassDescriptorType* %5 to %RT_NOM_InterfaceVTable*
  %7 = getelementptr %RT_NOM_InterfaceVTable, %RT_NOM_InterfaceVTable* %6, i32 0, i32 0, i32 -1
  %MethodPointer = load i8*, i8** %7, align 8, !invariant.group !0
  %8 = bitcast i8* %MethodPointer to i64 (%RT_NOM_RefValueHeader*, i64)*
  %"calling F" = call fastcc i64 %8(%RT_NOM_RefValueHeader* %2, i64 5)
  %9 = call fastcc %RT_NOM_RefValueHeader* @"Int_0$$$ToString$$0$$"(i64 %"calling F")
  %10 = call fastcc %RT_NOM_RefValueHeader* @"String_0$$$Print$$0$$"(%RT_NOM_RefValueHeader* %9)
  %11 = call i1 @llvm.expect.i1(i1 true, i1 true)
  br i1 true, label %maskIntBlock, label %boxIntBlock, !prof !1

maskIntBlock:                                     ; preds = %"Main_0$$$Main$$0$$$start"
  br label %packedIntBlock

boxIntBlock:                                      ; preds = %"Main_0$$$Main$$0$$$start"
  %boxedInt = call %RT_NOM_RefValueHeader* @CPP_NOM_NEWALLOC(i64 1, i64 0)
  %12 = getelementptr %RT_NOM_RefValueHeader, %RT_NOM_RefValueHeader* %boxedInt, i32 0, i32 0
  store atomic %RT_NOM_InterfaceVTable* getelementptr inbounds (<{ [7 x i64], [3 x i8*], %RT_NOM_ClassDescriptorType, %MONNOM_CLSDD_Int_0, %MONNOM_CLSSUPERS_Int_0 }>, <{ [7 x i64], [3 x i8*], %RT_NOM_ClassDescriptorType, %MONNOM_CLSDD_Int_0, %MONNOM_CLSSUPERS_Int_0 }>* @NOM_CD_Int_0, i32 0, i32 2, i32 0), %RT_NOM_InterfaceVTable** %12 unordered, align 8, !invariant.group !0
  %13 = bitcast %RT_NOM_RefValueHeader* %boxedInt to %RT_NOM_ObjectHeader*
  %14 = getelementptr %RT_NOM_ObjectHeader, %RT_NOM_ObjectHeader* %13, i32 0, i32 2, i32 0
  store atomic %RT_NOM_RefValueHeader* inttoptr (i64 5 to %RT_NOM_RefValueHeader*), %RT_NOM_RefValueHeader** %14 unordered, align 8
  br label %packedIntBlock

packedIntBlock:                                   ; preds = %boxIntBlock, %maskIntBlock
  %packedInt = phi %RT_NOM_RefValueHeader* [ inttoptr (i64 23 to %RT_NOM_RefValueHeader*), %maskIntBlock ], [ %boxedInt, %boxIntBlock ]
  %15 = call fastcc i64 @"A_0$$$F$$0$$CInt_0$$$"(%RT_NOM_RefValueHeader* %packedInt)
  %16 = call fastcc %RT_NOM_RefValueHeader* @"Int_0$$$ToString$$0$$"(i64 %15)
  %17 = call fastcc %RT_NOM_RefValueHeader* @"String_0$$$Print$$0$$"(%RT_NOM_RefValueHeader* %16)
  ret %RT_NOM_RefValueHeader* getelementptr inbounds ({ [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [0 x %RT_NOM_RefValueHeader*] }, { [0 x %LLVMRTTypeHead*], %RT_NOM_RefValueHeader, [0 x %RT_NOM_RefValueHeader*] }* @RT_NOM_VOIDOBJ, i32 0, i32 1)
}
--- stderr
terminate called after throwing an instance of 'std::__cxx11::basic_string<char, std::char_traits<char>, std::allocator<char> >'
```
