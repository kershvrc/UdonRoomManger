using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class RoomMenuUI : UdonSharpBehaviour
{
    [Header("Core Reference")]
    public RoomRegistry registry;

    [Header("Creation Options")]
    public Toggle vrOnlyToggle;

    [Header("Panel UI Texts (Auto-wired by Prefab Builder)")]
    public TMP_Text statusText;
    public TMP_Text pinDisplayText;
    public TMP_Text debugText;

    [Header("Dynamic Room Join Buttons (Match Max Clones)")]
    public Button[] roomButtons;
    public TMP_Text[] roomButtonLabels;

    private string _enteredPin = "";

    private void Start()
    {
        UpdatePinDisplay();
        RefreshUI();
    }

    private void Update()
    {
        RefreshUI();
    }

    private bool GetVrOnlySetting()
    {
        return vrOnlyToggle != null && vrOnlyToggle.isOn;
    }

    public void OnClickCreatePublic()
    {
        if (registry == null) { SetLocalStatus("ERROR: Registry not assigned on RoomMenuUI!"); return; }
        bool makeVrOnly = GetVrOnlySetting();
        _enteredPin = "";
        UpdatePinDisplay();
        registry.CreatePublicRoom(makeVrOnly);
    }

    public void OnClickCreatePrivate()
    {
        if (registry == null) { SetLocalStatus("ERROR: Registry not assigned on RoomMenuUI!"); return; }

        if (_enteredPin.Length != 4)
        {
            registry.SetStatus($"Type a 4-digit PIN on the keypad first (currently {_enteredPin.Length}/4), then click Create Private Room.");
            return;
        }

        string customPin = _enteredPin;
        bool makeVrOnly = GetVrOnlySetting();
        _enteredPin = "";
        UpdatePinDisplay();
        registry.CreatePrivateRoomWithPin(customPin, makeVrOnly);
    }

    public void OnClickLeaveRoom()
    {
        if (registry == null) { SetLocalStatus("ERROR: Registry not assigned on RoomMenuUI!"); return; }
        registry.LeaveToLobby();
    }

    public void OnClickRoom0() { SelectRoomIndex(0); }
    public void OnClickRoom1() { SelectRoomIndex(1); }
    public void OnClickRoom2() { SelectRoomIndex(2); }
    public void OnClickRoom3() { SelectRoomIndex(3); }
    public void OnClickRoom4() { SelectRoomIndex(4); }
    public void OnClickRoom5() { SelectRoomIndex(5); }
    public void OnClickRoom6() { SelectRoomIndex(6); }
    public void OnClickRoom7() { SelectRoomIndex(7); }

    private void SelectRoomIndex(int index)
    {
        _enteredPin = "";
        UpdatePinDisplay();

        if (registry == null) { SetLocalStatus("ERROR: Registry not assigned on RoomMenuUI!"); return; }
        registry.SelectRoom(index);
    }

    public void OnClickDigit0() { AppendDigit("0"); }
    public void OnClickDigit1() { AppendDigit("1"); }
    public void OnClickDigit2() { AppendDigit("2"); }
    public void OnClickDigit3() { AppendDigit("3"); }
    public void OnClickDigit4() { AppendDigit("4"); }
    public void OnClickDigit5() { AppendDigit("5"); }
    public void OnClickDigit6() { AppendDigit("6"); }
    public void OnClickDigit7() { AppendDigit("7"); }
    public void OnClickDigit8() { AppendDigit("8"); }
    public void OnClickDigit9() { AppendDigit("9"); }

    public void OnClickClearPin()
    {
        _enteredPin = "";
        UpdatePinDisplay();
        if (registry != null) registry.SetStatus("PIN cleared.");
    }

    public void OnClickSubmitPin()
    {
        if (registry == null)
        {
            SetLocalStatus("ERROR: Registry not assigned on RoomMenuUI!");
            return;
        }

        if (_enteredPin.Length < 4)
        {
            registry.SetStatus($"Enter all 4 PIN digits first (currently {_enteredPin.Length}/4).");
            return;
        }

        string pinToSubmit = _enteredPin;
        _enteredPin = "";
        UpdatePinDisplay();
        registry.SubmitPin(pinToSubmit);
    }

    private void AppendDigit(string digit)
    {
        if (_enteredPin.Length >= 4) return;
        _enteredPin += digit;
        UpdatePinDisplay();
    }

    private void UpdatePinDisplay()
    {
        if (pinDisplayText == null) return;
        string padded = _enteredPin.PadRight(4, '_');
        pinDisplayText.text = $"PIN: {padded}";
    }

    private void SetLocalStatus(string msg)
    {
        if (statusText != null) statusText.text = msg;
    }

    private void RefreshUI()
    {
        if (registry == null)
        {
            SetLocalStatus("ERROR: Drag RoomRegistry into RoomMenuUI -> Registry!");
            if (debugText != null) debugText.text = "DEBUG: registry == null";
            return;
        }

        if (statusText != null)
        {
            statusText.text = registry.currentStatus;
        }

        bool localIsVR = registry.IsLocalPlayerInVR();

        if (debugText != null)
        {
            int pending = registry.GetPendingPinSlot();
            string pendingInfo = pending >= 0 && pending < registry.GetSlotCount() && registry.roomSlots[pending] != null
                ? $"Room #{pending + 1} (vrOnly={registry.roomSlots[pending].vrOnly}, PIN={registry.roomSlots[pending].pinCode})"
                : "None";
            string vrFlag = GetVrOnlySetting() ? "ON" : "OFF";
            debugText.text = $"DEBUG | IsVR: {localIsVR} | Toggle: {vrFlag} | Selected: {pendingInfo} | Typed: '{_enteredPin}'";
        }

        if (roomButtons == null) return;

        int slotCount = registry.GetSlotCount();
        for (int i = 0; i < roomButtons.Length; i++)
        {
            Button btn = roomButtons[i];
            if (btn == null) continue;

            if (i >= slotCount || registry.roomSlots[i] == null)
            {
                btn.gameObject.SetActive(false);
                continue;
            }

            btn.gameObject.SetActive(true);
            RoomSlot slot = registry.roomSlots[i];
            bool blockedByVr = slot.vrOnly && !localIsVR;
            btn.interactable = slot.isActive && !blockedByVr;

            if (roomButtonLabels != null && i < roomButtonLabels.Length && roomButtonLabels[i] != null)
            {
                if (!slot.isActive)
                {
                    roomButtonLabels[i].text = $"Room #{i + 1} — Empty";
                }
                else
                {
                    string mode = slot.isPublic ? "Public" : "PIN";
                    string vrLabel = slot.vrOnly ? " • VR" : "";
                    float rem = slot.GetRemainingGraceSeconds();
                    string timerText = rem >= 0f ? $" • {Mathf.CeilToInt(rem)}s" : "";
                    roomButtonLabels[i].text = $"Room #{i + 1} ({slot.ownerName}) [{mode}{vrLabel} • {slot.occupantCount}{timerText}]";
                }
            }
        }
    }
}