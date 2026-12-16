#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEditor.Events;
using TMPro;
using VRC.SDK3.Components;
using VRC.Udon;
using UdonSharp;
using UdonSharpEditor;

public static class RoomMenuPrefabBuilder
{
    private const int MaxButtons = 8;

    [MenuItem("Tools/KershVRC/VRChat Room System/Build Room Menu Prefab")]
    public static void BuildMenuPrefab()
    {
        GameObject root = new GameObject("RoomMenuCanvas");
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.sizeDelta = new Vector2(1200f, 800f);
        rootRect.localScale = Vector3.one * 0.002f;

        root.AddComponent<CanvasScaler>();
        root.AddComponent<GraphicRaycaster>();
        root.AddComponent<VRCUiShape>();

        GameObject bg = CreatePanel(root.transform, "Background", Vector2.zero, new Vector2(1200f, 800f), new Color(0.09f, 0.10f, 0.13f, 0.96f));

        // Add & immediately convert UdonSharpBehaviour so backing UdonBehaviour is ready for persistent events
        RoomMenuUI menuUI = root.AddUdonSharpComponent<RoomMenuUI>();
        UdonBehaviour backingUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(menuUI);
        menuUI.roomButtons = new Button[MaxButtons];
        menuUI.roomButtonLabels = new TMP_Text[MaxButtons];

        // Auto-find RoomRegistry in the active scene if present
        RoomRegistry existingRegistry = Object.FindObjectOfType<RoomRegistry>();
        if (existingRegistry != null)
        {
            menuUI.registry = existingRegistry;
        }

        // Header & Status
        CreateLabel(bg.transform, "TitleText", "INSTANCE ROOM MANAGER", new Vector2(0, 350), new Vector2(1120, 46), 34, TextAlignmentOptions.Center, FontStyles.Bold);
        TMP_Text statusText = CreateLabel(bg.transform, "StatusText", "Ready. Create a room or join an open one.", new Vector2(0, 302), new Vector2(1120, 40), 22, TextAlignmentOptions.Center, FontStyles.Normal);
        statusText.color = new Color(0.55f, 0.85f, 1f);
        menuUI.statusText = statusText;

        // --- LEFT COLUMN: Create & Leave ---
        GameObject leftCol = CreatePanel(bg.transform, "CreateColumn", new Vector2(-390, 0), new Vector2(340, 520), new Color(0.13f, 0.15f, 0.19f, 1f));
        CreateLabel(leftCol.transform, "CreateHeader", "CREATE / LEAVE", new Vector2(0, 220), new Vector2(300, 40), 24, TextAlignmentOptions.Center, FontStyles.Bold);

        Toggle vrOnlyToggle = CreateToggle(leftCol.transform, "ToggleVrOnly", "VR Only Room", new Vector2(0, 182), new Vector2(290, 36));
        menuUI.vrOnlyToggle = vrOnlyToggle;

        Button btnPublic = CreateButton(leftCol.transform, "BtnCreatePublic", "Create Public Room", new Vector2(0, 118), new Vector2(290, 72), new Color(0.18f, 0.55f, 0.34f));
        BindUdonEvent(btnPublic, backingUdon, nameof(RoomMenuUI.OnClickCreatePublic));

        Button btnPrivate = CreateButton(leftCol.transform, "BtnCreatePrivate", "Create Private Room\n(Uses Typed 4-Digit PIN)", new Vector2(0, 24), new Vector2(290, 82), new Color(0.22f, 0.42f, 0.72f));
        BindUdonEvent(btnPrivate, backingUdon, nameof(RoomMenuUI.OnClickCreatePrivate));

        Button btnLeave = CreateButton(leftCol.transform, "BtnLeaveRoom", "Return to Lobby", new Vector2(0, -180), new Vector2(290, 70), new Color(0.65f, 0.24f, 0.24f));
        BindUdonEvent(btnLeave, backingUdon, nameof(RoomMenuUI.OnClickLeaveRoom));

        // --- CENTER COLUMN: Active Rooms List ---
        GameObject midCol = CreatePanel(bg.transform, "RoomsColumn", new Vector2(0, 0), new Vector2(380, 520), new Color(0.13f, 0.15f, 0.19f, 1f));
        CreateLabel(midCol.transform, "RoomsHeader", "ACTIVE ROOMS", new Vector2(0, 220), new Vector2(340, 40), 24, TextAlignmentOptions.Center, FontStyles.Bold);

        string[] roomMethods =
        {
            nameof(RoomMenuUI.OnClickRoom0), nameof(RoomMenuUI.OnClickRoom1),
            nameof(RoomMenuUI.OnClickRoom2), nameof(RoomMenuUI.OnClickRoom3),
            nameof(RoomMenuUI.OnClickRoom4), nameof(RoomMenuUI.OnClickRoom5),
            nameof(RoomMenuUI.OnClickRoom6), nameof(RoomMenuUI.OnClickRoom7)
        };

        for (int i = 0; i < MaxButtons; i++)
        {
            float yPos = 165f - (i * 52f);
            Button rBtn = CreateButton(midCol.transform, $"BtnRoom_{i}", $"Room #{i + 1} — Empty", new Vector2(0, yPos), new Vector2(340, 44), new Color(0.22f, 0.25f, 0.31f));
            BindUdonEvent(rBtn, backingUdon, roomMethods[i]);
            menuUI.roomButtons[i] = rBtn;
            menuUI.roomButtonLabels[i] = rBtn.GetComponentInChildren<TMP_Text>();
        }

        // --- RIGHT COLUMN: PIN Keypad ---
        GameObject rightCol = CreatePanel(bg.transform, "PinColumn", new Vector2(390, 0), new Vector2(340, 520), new Color(0.13f, 0.15f, 0.19f, 1f));
        CreateLabel(rightCol.transform, "PinHeader", "PRIVATE ROOM PIN", new Vector2(0, 220), new Vector2(300, 40), 24, TextAlignmentOptions.Center, FontStyles.Bold);

        TMP_Text pinDisplay = CreateLabel(rightCol.transform, "PinDisplay", "PIN: ____", new Vector2(0, 165), new Vector2(290, 48), 28, TextAlignmentOptions.Center, FontStyles.Bold);
        menuUI.pinDisplayText = pinDisplay;

        string[] digitLabels = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "CLR", "0", "JOIN" };
        string[] digitMethods =
        {
            nameof(RoomMenuUI.OnClickDigit1), nameof(RoomMenuUI.OnClickDigit2), nameof(RoomMenuUI.OnClickDigit3),
            nameof(RoomMenuUI.OnClickDigit4), nameof(RoomMenuUI.OnClickDigit5), nameof(RoomMenuUI.OnClickDigit6),
            nameof(RoomMenuUI.OnClickDigit7), nameof(RoomMenuUI.OnClickDigit8), nameof(RoomMenuUI.OnClickDigit9),
            nameof(RoomMenuUI.OnClickClearPin), nameof(RoomMenuUI.OnClickDigit0), nameof(RoomMenuUI.OnClickSubmitPin)
        };

