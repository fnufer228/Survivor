using Photon.Pun;
using UnityEngine;

public class LocalBodyHider : MonoBehaviourPun
{
    [SerializeField] private Transform bodyRoot;
    [Tooltip("Head bone hidden for the local player so the camera does not see inside it")]
    [SerializeField] private Transform headBone;

    private void LateUpdate()
    {
        if (!photonView.IsMine || headBone == null) return;
        headBone.localScale = Vector3.one * 0.0001f;
    }
}
