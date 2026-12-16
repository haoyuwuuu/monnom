#pragma once
#include "AvailableExternally.h"
#include "NomBuilder.h"
#include "NomTypeDecls.h"
#include "NomValue.h"
#include "RTSubstStack.h"

namespace Nom {
namespace Runtime {
class CompileEnv;

class RTCast {
private:
public:
  static llvm::FunctionType *GetAdjustFunctionType();
  static llvm::Value *
  GenerateMonotonicCast(NomBuilder &builder, CompileEnv *env, NomValue &value,
                        NomClassTypeRef type,
                        llvm::BasicBlock *failBlock = nullptr);
  static llvm::Value *GenerateMonotonicCast(NomBuilder &builder,
                                            CompileEnv *env, NomValue &value,
                                            llvm::Value *type);
  static uint64_t nextCastSiteID();
  // failBlock is where a failing cast to a class or interface type goes, by
  // default a new block that reports the failure
  static llvm::Value *GenerateCast(NomBuilder &builder, CompileEnv *env,
                                   NomValue value, NomTypeRef type,
                                   llvm::BasicBlock *failBlock = nullptr);
  static llvm::Value *GenerateCast(NomBuilder &builder, CompileEnv *env,
                                   llvm::Value *value, NomTypeRef type);
};

class FailingAdjustFun : public AvailableExternally<llvm::Function> {
private:
  FailingAdjustFun() {}

public:
  static FailingAdjustFun *GetInstance() {
    static FailingAdjustFun instance;
    return &instance;
  }
  ~FailingAdjustFun() {};
  // Inherited via AvailableExternally
  virtual llvm::Function *
  createLLVMElement(llvm::Module &mod,
                    llvm::GlobalValue::LinkageTypes linkage) const override;
  virtual llvm::Function *findLLVMElement(llvm::Module &mod) const override;
};
} // namespace Runtime
} // namespace Nom