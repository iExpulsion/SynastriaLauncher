#include <cstring>
#include "Client.h"
#include "MacroFlags.h"
#include "Patch.h"
#include "PlayerPosition.h"

uint8_t g_macroFlags[MacroFlagCount] = {};
const char* g_conditionNames[Client::ConditionCount + 2] = {};
void* g_conditionHandlers[Client::ConditionCount + 1] = {};
void* g_registerMacroFunctions = nullptr;

bool SetMacroFlag(int n, bool on)
{
    bool valid = n >= 0 && n < MacroFlagCount;
    if (valid)
    {
        g_macroFlags[n] = on ? 1 : 0;
    }
    return valid;
}

void ClearMacroFlags()
{
    memset(g_macroFlags, 0, sizeof(g_macroFlags));
}

namespace
{
    // An argument's flag number, or -1 unless it's all digits and in range.
    int FlagNumber(const ConditionArgument& argument)
    {
        int n = argument.begin != argument.end ? 0 : -1;
        for (const char* p = argument.begin; p != argument.end && n >= 0; ++p)
        {
            bool digit = *p >= '0' && *p <= '9';
            n = digit ? n * 10 + (*p - '0') : -1;
            n = n < MacroFlagCount ? n : -1;
        }
        return n;
    }
}

int FlagConditionResult(const ConditionArguments& arguments, const uint8_t* flags, bool lockedDown, bool hasTarget)
{
    bool any = false;
    for (uint32_t i = 0; i < arguments.count && !any; ++i)
    {
        int n = FlagNumber(arguments.items[i]);
        any = n >= 0 && flags[n] != 0;
    }
    bool blocked = lockedDown && !hasTarget;
    return blocked ? (arguments.negated != 0 ? 1 : 0) : (any ? 1 : 0);
}

int SetMacroFlagFromLua(void* L, const MacroFlagLua& lua)
{
    if (lua.isNumber(L, 1) != 0)
    {
        double n = lua.toNumber(L, 1);
        bool whole = n >= 0 && n < MacroFlagCount && n == static_cast<double>(static_cast<int>(n));
        if (whole)
        {
            SetMacroFlag(static_cast<int>(n), lua.toBoolean(L, 2) != 0);
        }
    }
    return 0;
}

namespace
{
    using LuaIsNumberFn = int(__cdecl*)(void*, int);
    using LuaToNumberFn = double(__cdecl*)(void*, int);
    using LuaToBooleanFn = int(__cdecl*)(void*, int);
    using RegisterFunctionsFn = void(__cdecl*)();

    template <typename T>
    T Read(uintptr_t address)
    {
        T value;
        memcpy(&value, reinterpret_cast<const void*>(address), sizeof(T));
        return value;
    }

    int GameIsNumber(void* L, int index) { return reinterpret_cast<LuaIsNumberFn>(Client::LuaIsNumber)(L, index); }
    double GameToNumber(void* L, int index) { return reinterpret_cast<LuaToNumberFn>(Client::LuaToNumber)(L, index); }
    int GameToBoolean(void* L, int index) { return reinterpret_cast<LuaToBooleanFn>(Client::LuaToBoolean)(L, index); }

    bool GameLockedDown()
    {
        uintptr_t top = Read<uintptr_t>(Client::SimpleTop);
        return top != 0 && Read<uint32_t>(top + Client::SimpleTopUnlocked) == 0;
    }

    bool GameHasTarget()
    {
        return Read<uint64_t>(Client::TargetGuid) != 0;
    }

    int __cdecl LuaSetMacroFlag(void* L)
    {
        return SetMacroFlagFromLua(L, MacroFlagLua { GameIsNumber, GameToNumber, GameToBoolean });
    }

    int __cdecl LuaClearMacroFlags(void*)
    {
        ClearMacroFlags();
        return 0;
    }

    uint32_t Operand(const uint8_t* at)
    {
        uint32_t value = 0;
        memcpy(&value, at, sizeof(value));
        return value;
    }

    // The parser's name lookup reads our copy of the names, which ends in "flag" and the list's NULL.
    std::string CopyNames(uint8_t* match, Edit& edit)
    {
        memcpy(g_conditionNames, ClientAt(Operand(match + 3)), Client::ConditionCount * sizeof(const char*));
        g_conditionNames[Client::ConditionCount] = "flag";
        g_conditionNames[Client::ConditionCount + 1] = nullptr;
        return WriteBytes(3, [] { return U32(reinterpret_cast<uintptr_t>(g_conditionNames)); })(match, edit);
    }

    // The evaluator calls through our copy of the handlers, which ends in the [flag] handler.
    std::string CopyHandlers(uint8_t* match, Edit& edit)
    {
        memcpy(g_conditionHandlers, ClientAt(Operand(match + 3)), Client::ConditionCount * sizeof(void*));
        g_conditionHandlers[Client::ConditionCount] = reinterpret_cast<void*>(&MacroFlagCondition);
        return WriteBytes(3, [] { return U32(reinterpret_cast<uintptr_t>(g_conditionHandlers)); })(match, edit);
    }
}

extern "C" int __cdecl MacroFlagCondition(void*, ConditionArguments* arguments)
{
    return FlagConditionResult(*arguments, g_macroFlags, GameLockedDown(), GameHasTarget());
}

void __cdecl MacroFlagsRegisterFunctions()
{
    reinterpret_cast<RegisterFunctionsFn>(g_registerMacroFunctions)();
    ClearMacroFlags();
    g_registerFunction("SetMacroFlag", &LuaSetMacroFlag);
    g_registerFunction("ClearMacroFlags", &LuaClearMacroFlags);
}

// The name lookup's table and both of its 33-entry bounds (the loop, then the not-found check), the evaluator's
// handler table, and the macro function registration on UI load.
std::vector<Site> MacroFlagSites()
{
    return
    {
        Code("ConditionNameTable", Hex("8B 14 B5 D8 14 AD 00 8A 0A 84 C9 8B C7"), CopyNames),
        Swap("ConditionNameLoop", Hex("83 C6 01 83 FE 21 7C C9"), Hex("83 C6 01 83 FE 22 7C C9")),
        Swap("ConditionNotFound", Hex("83 FE 21 75 46 8B 45 F8"), Hex("83 FE 22 75 46 8B 45 F8")),
        Code("ConditionHandlerTable", Hex("8B 04 85 60 15 AD 00 03 F3 8D 4E 04"), CopyHandlers),
        Code("RegisterMacroFunctions", Hex("E8 55 2B 05 00 E8 40 74 0E 00"),
            CallTo(0, reinterpret_cast<const void*>(&MacroFlagsRegisterFunctions), &g_registerMacroFunctions)),
    };
}
