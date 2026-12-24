using UnityEngine;

[RequireComponent(typeof(NetworkHealth))]
public class CombatVoice : MonoBehaviour
{
    public enum Body
    {
        Flesh,
        Stone
    }

    [SerializeField] Body body;
    [SerializeField] AudioClip[] hurt;
    [SerializeField] AudioClip[] death;
    [SerializeField] AudioClip[] attack;
    [SerializeField] AudioClip[] cry;
    [SerializeField, Range(0f, 1f)] float volume = 0.8f;
    [SerializeField] float range = 40f;
    [SerializeField] Vector2 pitch = new Vector2(0.94f, 1.06f);
    [Tooltip("How often it shouts while attacking")]
    [SerializeField, Range(0f, 1f)] float attackChance = 0.55f;
    [SerializeField] float mouthHeight = 1f;

    NetworkHealth _health;
    AudioSource _mouth;
    float _quietUntil;

    void Awake()
    {
        _health = GetComponent<NetworkHealth>();
        if (IsMute) return;
        var child = new GameObject("Mouth");
        child.transform.SetParent(transform, false);
        child.transform.localPosition = Vector3.up * mouthHeight;
        _mouth = child.AddComponent<AudioSource>();
        Sfx.Shape(_mouth, range);
    }

    bool IsMute => hurt.Length == 0 && death.Length == 0 && attack.Length == 0 && cry.Length == 0;

    void OnEnable()
    {
        _health.Damaged += OnDamaged;
        _health.Blocked += OnBlocked;
        _health.Died += OnDied;
    }

    void OnDisable()
    {
        _health.Damaged -= OnDamaged;
        _health.Blocked -= OnBlocked;
        _health.Died -= OnDied;
    }

    void OnDamaged()
    {
        SoundLibrary library = SoundLibrary.Instance;
        if (library != null) Sfx.Play(body == Body.Stone ? library.hitStone : library.hitFlesh, transform.position + Vector3.up * 0.8f);
        if (_health.IsDead || Time.time < _quietUntil) return;
        _quietUntil = Time.time + 0.35f;
        Say(hurt, 1f);
    }

    void OnBlocked()
    {
        if (SoundLibrary.Instance != null) Sfx.Play(SoundLibrary.Instance.hitWood, transform.position + Vector3.up * 0.8f, 0.9f, 1.25f);
    }

    void OnDied() => Say(death, 1f);

    public void Attack()
    {
        if (Random.value < attackChance && !_health.IsDead) Say(attack, 0.75f);
    }

    public void Cry() => Say(cry, 1f);

    void Say(AudioClip[] clips, float loudness)
    {
        if (_mouth == null || clips == null || clips.Length == 0) return;
        _mouth.Stop();
        _mouth.clip = clips[Random.Range(0, clips.Length)];
        _mouth.pitch = Random.Range(pitch.x, pitch.y);
        _mouth.volume = volume * loudness;
        _mouth.Play();
    }
}