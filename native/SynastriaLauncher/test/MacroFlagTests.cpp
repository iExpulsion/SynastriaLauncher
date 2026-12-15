// Unit tests for macro flags: which [flag] conditions hold, the combat-lockdown rule with no target, SetMacroFlag's
// argument handling, and the registration on UI load.
#include <string>
#include <vector>
#include "../src/MacroFlags.h"
#include "../src/PlayerPosition.h"
#include "NativeTests.h"

namespace
{
    std::vector<std::string> s_text;
    std::vector<ConditionArgument> s_items;

    ConditionArguments Args(std::vector<std::string> values, bool negated = false)
    {
        s_text = std::move(values);
        s_items.clear();
        for (const std::string& value : s_text)
        {
            s_items.push_back({ value.data(), value.data() + value.size() });
        }
        return ConditionArguments { 0, static_cast<uint32_t>(s_items.size()), s_items.data(), 0, negated ? 1u : 0u };
    }

    // What the macro line sees: the handler's result, flipped for "no" as the client's evaluator does.
    bool Holds(std::vector<std::string> values, bool negated, bool lockedDown = false, bool hasTarget = true)
    {
        int result = FlagConditionResult(Args(std::move(values), negated), g_macroFlags, lockedDown, hasTarget);
        return negated ? result == 0 : result != 0;
    }

    bool s_isNumber = true;
    double s_number = 0;
    int s_boolean = 1;
    int MockIsNumber(void*, int) { return s_isNumber ? 1 : 0; }
    double MockToNumber(void*, int) { return s_number; }
    int MockToBoolean(void*, int) { return s_boolean; }

    int CallSet(double n, int on)
    {
        s_number = n;
        s_boolean = on;
        return SetMacroFlagFromLua(nullptr, MacroFlagLua { MockIsNumber, MockToNumber, MockToBoolean });
    }

    std::string s_calls;
    void __cdecl FakeRegisterMacroFunctions() { s_calls += "macro "; }
    void __cdecl FakeRegisterFunction(const char* name, int (__cdecl* function)(void*)) { s_calls += function != nullptr ? std::string(name) + " " : "null "; }
}

void MacroFlagTests()
{
    ClearMacroFlags();

    // A flag that's off doesn't hold; on, it does, and noflag is the reverse.
    Check(!Holds({ "3" }, false) && Holds({ "3" }, true), "macro flags: an off flag fails, noflag holds");
    SetMacroFlag(3, true);
    Check(Holds({ "3" }, false) && !Holds({ "3" }, true), "macro flags: an on flag holds, noflag fails");

    // Any listed flag is enough.
    Check(Holds({ "1", "3" }, false) && !Holds({ "1", "2" }, false), "macro flags: flag:1/3 holds when either is on");

    // Arguments that aren't a flag number count as off.
    SetMacroFlag(0, true);
    Check(!Holds({ "x" }, false) && !Holds({ "3x" }, false) && !Holds({ "" }, false) && !Holds({ "256" }, false)
        && !Holds({}, false), "macro flags: letters, an empty argument, 256 and no argument count as off");
    Check(Holds({ "003" }, false) && Holds({ "0" }, false), "macro flags: leading zeros and flag 0 read as numbers");

    // In combat lockdown with no target, both flag and noflag fail; with a target, or out of lockdown, they work.
    Check(!Holds({ "3" }, false, true, false) && !Holds({ "1" }, true, true, false),
        "macro flags: in lockdown with no target, flag and noflag both fail");
    Check(Holds({ "3" }, false, true, true) && Holds({ "1" }, true, true, true), "macro flags: in lockdown with a target, flags work");
    Check(Holds({ "3" }, false, false, false) && Holds({ "1" }, true, false, false), "macro flags: out of lockdown with no target, flags work");

    // SetMacroFlag only takes flag numbers in range; ClearMacroFlags turns them all off.
    Check(!SetMacroFlag(-1, true) && !SetMacroFlag(256, true) && SetMacroFlag(255, true) && g_macroFlags[255] == 1,
        "macro flags: numbers 0 to 255 only");
    ClearMacroFlags();
    Check(g_macroFlags[0] == 0 && g_macroFlags[3] == 0 && g_macroFlags[255] == 0, "macro flags: clearing turns every flag off");

    // From Lua: a whole number in range and a truthy second value turn a flag on; anything else changes nothing.
    Check(CallSet(7, 1) == 0 && g_macroFlags[7] == 1, "SetMacroFlag(7, true) turns flag 7 on and returns nothing");
    CallSet(7, 0);
    Check(g_macroFlags[7] == 0, "SetMacroFlag(7, false) turns it off");
    CallSet(7.5, 1);
    CallSet(-1, 1);
    CallSet(300, 1);
    s_isNumber = false;
    CallSet(8, 1);
    s_isNumber = true;
    Check(g_macroFlags[7] == 0 && g_macroFlags[8] == 0, "SetMacroFlag ignores fractions, numbers out of range and non-numbers");

    // On UI load: the client's macro functions first, then the flags start over and ours are added.
    SetMacroFlag(5, true);
    auto* registerFunction = g_registerFunction;
    g_registerMacroFunctions = reinterpret_cast<void*>(&FakeRegisterMacroFunctions);
    g_registerFunction = &FakeRegisterFunction;
    MacroFlagsRegisterFunctions();
    g_registerFunction = registerFunction;
    g_registerMacroFunctions = nullptr;
    Check(s_calls == "macro SetMacroFlag ClearMacroFlags " && g_macroFlags[5] == 0,
        "macro flags: registered after the client's macro functions, with every flag cleared");
}
