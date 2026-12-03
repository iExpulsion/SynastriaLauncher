#pragma once

// The player's exact position for addons: GetPlayerWorldPosition() returns x, y, z (world yards, as the client holds
// them) and the map ID, or nothing while there's no player in the world. The stock client only tells addons a place on
// a map image, without the height. The function is registered with the client's own unit functions, so it's there
// before any addon loads and again after every UI reload.

// What the function asks of the client, swapped for a mock in the tests.
struct PositionClient
{
    bool (*inWorld)();
    bool (*playerPosition)(float* out);
    int (*mapId)();
    void (*pushNumber)(void* L, double value);
};

// Pushes x, y, z and the map ID; returns how many values were pushed, 4 or 0.
int PushPlayerPosition(void* L, const PositionClient& client);

extern void* g_registerUnitFunctions;
extern void (__cdecl* g_registerFunction)(const char* name, int (__cdecl* function)(void* L));

// Stands in for the client's call that registers its unit functions: runs that, then adds GetPlayerWorldPosition.
void __cdecl PlayerPositionRegisterFunctions();
