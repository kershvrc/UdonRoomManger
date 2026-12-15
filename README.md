# VRChat Instance Room Manager (UdonSharp)

A modular UdonSharp room management system for VRChat worlds using pre-allocated `RoomSlot` instances, a central `RoomRegistry` controller, a World Space `RoomMenuUI` controller, and a Unity Editor `RoomMenuPrefabBuilder` tool.

## Architecture

* **`RoomSlot.cs`**: Synced per-slot state (`isActive`, `isPublic`, `pinCode`, `ownerName`, `occupantCount`, `emptySinceTime`, `graceDuration`), grace-timer helpers, and player spawn point calculation.
* **`RoomRegistry.cs`**: Coordinates public room creation, private room creation with a typed 4-digit PIN (`CreatePrivateRoomWithPin`), slot selection and PIN verification, lobby transitions, and moving shared world systems (`movableWorldSystems`) to and from `movableSystemsHomeParent`.
* **`RoomMenuUI.cs`**: Drives the on-screen/world-space menu, numeric PIN keypad (`0`–`9`, `CLR`, `JOIN`), status readout, and dynamic active room list matching `GetSlotCount()`.
* **`RoomMenuPrefabBuilder.cs`**: Unity Editor utility (`Tools → VRChat Room Manager → Build or Rebuild Room Menu UI`) that builds or updates `RoomMenuCanvas` and binds button events.

## Key Behavior

* **Typed 4-Digit PINs**: Private room creation requires a 4-digit PIN entered via the keypad (`CreatePrivateRoomWithPin`) rather than auto-generating random PINs.
* **Dynamic Slot Count**: The active rooms list scales to `RoomRegistry.GetSlotCount()` and hides extra buttons beyond the configured slot count.
* **Shared System Parenting**: Movable world systems are reparented into the active room on entry and restored to their home parent on return to lobby.

## Setup in Unity

1. Place `RoomSlot` components in your scene and assign them to **Room Slots** on `RoomRegistry`.
2. Assign **Lobby Spawn Point**, **Movable World Systems**, and **Movable Systems Home Parent** on `RoomRegistry`.
3. Click **Tools → VRChat Room Manager → Build or Rebuild Room Menu UI** to generate or update `RoomMenuCanvas`.
4. Verify `RoomMenuUI.registry` is assigned and test room creation, PIN entry, and returning to lobby in Play Mode or ClientSim.