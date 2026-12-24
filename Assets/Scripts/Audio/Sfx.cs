using UnityEngine;

public static class Sfx
{
    const int PoolSize = 28;
    const float NearPart = 0.05f;

    static AudioSource[] _pool;
    static AnimationCurve _fade;
    static AudioListener _ears;
    static int _next;

    public static bool TryGetEars(out Vector3 position)
    {
        if (_ears == null || !_ears.isActiveAndEnabled)
        {
            _ears = null;
            foreach (AudioListener listener in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (listener.isActiveAndEnabled) _ears = listener;
        }
        position = _ears != null ? _ears.transform.position : Vector3.zero;
        return _ears != null;
    }

    public static void Shape(AudioSource source, float range)
    {
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.spread = 25f;
        source.minDistance = range * NearPart;
        source.maxDistance = range;
        source.rolloffMode = AudioRolloffMode.Custom;
        source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, Fade());
    }

    static AnimationCurve Fade()
    {
        if (_fade != null) return _fade;

        const int Points = 16;
        var keys = new Keyframe[Points + 1];
        for (int i = 0; i <= Points; i++)
        {
            float distance = i / (float)Points;
            float left = 1f - distance;
            keys[i] = new Keyframe(distance, left * left / (1f + 3.5f * distance));
        }
        _fade = new AnimationCurve(keys);
        for (int i = 0; i <= Points; i++) _fade.SmoothTangents(i, 0f);
        return _fade;
    }

    public static void Play(SoundSet set, Vector3 position, float loudness = 1f, float pitch = 1f, float delay = 0f)
    {
        if (set == null) return;
        Play(set.clips, position, set.volume * loudness, set.range, Random.Range(set.pitch.x, set.pitch.y) * pitch, delay);
    }

    public static void Play(AudioClip[] clips, Vector3 position, float volume, float range, float pitch = 1f, float delay = 0f)
    {
        if (clips == null || clips.Length == 0 || volume <= 0.001f) return;
        if (!TryGetEars(out Vector3 ears) || (ears - position).sqrMagnitude > range * range) return;

        AudioClip clip = clips[Random.Range(0, clips.Length)];
        AudioSource source = Take();
        if (clip == null || source == null) return;

        Shape(source, range);
        source.transform.position = position;
        source.clip = clip;
        source.volume = Mathf.Clamp01(volume);
        source.pitch = pitch;
        if (delay > 0f) source.PlayDelayed(delay);
        else source.Play();
    }

    static AudioSource Take()
    {
        if (_pool == null || _pool[0] == null)
        {
            var root = new GameObject("Sound Pool");
            _pool = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var child = new GameObject("Sound");
                child.transform.SetParent(root.transform, false);
                _pool[i] = child.AddComponent<AudioSource>();
            }
            _next = 0;
        }

        for (int i = 0; i < PoolSize; i++)
        {
            int index = (_next + i) % PoolSize;
            if (_pool[index].isPlaying) continue;
            _next = (index + 1) % PoolSize;
            return _pool[index];
        }

        _next = (_next + 1) % PoolSize;
        return _pool[_next];
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        _pool = null;
        _ears = null;
        _fade = null;
    }
}