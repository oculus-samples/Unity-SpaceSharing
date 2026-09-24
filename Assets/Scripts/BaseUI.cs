// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;

using Meta.XR.MRUtilityKit;

using System.Collections;

using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;
using UnityEngine.UI;

[MetaCodeSample("SpaceSharing")]
public class BaseUI : MonoBehaviour
{
    //
    // Instance interface

    public event UnityAction OnDisplayLobby
    {
        add
        {
            if (value is null)
                return;
            m_OnDisplayLobby.AddListener(value);
            if (ShowingLobbyPanel)
                value();
        }
        remove => m_OnDisplayLobby.RemoveListener(value);
    }

    public event UnityAction OnDisplayRoom
    {
        add
        {
            if (value is null)
                return;
            m_OnDisplayRoom.AddListener(value);
            if (ShowingRoomPanel)
                value();
        }
        remove => m_OnDisplayRoom.RemoveListener(value);
    }

    public bool ShowingRoomPanel => m_RoomPanel && m_RoomPanel.activeSelf;
    public bool ShowingLobbyPanel => m_LobbyPanel && m_LobbyPanel.activeSelf;


    public void DisplayRoomPanel()
    {
        if (!m_RoomPanel)
            return;

        if (m_LobbyPanel)
            m_LobbyPanel.SetActive(false);

        bool wasActive = m_RoomPanel.activeSelf;
        m_RoomPanel.SetActive(true);
        if (!wasActive)
            m_OnDisplayRoom.Invoke();
    }

    public void DisplayLobbyPanel()
    {
        if (!m_LobbyPanel)
            return;

        if (m_RoomPanel)
            m_RoomPanel.SetActive(false);

        bool wasActive = m_LobbyPanel.activeSelf;
        m_LobbyPanel.SetActive(true);
        if (!wasActive)
            m_OnDisplayLobby.Invoke();
    }


    //
    // Serialized fields

    [Header(nameof(BaseUI) + " (base)")]
    [FormerlySerializedAs("referencePoint")]
    [SerializeField]
    protected Transform m_MenuAnchor;

    [FormerlySerializedAs("menuPanel")]
    [SerializeField]
    protected GameObject m_RoomPanel;

    [FormerlySerializedAs("lobbyPanel")]
    [SerializeField]
    protected GameObject m_LobbyPanel;

    [Space]
    [SerializeField]
    protected UnityEvent m_OnDisplayLobby = new();
    [SerializeField]
    protected UnityEvent m_OnDisplayRoom = new();


    //
    // MonoBehaviour messages

    protected virtual void OnValidate()
    {
        // Don't auto-resolve the anchor here: the serialized reference can fail to persist across
        // prefab instances (cross-prefab reference break), and re-finding + re-assigning it just
        // recreates the same fragile reference. Anchor resolution happens at runtime in
        // EnsureMenuAnchor instead; here we only flag a missing wiring for the developer.
        if (gameObject.scene.IsValid() && !m_MenuAnchor) // avoids erroring in prefab view
        {
            Debug.LogError($"\"{name}\" seems to be improperly set-up. (no anchor for canvas)", this);
        }
    }

    protected virtual IEnumerator Start()
    {
        EnsureMenuAnchor();

        if (m_MenuAnchor)
        {
            transform.parent = m_MenuAnchor;
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }

        // Diagnostic: record where the menu actually ended up in world space so a single repro
        // yields the discriminating data (a value at ~origin confirms the bug).
        Sampleton.Log(
            $"{name}: menu anchor=\"{(m_MenuAnchor ? m_MenuAnchor.name : "<null>")}\" " +
            $"world={transform.position:F3}"
        );

        DisplayLobbyPanel();

        // lazy state init for MRUK toggles
        var find = transform.FindChildRecursive("Toggle: MRUK World Locking");
        if (find && find.TryGetComponent<Toggle>(out var toggle))
        {
            if (MRUK.Instance)
            {
                toggle.interactable = true;
                toggle.SetIsOnWithoutNotify(MRUK.Instance.EnableWorldLock);
            }
            else
            {
                toggle.gameObject.SetActive(false);
            }
        }

        yield break;
    }

    // The serialized anchor reference can fail to persist on device (cross-prefab reference break),
    // and OnValidate is editor-only so it never recovers there. Parenting to a null anchor reparents
    // this canvas to the scene root (world origin), leaving the UI stuck at origin and unusable.
    // Resolve at runtime; as a last resort, place the menu in front of the user so it is never
    // silently dumped at (0,0,0).
    const string k_FallbackAnchorName = "Ref Point (runtime fallback)";

    void EnsureMenuAnchor()
    {
        if (m_MenuAnchor)
            return;

        var found = GameObject.Find("Ref Point");
        if (found)
        {
            m_MenuAnchor = found.transform;
            Sampleton.Warn($"{name}: m_MenuAnchor was null at runtime; resolved \"Ref Point\" by name.");
            return;
        }

        Sampleton.Error(
            $"{name}: no menu anchor found at runtime; using head-relative fallback so the UI is " +
            "not stuck at origin."
        );

        var cam = Camera.main; // OVR center-eye is tagged MainCamera
        if (!cam)
            return; // leave transform as-is rather than forcing origin

        var camT = cam.transform;
        var fwd = camT.forward;
        fwd.y = 0f;
        fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : camT.forward;

        // Reuse an existing fallback anchor if one already exists (e.g. created by another UI
        // instance) instead of spawning a duplicate every time this runs.
        var existing = GameObject.Find(k_FallbackAnchorName);
        var fallback = (existing ? existing : new GameObject(k_FallbackAnchorName)).transform;
        fallback.SetPositionAndRotation(camT.position + fwd * 0.6f, Quaternion.LookRotation(fwd, Vector3.up));
        m_MenuAnchor = fallback;
    }

}
