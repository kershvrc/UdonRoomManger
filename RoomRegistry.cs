using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using TMPro;

[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class RoomRegistry : UdonSharpBehaviour
{
    [Header("Supply Only the Clone Slots You Want (4 now, N later)")]
    public RoomSlot[] roomSlots;

    [Header("Movable Shared Menu / System Roots (Moved As-Is)")]
    [Tooltip("Top-level menu or system roots moved as-is into your active room on entry and returned on exit (no copies needed).")]
    public GameObject[] movableWorldSystems;
    [Tooltip("Optional parent where movableWorldSystems return when exiting a room. If empty, each returns to its starting parent.")]
    public Transform movableSystemsHomeParent;

    [Header("Lobby & Spawn Points")]
    [Tooltip("Used when clicking 'Return to Lobby'.")]
    public Transform lobbySpawnPoint;
    [Tooltip("Optional extra spawn points (e.g., Admin Room spawn) that count as outside clone rooms.")]
    public Transform[] extraSafeSpawnPoints;
    [Tooltip("If you are in a room and move/respawn further than this from that room's spawn point, you exit the room and main/lobby objects turn back on.")]
    public float roomExitRadius = 40f;
    [Tooltip("How close to Lobby Spawn Point or any Extra Safe Spawn Point counts as respawning out of a room.")]
    public float safeSpawnRadius = 10f;
    [Tooltip("If false, RoomRegistry won't teleport you on world join (lets custom admin spawns work).")]
    public bool teleportToLobbyOnStart = false;

    [Tooltip("Main instance / spawn / admin / lobby objects turned OFF while inside a clone room and ON when outside.")]
    public GameObject[] lobbyOrMainObjectsToDisable;

    [Header("Optional Direct UI (RoomMenuUI also reads currentStatus automatically)")]
    public TMP_Text statusText;
    public TMP_Text roomListText;

    [HideInInspector] public string currentStatus = "Initializing...";

    private int _currentSlot = -1;
    private int _pendingPinSlot = -1;
    private bool _actionInFlight = false;
    private int _teleportGraceFrames = 0;

    private Transform[] _originalParents;
    private Vector3[] _originalLocalPos;
    private Quaternion[] _originalLocalRot;
    private Vector3[] _originalLocalScale;

    private void Start()
    {
        CacheMovableSystemTransforms();

        if (roomSlots != null)
        {
            for (int i = 0; i < roomSlots.Length; i++)
            {
                if (roomSlots[i] != null)
                {
                    roomSlots[i].registry = this;
                    roomSlots[i].slotIndex = i;
                }
            }
        }

        _currentSlot = -1;
        RestoreSystemsToHome();
        ApplyLocationVisibility();

        if (teleportToLobbyOnStart)
        {
            TeleportToLobby();
        }

        RefreshUI();
        SetStatus($"Ready. Max rooms available: {GetSlotCount()}");
    }

    private void CacheMovableSystemTransforms()
    {
        if (movableWorldSystems == null) return;

        int len = movableWorldSystems.Length;
        _originalParents = new Transform[len];
        _originalLocalPos = new Vector3[len];
        _originalLocalRot = new Quaternion[len];
        _originalLocalScale = new Vector3[len];

        for (int i = 0; i < len; i++)
        {
            GameObject go = movableWorldSystems[i];
            if (go != null)
            {
                Transform t = go.transform;
                _originalParents[i] = t.parent;
                _originalLocalPos[i] = t.localPosition;
                _originalLocalRot[i] = t.localRotation;
                _originalLocalScale[i] = t.localScale;
            }
        }
    }

    private void MoveSystemsToRoom(int slotIndex)
    {
        if (movableWorldSystems == null || !IsValidSlot(slotIndex)) return;

        RoomSlot slot = roomSlots[slotIndex];
        Transform targetParent = slot.roomRoot != null ? slot.roomRoot.transform : slot.spawnPoint;
        if (targetParent == null) return;

        for (int i = 0; i < movableWorldSystems.Length; i++)
        {
            GameObject go = movableWorldSystems[i];
            if (go == null) continue;

            Transform t = go.transform;
            t.SetParent(targetParent, false);
            if (_originalLocalPos != null && i < _originalLocalPos.Length) t.localPosition = _originalLocalPos[i];
            if (_originalLocalRot != null && i < _originalLocalRot.Length) t.localRotation = _originalLocalRot[i];
            if (_originalLocalScale != null && i < _originalLocalScale.Length) t.localScale = _originalLocalScale[i];
            go.SetActive(true);
        }
    }

    private void RestoreSystemsToHome()
    {
        if (movableWorldSystems == null) return;

        for (int i = 0; i < movableWorldSystems.Length; i++)
        {
            GameObject go = movableWorldSystems[i];
            if (go == null) continue;

            Transform targetParent = movableSystemsHomeParent;
            if (targetParent == null && _originalParents != null && i < _originalParents.Length)
            {
                targetParent = _originalParents[i];
            }

            Transform t = go.transform;
            t.SetParent(targetParent, false);
            if (_originalLocalPos != null && i < _originalLocalPos.Length) t.localPosition = _originalLocalPos[i];
            if (_originalLocalRot != null && i < _originalLocalRot.Length) t.localRotation = _originalLocalRot[i];
            if (_originalLocalScale != null && i < _originalLocalScale.Length) t.localScale = _originalLocalScale[i];
        }
    }

    private void Update()
    {
        if (_teleportGraceFrames > 0)
        {
            _teleportGraceFrames--;
        }
        else if (!_actionInFlight && _currentSlot != -1 && Networking.LocalPlayer != null && Networking.LocalPlayer.IsValid())
        {
            Vector3 playerPos = Networking.LocalPlayer.GetPosition();
            if (HasExitedCurrentRoom(playerPos))
            {
                int leftSlot = _currentSlot;
                LeaveCurrentRoomInternal();
                RestoreSystemsToHome();
                ApplyLocationVisibility();
                SetStatus($"Exited Room #{leftSlot + 1} (main/admin world restored).");
                RefreshUI();
            }
        }

        if (roomListText != null)
        {
            RefreshUI();
        }
    }

    private bool HasExitedCurrentRoom(Vector3 playerPos)
    {
        if (lobbySpawnPoint != null && Vector3.Distance(playerPos, lobbySpawnPoint.position) <= safeSpawnRadius)
        {
            return true;
        }

        if (extraSafeSpawnPoints != null)
        {
            for (int i = 0; i < extraSafeSpawnPoints.Length; i++)
            {
                if (extraSafeSpawnPoints[i] != null && Vector3.Distance(playerPos, extraSafeSpawnPoints[i].position) <= safeSpawnRadius)
                {
                    return true;
                }
            }
        }

        if (IsValidSlot(_currentSlot) && roomSlots[_currentSlot].spawnPoint != null)
        {
            float distFromRoom = Vector3.Distance(playerPos, roomSlots[_currentSlot].spawnPoint.position);
            if (distFromRoom > roomExitRadius)
            {
                return true;
            }
        }

        return false;
    }

    public bool IsLocalPlayerInVR()
    {
        VRCPlayerApi local = Networking.LocalPlayer;
        if (local == null || !local.IsValid()) return false;
        return local.IsUserInVR();
    }

    public int GetSlotCount()
    {
        return roomSlots != null ? roomSlots.Length : 0;
    }

    public int GetPendingPinSlot()
    {
        return _pendingPinSlot;
    }

    public void CreatePublicRoom()
    {
        TryCreateRoom(true, false, "");
    }

    public void CreatePublicRoom(bool vrOnly)
    {
        TryCreateRoom(true, vrOnly, "");
    }

    // Kept for backwards compatibility if called directly
    public void CreatePrivateRoom()
    {
        int pin = Random.Range(1000, 10000);
        TryCreateRoom(false, false, pin.ToString());
    }

    public void CreatePrivateRoomWithPin(string customPin)
    {
        CreatePrivateRoomWithPin(customPin, false);
    }

    public void CreatePrivateRoomWithPin(string customPin, bool vrOnly)
    {
        string clean = customPin != null ? customPin.Trim() : "";
        if (clean.Length != 4)
        {
            SetStatus($"Type a 4-digit PIN on the keypad first (currently {clean.Length}/4), then click Create Private Room.");
            return;
        }

        TryCreateRoom(false, vrOnly, clean);
    }

    private void TryCreateRoom(bool makePublic, bool makeVrOnly, string pin)
    {
        if (_actionInFlight) return;
        _actionInFlight = true;

        int freeIndex = FindFirstFreeSlot();
        if (freeIndex == -1)
        {
            _actionInFlight = false;
            SetStatus($"No free rooms ({GetSlotCount()}/{GetSlotCount()} in use).");
            return;
        }

        LeaveCurrentRoomInternal();

        string creatorName = Networking.LocalPlayer != null ? Networking.LocalPlayer.displayName : "Player";
        RoomSlot slot = roomSlots[freeIndex];
        slot.ClaimRoom(makePublic, makeVrOnly, pin, creatorName);
        _currentSlot = freeIndex;
        _pendingPinSlot = -1;

        ApplyLocationVisibility();
        MoveSystemsToRoom(freeIndex);
        TeleportToSlot(freeIndex);
        _actionInFlight = false;

        string vrTag = makeVrOnly ? " [VR Only]" : "";
        if (makePublic)
            SetStatus($"Created Public Room #{freeIndex + 1}{vrTag} ({creatorName}).");
        else
            SetStatus($"Created Private Room #{freeIndex + 1}{vrTag} ({creatorName}) — PIN: {pin}");

        RefreshUI();
    }

    public void SelectRoom(int slotIndex)
    {
        if (_actionInFlight)
        {
            SetStatus("Busy processing room action, try again.");
            return;
        }
        if (!IsValidSlot(slotIndex))
        {
            SetStatus($"Invalid room slot index: {slotIndex}.");
            return;
        }

        RoomSlot slot = roomSlots[slotIndex];
        if (!slot.isActive)
        {
            SetStatus($"Room #{slotIndex + 1} is empty.");
            return;
        }

        if (slot.vrOnly && !IsLocalPlayerInVR())
        {
            SetStatus($"Room #{slotIndex + 1} is VR Only (Desktop blocked).");
            return;
        }

        if (slot.isPublic)
        {
            _pendingPinSlot = -1;
            JoinSlotDirect(slotIndex);
        }
        else
        {
            _pendingPinSlot = slotIndex;
            SetStatus($"Selected Private Room #{slotIndex + 1} ({slot.ownerName}). Type 4-digit PIN & press JOIN.");
        }
    }

    public void SubmitPin(string enteredPin)
    {
        if (_actionInFlight)
        {
            SetStatus("Busy processing room action, try again.");
            return;
        }
        if (!IsValidSlot(_pendingPinSlot))
        {
            SetStatus("Click a private room button first, then type its 4-digit PIN.");
            return;
        }

        RoomSlot slot = roomSlots[_pendingPinSlot];
        if (!slot.isActive)
        {
            _pendingPinSlot = -1;
            SetStatus("That private room closed.");
            return;
        }

        if (slot.vrOnly && !IsLocalPlayerInVR())
        {
            _pendingPinSlot = -1;
            SetStatus($"Room #{_pendingPinSlot + 1} is VR Only (Desktop blocked).");
            return;
        }

        if (slot.isPublic)
        {
            int target = _pendingPinSlot;
            _pendingPinSlot = -1;
            JoinSlotDirect(target);
            return;
        }

        string cleanEntered = enteredPin != null ? enteredPin.Trim() : "";
        string cleanExpected = slot.pinCode != null ? slot.pinCode.Trim() : "";

        if (cleanExpected.Length == 4 && cleanExpected == cleanEntered)
        {
            int target = _pendingPinSlot;
            _pendingPinSlot = -1;
            JoinSlotDirect(target);
        }
        else
        {
            SetStatus($"Wrong PIN for Room #{_pendingPinSlot + 1} (entered '{cleanEntered}', expected '{cleanExpected}').");
        }
    }

    private void JoinSlotDirect(int slotIndex)
    {
        if (!IsValidSlot(slotIndex)) return;
        RoomSlot slot = roomSlots[slotIndex];

        if (slot.vrOnly && !IsLocalPlayerInVR())
        {
            SetStatus($"Room #{slotIndex + 1} is VR Only (Desktop blocked).");
            return;
        }

        _actionInFlight = true;
        LeaveCurrentRoomInternal();

        slot.AddOccupant();
        _currentSlot = slotIndex;

        ApplyLocationVisibility();
        MoveSystemsToRoom(slotIndex);
        TeleportToSlot(slotIndex);
        _actionInFlight = false;
        SetStatus($"Joined Room #{slotIndex + 1} ({slot.ownerName}).");
        RefreshUI();
    }

    public void LeaveToLobby()
    {
        if (_actionInFlight) return;
        _actionInFlight = true;

        int leftSlot = _currentSlot;
        string savedPin = IsValidSlot(leftSlot) && !roomSlots[leftSlot].isPublic ? roomSlots[leftSlot].pinCode : "";

        LeaveCurrentRoomInternal();
        RestoreSystemsToHome();
        ApplyLocationVisibility();
        TeleportToLobby();

        _actionInFlight = false;
        if (!string.IsNullOrEmpty(savedPin))
            SetStatus($"In Lobby. Room #{leftSlot + 1} stays open 60s (PIN: {savedPin}).");
        else
            SetStatus("Returned to lobby.");

        RefreshUI();
    }

    public override void OnPlayerLeft(VRCPlayerApi player)
    {
        if (player == null) return;

        if (player.isLocal)
        {
            LeaveCurrentRoomInternal();
            RestoreSystemsToHome();
            ApplyLocationVisibility();
            return;
        }

        if (roomSlots == null) return;

        // Recalculate remaining players per room slot so disconnects without LeaveToLobby still start the 60s timer
        int slotCount = roomSlots.Length;
        int[] remainingPerSlot = new int[slotCount];

        int totalPlayers = VRCPlayerApi.GetPlayerCount();
        VRCPlayerApi[] allPlayers = new VRCPlayerApi[Mathf.Max(1, totalPlayers)];
        VRCPlayerApi.GetPlayers(allPlayers);

        for (int p = 0; p < allPlayers.Length; p++)
        {
            VRCPlayerApi api = allPlayers[p];
            if (api == null || !api.IsValid() || api.Equals(player)) continue;

            Vector3 pos = api.GetPosition();
            for (int s = 0; s < slotCount; s++)
            {
                RoomSlot slot = roomSlots[s];
                if (slot != null && slot.isActive && slot.spawnPoint != null)
                {
                    if (Vector3.Distance(pos, slot.spawnPoint.position) <= roomExitRadius)
                    {
                        remainingPerSlot[s]++;
                        break;
                    }
                }
            }
        }

        for (int i = 0; i < slotCount; i++)
        {
            RoomSlot slot = roomSlots[i];
            if (slot != null && slot.isActive)
            {
                if (remainingPerSlot[i] < slot.occupantCount)
                {
                    slot.SetOccupantCountFromSync(remainingPerSlot[i]);
                }
                else if (slot.occupantCount <= 0)
                {
                    slot.EnsureGraceTimerStartedIfEmpty();
                }
            }
        }

        RefreshUI();
    }

    private void LeaveCurrentRoomInternal()
    {
        if (!IsValidSlot(_currentSlot)) return;

        RoomSlot current = roomSlots[_currentSlot];
        _currentSlot = -1;

        if (current != null)
        {
            current.RemoveOccupant();
        }
    }

    private void ApplyLocationVisibility()
    {
        bool inAnyRoom = (_currentSlot != -1);

        if (roomSlots != null)
        {
            for (int i = 0; i < roomSlots.Length; i++)
            {
                RoomSlot slot = roomSlots[i];
                if (slot != null && slot.roomRoot != null)
                {
                    slot.roomRoot.SetActive(inAnyRoom && i == _currentSlot);
                }
            }
        }

        if (lobbyOrMainObjectsToDisable != null)
        {
            for (int i = 0; i < lobbyOrMainObjectsToDisable.Length; i++)
            {
                if (lobbyOrMainObjectsToDisable[i] != null)
                {
                    lobbyOrMainObjectsToDisable[i].SetActive(!inAnyRoom);
                }
            }
        }
    }

    private void TeleportToSlot(int slotIndex)
    {
        if (!IsValidSlot(slotIndex) || Networking.LocalPlayer == null) return;
        Transform sp = roomSlots[slotIndex].spawnPoint;
        if (sp != null)
        {
            _teleportGraceFrames = 10;
            Networking.LocalPlayer.TeleportTo(sp.position, sp.rotation);
        }
    }

    private void TeleportToLobby()
    {
        if (lobbySpawnPoint != null && Networking.LocalPlayer != null)
        {
            _teleportGraceFrames = 10;
            Networking.LocalPlayer.TeleportTo(lobbySpawnPoint.position, lobbySpawnPoint.rotation);
        }
    }

    private int FindFirstFreeSlot()
    {
        int count = GetSlotCount();
        for (int i = 0; i < count; i++)
        {
            RoomSlot slot = roomSlots[i];
            if (slot != null && !slot.isActive)
            {
                return i;
            }
        }
        return -1;
    }

    private bool IsValidSlot(int index)
    {
        return roomSlots != null && index >= 0 && index < roomSlots.Length && roomSlots[index] != null;
    }

    public void RefreshUI()
    {
        if (roomListText == null) return;

        int count = GetSlotCount();
        string lines = "";
        for (int i = 0; i < count; i++)
        {
            RoomSlot slot = roomSlots[i];
            if (slot == null) continue;

            if (!slot.isActive)
            {
                lines += $"Room #{i + 1}: [Open Slot]\n";
            }
            else
            {
                string mode = slot.isPublic ? "Public" : "Private (PIN)";
                string vrTag = slot.vrOnly ? " • VR Only" : "";
                float rem = slot.GetRemainingGraceSeconds();
                string timerSuffix = rem >= 0f ? $" • Closes in {Mathf.CeilToInt(rem)}s" : "";
                lines += $"Room #{i + 1} ({slot.ownerName}): {mode}{vrTag} • {slot.occupantCount} inside{timerSuffix}\n";
            }
        }
        roomListText.text = lines;
    }

    public void SetStatus(string message)
    {
        currentStatus = message;
        if (statusText != null)
        {
            statusText.text = message;
        }
    }
}