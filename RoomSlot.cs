using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class RoomSlot : UdonSharpBehaviour
{
    [Header("Room World References")]
    public Transform spawnPoint;
    public GameObject roomRoot;

    [Header("Empty Room Grace Period")]
    public float emptyGraceSeconds = 60f;

    [UdonSynced] public bool isActive;
    [UdonSynced] public bool isPublic;
    [UdonSynced] public string pinCode = "";
    [UdonSynced] public string ownerName = "";
    [UdonSynced] public int occupantCount;
    [UdonSynced] public double emptyCloseNetworkTime = -1.0;

    [HideInInspector] public RoomRegistry registry;
    [HideInInspector] public int slotIndex;

    private void Update()
    {
        if (!isActive || occupantCount > 0 || emptyCloseNetworkTime <= 0.0) return;

        // Only the current owner triggers the synced reset when the 60s timer expires
        if (Networking.IsOwner(gameObject) && Networking.GetServerTimeInSeconds() >= emptyCloseNetworkTime)
        {
            TakeOwnership();
            ResetSlotInternal();
            RequestSerialization();
            NotifyRegistryChanged();
        }
    }

    public void ClaimRoom(bool makePublic, string pin, string creatorName)
    {
        TakeOwnership();
        isActive = true;
        isPublic = makePublic;
        pinCode = makePublic ? "" : pin;
        ownerName = string.IsNullOrEmpty(creatorName) ? "Player" : creatorName;
        occupantCount = 1;
        emptyCloseNetworkTime = -1.0;
        RequestSerialization();
        NotifyRegistryChanged();
    }

    public void AddOccupant()
    {
        TakeOwnership();
        occupantCount = Mathf.Max(0, occupantCount) + 1;
        isActive = true;
        emptyCloseNetworkTime = -1.0; // Cancel countdown if someone rejoins
        RequestSerialization();
        NotifyRegistryChanged();
    }

    public void RemoveOccupant()
    {
        TakeOwnership();
        occupantCount = Mathf.Max(0, occupantCount - 1);
        if (occupantCount == 0)
        {
            // Keep room alive for emptyGraceSeconds instead of closing immediately
            emptyCloseNetworkTime = Networking.GetServerTimeInSeconds() + emptyGraceSeconds;
        }
        RequestSerialization();
        NotifyRegistryChanged();
    }

    public void EnsureGraceTimerStartedIfEmpty()
    {
        if (!isActive || occupantCount > 0) return;
        if (emptyCloseNetworkTime <= 0.0)
        {
            TakeOwnership();
            emptyCloseNetworkTime = Networking.GetServerTimeInSeconds() + emptyGraceSeconds;
            RequestSerialization();
            NotifyRegistryChanged();
        }
    }

    public float GetRemainingGraceSeconds()
    {
        if (!isActive || occupantCount > 0 || emptyCloseNetworkTime <= 0.0) return -1f;
        return Mathf.Max(0f, (float)(emptyCloseNetworkTime - Networking.GetServerTimeInSeconds()));
    }

    private void ResetSlotInternal()
    {
        isActive = false;
        isPublic = false;
        pinCode = "";
        ownerName = "";
        occupantCount = 0;
        emptyCloseNetworkTime = -1.0;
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