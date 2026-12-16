#include "NomString.h"
#include "BoolClass.h"
#include "CastInstruction.h"
#include "CompileHelpers.h"
#include "GlobalNameAddressLookupList.h"
#include "NomAlloc.h"
#include "NomClassType.h"
#include "NomJIT.h"
#include "ObjectHeader.h"
#include "StringClass.h"
#include "llvm/Support/raw_os_ostream.h"
#include <iostream>
#include <unordered_map>

namespace Nom {
namespace Runtime {
void *NomString::GetStringObject() const {
  void *ret =
      (void *)(((char **)gcalloc(ObjectHeader::SizeOf() + sizeof(char *))) + 1);
  GetWriteVTableFunction()(ret, *((void **)(NomJIT::Instance()
                                                .lookup("NOM_CDREF_String_0")
                                                ->getAddress())));
  GetWriteFieldFunction()(ret, 0, const_cast<NomString *>(this));
  return ret;
}

// The first string seen with this text and the name of its object
static const std::pair<const NomStringRef, std::string> &
getStringEntry(NomStringRef str) {
  static std::unordered_map<NomStringRef, std::string, NomStringHash,
                            NomStringEquality>
      stringKeys;
  auto result = stringKeys.find(str);
  if (result == stringKeys.end()) {
    result = stringKeys
                 .emplace(str, "NOM_STR_" + std::to_string(stringKeys.size()))
                 .first;
  }
  return *result;
}

llvm::Constant *NomString::GetLLVMConstant(llvm::Module &mod) const {
  // strings with the same text share one object, which only one module defines
  return getStringEntry(this).first->GetLLVMElement(mod);
}

llvm::Constant *
NomString::createLLVMElement(llvm::Module &mod,
                             llvm::GlobalValue::LinkageTypes linkage) const {
  return ObjectHeader::GetGlobal(
      mod, linkage, getStringEntry(this).second,
      NomStringClass::GetInstance()->GetLLVMElement(mod),
      llvm::ConstantArray::get(arrtype(REFTYPE, 1),
                               {llvm::ConstantExpr::getIntToPtr(
                                   MakeInt((const intptr_t)this), REFTYPE)}));
}

llvm::Constant *NomString::findLLVMElement(llvm::Module &mod) const {
  return ObjectHeader::FindGlobal(mod, getStringEntry(this).second);
}
} // namespace Runtime
} // namespace Nom