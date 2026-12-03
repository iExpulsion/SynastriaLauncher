// Unit tests for Exact Position for Addons: what GetPlayerWorldPosition returns in and out of the world, and that it's
// registered after the client's own unit functions.
#include <string>
#include <vector>
#include "../src/PlayerPosition.h"
#include "NativeTests.h"

namespace
{
    bool s_inWorld = true;
    bool s_hasPlayer = true;
    std::vector<double> s_pushed;
    std::string s_calls;

    bool FakeInWorld() { return s_inWorld; }
    int FakeMapId() { return 289; }
    void FakePushNumber(void*, double value) { s_pushed.push_back(value); }
    void __cdecl FakeRegisterUnitFunctions() { s_calls += "unit "; }
    void __cdecl FakeRegisterFunction(const char* name, int (__cdecl* function)(void*)) { s_calls += function != nullptr ? name : "null"; }

    bool FakePosition(float* out)
    {
        out[0] = 199.75f;
        out[1] = 83.5f;
        out[2] = -104.5f;
        return s_hasPlayer;
    }

    int Run()
    {
        s_pushed.clear();
        return PushPlayerPosition(nullptr, PositionClient { FakeInWorld, FakePosition, FakeMapId, FakePushNumber });
    }
}

void PlayerPositionTests()
{
    // In the world: x, y, z and the map.
    Check(Run() == 4 && s_pushed == std::vector<double> { 199.75, 83.5, -104.5, 289 }, "player position: x, y, z and the map ID");

    // On a loading screen, and before the player's object exists: nothing.
    s_inWorld = false;
    Check(Run() == 0 && s_pushed.empty(), "player position: nothing outside the world");
    s_inWorld = true;
    s_hasPlayer = false;
    Check(Run() == 0 && s_pushed.empty(), "player position: nothing without a player");
    s_hasPlayer = true;

    // The client's registrations run first, then ours.
    auto* registerFunction = g_registerFunction;
    g_registerUnitFunctions = reinterpret_cast<void*>(&FakeRegisterUnitFunctions);
    g_registerFunction = &FakeRegisterFunction;
    PlayerPositionRegisterFunctions();
    g_registerFunction = registerFunction;
    g_registerUnitFunctions = nullptr;
    Check(s_calls == "unit GetPlayerWorldPosition", "player position: registered after the client's unit functions");
}
