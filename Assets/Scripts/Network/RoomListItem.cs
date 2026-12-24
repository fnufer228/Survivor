using Photon.Pun;
using Photon.Realtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RoomListItem : MonoBehaviour
{
    public TextMeshProUGUI roomName;
    public TextMeshProUGUI privateMod;
    public TextMeshProUGUI players;
    public Button button;
    private string _roomName;
    private RoomInfo _roomInfo;

    void Start()
    {
        button.onClick.AddListener(OnClick);
    }
    public void Setup(RoomInfo room)
    {
        roomName.text = room.Name;
        bool full = room.MaxPlayers > 0 && room.PlayerCount >= room.MaxPlayers;
        button.interactable = room.IsOpen && !full;
        privateMod.text = !room.IsOpen ? "Closed" : full ? "Full" :
            NetworkMenuManager.IsLocked(room) ? "Private" : "Public";
        players.text = room.MaxPlayers > 0 ? $"Players {room.PlayerCount}/{room.MaxPlayers}" : $"Players {room.PlayerCount}";
        _roomName = room.Name;
        _roomInfo = room;
    }

    public void OnClick()
    {
        if (NetworkMenuManager.IsLocked(_roomInfo))
        {
            NetworkMenuManager.Instance.ShowEnterPasswordPanel();
            RoomJoinHandler.Instance.Setup(_roomInfo);
            return;
        }
        PhotonNetwork.JoinRoom(_roomName);
    }

    void OnDestroy()
    {
        button.onClick.RemoveListener(OnClick);
    }
}
