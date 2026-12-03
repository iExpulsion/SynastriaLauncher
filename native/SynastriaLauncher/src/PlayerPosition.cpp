#include <cstdint>
#include "Client.h"
#include "GroundTargets.h"
#include "Patch.h"
#include "PlayerPosition.h"

void* g_registerUnitFunctions = nullptr;
void (__cdecl* g_registerFunction)(const char*, int (__cdecl*)(void*)) =
    reinterpret_cast<void(__cdecl*)(const char*, int(__cdecl*)(void*))>(Client::RegisterFunction);

int PushPlayerPosition(void* L, const PositionClient& client)
{
    float position[3] = {};
    int pushed = 0;
    if (client.inWorld() && client.playerPosition(position))
    {
        for (float value : position)
        {
            client.pushNumber(L, value);
        }
        client.pushNumber(L, client.mapId());
        pushed = 4;
    }
    return pushed;
}

namespace
{
    using RegisterFunctionsFn = void(__cdecl*)();
    using LuaPushNumberFn = void(__cdecl*)(void* L, double value);

    bool GameInWorld() { return *reinterpret_cast<const uint8_t*>(Client::IsInWorld) != 0; }
    int GameMapId() { return *reinterpret_cast<const int*>(Client::CurrentMapId); }
    void GamePushNumber(void* L, double value) { reinterpret_cast<LuaPushNumberFn>(Client::LuaPushNumber)(L, value); }

    int __cdecl LuaGetPlayerWorldPosition(void* L)
    {
        return PushPlayerPosition(L, PositionClient { GameInWorld, g_gameGroundClient.playerPosition, GameMapId, GamePushNumber });
    }
}

void __cdecl PlayerPositionRegisterFunctions()
{
    reinterpret_cast<RegisterFunctionsFn>(g_registerUnitFunctions)();
    g_registerFunction("GetPlayerWorldPosition", &LuaGetPlayerWorldPosition);
}

Patch PlayerPositionPatch()
{
    return Patch
    {
        "PlayerPosition",
        {
            Code("RegisterUnitFunctions", Hex("E8 1C 80 0F 00 E8 37 9F 06 00"),
                CallTo(0, reinterpret_cast<const void*>(&PlayerPositionRegisterFunctions), &g_registerUnitFunctions)),
        },
        [](const PatchConfig&) { g_registerUnitFunctions = nullptr; },
    };
}
