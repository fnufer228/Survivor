using UnityEngine;

public class BodyArmPose : MonoBehaviour
{
    [Tooltip("Body bones this pose overrides on top of the animation")]
    [SerializeField] private Transform[] bones = new Transform[0];
    [SerializeField] private Quaternion[] rotations = new Quaternion[0];

    [Header("Follow the view up and down")]
    [SerializeField] private Transform pitchSource;
    [SerializeField] private Transform bodyRoot;
    [SerializeField] private Transform[] pitchBones = new Transform[0];
    [SerializeField] [Range(0f, 1f)] private float pitchFollow = 0.6f;
    [SerializeField] private float maxPitch = 50f;

    public float Weight { get; set; } = 1f;

    public void Setup(Transform[] poseBones, Quaternion[] poseRotations, Transform pitch, Transform body, Transform[] followBones)
    {
        bones = poseBones;
        rotations = poseRotations;
        pitchSource = pitch;
        bodyRoot = body;
        pitchBones = followBones;
    }

    private void LateUpdate()
    {
        Apply();
    }

    public void Apply()
    {
        if (Weight <= 0f) return;

        int count = Mathf.Min(bones.Length, rotations.Length);
        for (int i = 0; i < count; i++)
            if (bones[i] != null) bones[i].localRotation = Quaternion.Slerp(bones[i].localRotation, rotations[i], Weight);

        if (pitchSource == null || bodyRoot == null || pitchBones == null || pitchFollow <= 0f) return;

        float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, pitchSource.localEulerAngles.x), -maxPitch, maxPitch) * pitchFollow * Weight;
        if (Mathf.Approximately(pitch, 0f)) return;

        Quaternion tilt = Quaternion.AngleAxis(pitch, bodyRoot.right);
        foreach (Transform bone in pitchBones)
            if (bone != null) bone.rotation = tilt * bone.rotation;
    }

    [ContextMenu("Save current pose")]
    private void SaveCurrentPose()
    {
        rotations = new Quaternion[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            if (bones[i] != null) rotations[i] = bones[i].localRotation;
    }
}
