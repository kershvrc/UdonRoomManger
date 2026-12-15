using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class RoomSlot : UdonSharpBehaviour
{
    [Header("Room World References")]
    public Transform spawnPoint;
    public GameObject roomRoot;

    [UdonSynced] public bool isActive;
    [UdonSynced] public bool isPublic;
    [UdonSynced] public bool vrOnly;
    [UdonSynced] public string pinCode = "";
    [UdonSynced] public string ownerName = "";
    [UdonSynced] public int occupantCount;

    [HideInInspector] public RoomRegistry registry;
    [HideInInspector] public int slotIndex;

    public void ClaimRoom(bool makePublic, bool makeVrOnly, string pin, string creatorName)
    {
        TakeOwnership();
        isActive = true;
        isPublic = makePublic;
        vrOnly = makeVrOnly;
        pinCode = makePublic ? "" : pin;
        ownerName = string.IsNullOrEmpty(creatorName) ? "Player" : creatorName;
        occupantCount = 1;
        RequestSerialization();
        NotifyRegistryChanged();
    }

    public void AddOccupant()
    {
        TakeOwnership();
        occupantCount = Mathf.Max(0, occupantCount) + 1;
        isActive = true;
        RequestSerialization();
        NotifyRegistryChanged();
    }

    public void RemoveOccupant()
    {
        TakeOwnership();
        occupantCount = Mathf.Max(0, occupantCount - 1);
        if (occupantCount <= 0)
        {
            ResetSlotInternal();
        }
        RequestSerialization();
        NotifyRegistryChanged();
    }

    public void SetOccupantCountFromSync(int newCount)
    {
        TakeOwnership();
        int clamped = Mathf.Max(0, newCount);
        if (clamped <= 0)
        {
            ResetSlotInternal();
        }
        else
        {
            occupantCount = clamped;
            isActive = true;
        }
        RequestSerialization();
        NotifyRegistryChanged();
    }

    public void CloseIfEmpty()
    {
        if (!isActive || occupantCount > 0) return;
        TakeOwnership();
        ResetSlotInternal();
        RequestSerialization();
        NotifyRegistryChanged();
    }

    private void ResetSlotInternal()
    {
        isActive = false;
        isPublic = false;
        vrOnly = false;
        pinCode = "";
        ownerName = "";
        occupantCount = 0;
    }

    public override void OnDeserialization()
    {
        NotifyRegistryChanged();
    }

    private void NotifyRegistryChanged()
    {
        if (registry != null)
        {
            registry.RefreshUI();
        }
    }

    private void TakeOwnership()
    {
        VRCPlayerApi local = Networking.LocalPlayer;
        if (local != null && !Networking.IsOwner(gameObject))
        {
            Networking.SetOwner(local, gameObject);
        }
    }
}