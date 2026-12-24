using UnityEngine;

public class BloodPuddle : MonoBehaviour
{
    float _size = 1f;
    float _growTime = 1f;
    float _life = 10f;
    float _born;

    public void Play(float size, float growTime, float life)
    {
        _size = size;
        _growTime = Mathf.Max(0.01f, growTime);
        _life = life;
        _born = Time.time;
        transform.localScale = Vector3.zero;
    }

    void Update()
    {
        float age = Time.time - _born;
        if (age >= _life)
        {
            Destroy(gameObject);
            return;
        }
        float grow = 1f - Mathf.Pow(1f - Mathf.Clamp01(age / _growTime), 3f);
        float dry = Mathf.Clamp01((_life - age) / 3f);
        float scale = _size * grow * dry;
        transform.localScale = new Vector3(scale, Mathf.Max(0.01f, dry), scale);
    }
}