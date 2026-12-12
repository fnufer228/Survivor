using Photon.Pun;
using UnityEngine;

public class PlayerHandsSync : MonoBehaviourPun, IPunObservable
{
    [SerializeField] private Transform cameraPivot;
    [SerializeField] private GameObject handsRoot;
    [Tooltip("Layer the hands are drawn on for other players, so their main camera sees them")]
    [SerializeField] private string remoteLayer = "Default";
    [SerializeField] private float pitchSmoothing = 15f;

    private float targetPitch;

    private void Start()
    {
        if (handsRoot != null) handsRoot.SetActive(photonView.IsMine);
    }

    private void Update()
    {
        if (photonView.IsMine || cameraPivot == null) return;

        float current = Mathf.DeltaAngle(0f, cameraPivot.localEulerAngles.x);
        float pitch = Mathf.Lerp(current, targetPitch, 1f - Mathf.Exp(-pitchSmoothing * Time.deltaTime));
        cameraPivot.localEulerAngles = new Vector3(pitch, 0f, 0f);
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(cameraPivot != null ? Mathf.DeltaAngle(0f, cameraPivot.localEulerAngles.x) : 0f);
            return;
        }

        targetPitch = (float)stream.ReceiveNext();
    }
}
