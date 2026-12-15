#pragma once
#include <cstddef>
#include <cstdint>
#include <vector>

struct Site;

// Macro flags, part of the Extended Macro API patch (id GroundTargets): an addon sets numbered flags with SetMacroFlag(n, on) (ClearMacroFlags()
// turns them all off) and a macro line tests them with [flag:n], [flag:1/2] for either, or [noflag:n]. An addon can
// then skip a line without clearing the target, which is how one-button rotation addons skip lines in a plain macro.
// Flags can do no more than that: during combat lockdown with no target, where a cleared target skips nothing, every
// flag condition fails, [noflag:n] included. The condition is added to the client's own table of macro conditions,
// so the macro parser and evaluator work as before.

constexpr int MacroFlagCount = 256;

// A macro condition's record from its argument list on, as the client lays it out: the handler receives a pointer to
// this, 4 bytes into the record. The arguments are the "/"-separated values after the colon, not NUL-terminated.
struct ConditionArgument
{
    const char* begin;
    const char* end;
};

struct ConditionArguments
{
    uint32_t reserved;
    uint32_t count;
    const ConditionArgument* items;
    uint32_t reserved2;
    uint32_t negated;                                      // nonzero for "no": the parser flips the handler's result
};
static_assert(offsetof(ConditionArguments, count) == 0x4 && offsetof(ConditionArguments, items) == 0x8
    && offsetof(ConditionArguments, negated) == 0x10, "the client's condition record layout");

extern uint8_t g_macroFlags[MacroFlagCount];

// Sets flag n; false when n is out of range.
bool SetMacroFlag(int n, bool on);
void ClearMacroFlags();

// What the [flag] handler returns, before the parser flips it for "no": whether any listed flag is on, or with
// lockedDown and no target, whatever comes out false after the flip.
int FlagConditionResult(const ConditionArguments& arguments, const uint8_t* flags, bool lockedDown, bool hasTarget);

// The Lua functions, with the Lua calls they make swapped for a mock in the tests.
struct MacroFlagLua
{
    int (*isNumber)(void* L, int index);
    double (*toNumber)(void* L, int index);
    int (*toBoolean)(void* L, int index);
};

// SetMacroFlag(n, on): a missing or out-of-range n changes nothing. Returns no values.
int SetMacroFlagFromLua(void* L, const MacroFlagLua& lua);

// The client's condition tables with [flag] added, which the patched parser and evaluator read instead.
extern const char* g_conditionNames[];
extern void* g_conditionHandlers[];
extern "C" int __cdecl MacroFlagCondition(void* context, ConditionArguments* arguments);

extern void* g_registerMacroFunctions;

// Stands in for the client's call that registers its macro functions: runs that, clears the flags (a UI reload starts
// over), then adds SetMacroFlag and ClearMacroFlags.
void __cdecl MacroFlagsRegisterFunctions();

std::vector<Site> MacroFlagSites();