        for (int idx = 0; idx < 12; idx++)
        {
            int row = idx / 3;
            int col = idx % 3;
            float x = -95f + (col * 95f);
            float y = 90f - (row * 75f);

            Color btnColor = new Color(0.24f, 0.27f, 0.34f);
            if (idx == 9) btnColor = new Color(0.55f, 0.35f, 0.18f);
            if (idx == 11) btnColor = new Color(0.18f, 0.55f, 0.34f);

            Button keyBtn = CreateButton(rightCol.transform, $"Key_{digitLabels[idx]}", digitLabels[idx], new Vector2(x, y), new Vector2(85, 65), btnColor);
            BindUdonEvent(keyBtn, backingUdon, digitMethods[idx]);
        }

        // Bottom Debug Bar
        TMP_Text debugText = CreateLabel(bg.transform, "DebugText", "DEBUG | Selected Private Room: None | Typed: ''", new Vector2(0, -320), new Vector2(1120, 44), 19, TextAlignmentOptions.Center, FontStyles.Normal);
        debugText.color = new Color(1f, 0.85f, 0.45f);
        menuUI.debugText = debugText;

        UdonSharpEditorUtility.CopyProxyToUdon(menuUI);
        EditorUtility.SetDirty(root);

        string prefabPath = "Assets/RoomMenuCanvas.prefab";
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, prefabPath, InteractionMode.AutomatedAction);
        Selection.activeGameObject = root;

        Debug.Log($"[RoomMenuPrefabBuilder] Built & saved {prefabPath} with VR-Only toggle.");
    }

    private static GameObject CreatePanel(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Image img = go.AddComponent<Image>();
        img.color = color;
        return go;
    }

    private static TMP_Text CreateLabel(Transform parent, string name, string text, Vector2 pos, Vector2 size, float fontSize, TextAlignmentOptions align, FontStyles style)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = align;
        tmp.fontStyle = style;
        tmp.color = Color.white;
        return tmp;
    }

    private static Button CreateButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Image img = go.AddComponent<Image>();
        img.color = color;

        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;

        TMP_Text tmp = CreateLabel(go.transform, "Label", label, Vector2.zero, size - new Vector2(16, 8), 20, TextAlignmentOptions.Center, FontStyles.Bold);
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 12;
        tmp.fontSizeMax = 22;

        return btn;
    }

    private static Toggle CreateToggle(Transform parent, string name, string label, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Toggle toggle = go.AddComponent<Toggle>();

        GameObject box = new GameObject("Background");
        box.transform.SetParent(go.transform, false);
        RectTransform boxRt = box.AddComponent<RectTransform>();
        boxRt.anchorMin = new Vector2(0f, 0.5f);
        boxRt.anchorMax = new Vector2(0f, 0.5f);
        boxRt.pivot = new Vector2(0f, 0.5f);
        boxRt.anchoredPosition = new Vector2(4f, 0f);
        boxRt.sizeDelta = new Vector2(28f, 28f);
        Image boxImg = box.AddComponent<Image>();
        boxImg.color = new Color(0.22f, 0.25f, 0.31f);

        GameObject checkmark = new GameObject("Checkmark");
        checkmark.transform.SetParent(box.transform, false);
        RectTransform checkRt = checkmark.AddComponent<RectTransform>();
        checkRt.anchorMin = new Vector2(0.15f, 0.15f);
        checkRt.anchorMax = new Vector2(0.85f, 0.85f);
        checkRt.offsetMin = Vector2.zero;
        checkRt.offsetMax = Vector2.zero;
        Image checkImg = checkmark.AddComponent<Image>();
        checkImg.color = new Color(0.25f, 0.82f, 0.48f);

        TMP_Text lbl = CreateLabel(go.transform, "Label", label, new Vector2(22f, 0f), new Vector2(size.x - 42f, size.y), 20, TextAlignmentOptions.Left, FontStyles.Bold);
        lbl.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        lbl.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        lbl.rectTransform.pivot = new Vector2(0f, 0.5f);
        lbl.rectTransform.anchoredPosition = new Vector2(40f, 0f);

        toggle.targetGraphic = boxImg;
        toggle.graphic = checkImg;
        toggle.isOn = false;

        return toggle;
    }

    private static void BindUdonEvent(Button button, UdonBehaviour targetUdon, string eventName)
    {
        UnityAction<string> action = targetUdon.SendCustomEvent;
        UnityEventTools.AddStringPersistentListener(button.onClick, action, eventName);
    }
}
#endif