using UnityEngine;

[RequireComponent(typeof(NetworkHealth))]
public class AnimalVoice : MonoBehaviour
{
    [SerializeField] AudioClip[] calls;
    [SerializeField] AudioClip[] hurt;
    [SerializeField] Vector2 pause = new Vector2(12f, 35f);
    [SerializeField] Vector2 pitch = new Vector2(0.92f, 1.08f);
    [SerializeField] float range = 40f;
    [SerializeField, Range(0f, 1f)] float volume = 0.7f;

    NetworkHealth _health;
    AudioSource _source;
    float _next;

    void Awake()
    {
        _health = GetComponent<NetworkHealth>();
        _source = gameObject.AddComponent<AudioSource>();
        Sfx.Shape(_source, range);
        _next = Time.time + Random.Range(2f, pause.y);
    }

    void OnEnable()
    {
        _health.Damaged += OnHurt;
        _health.Died += OnHurt;
    }

    void OnDisable()
    {
        _health.Damaged -= OnHurt;
        _health.Died -= OnHurt;
    }

    void Update()
    {
        if (_health.IsDead || Time.time < _next) return;
        _next = Time.time + Random.Range(pause.x, pause.y);
        Play(calls, volume);
    }

    void OnHurt() => Play(hurt, 1f);

    void Play(AudioClip[] clips, float loudness)
    {
        if (clips == null || clips.Length == 0) return;
        _source.pitch = Random.Range(pitch.x, pitch.y);
        _source.PlayOneShot(clips[Random.Range(0, clips.Length)], loudness);
    }
}
