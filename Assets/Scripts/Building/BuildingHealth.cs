using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BuildingHealth : MonoBehaviour, IDamageable
{
    const float ShakeTime = 0.3f;
    const float ShakeAngle = 3f;
    const float PlaceTime = 0.16f;
    const float PlaceHeight = 0.8f;

    public static readonly List<BuildingHealth> Active = new List<BuildingHealth>();

    public int Id { get; private set; }
    public BuildingRecipe Recipe { get; private set; }
    public int Health { get; private set; }
    public bool IsAlive => Health > 0;

    Collider[] _colliders;
    Transform _visual;
    Vector3 _restPosition;
    Quaternion _restRotation;

    void OnEnable() => Active.Add(this);

    void OnDisable() => Active.Remove(this);

    public void Init(int id, BuildingRecipe recipe, int health)
    {
        Id = id;
        Recipe = recipe;
        Health = health;
        _colliders = GetComponentsInChildren<Collider>();
        _visual = transform.childCount > 0 ? transform.GetChild(0) : transform;
        _restPosition = _visual.localPosition;
        _restRotation = _visual.localRotation;
    }

    public void TakeHit(int damage)
    {
        if (IsAlive && BuildingManager.Instance != null) BuildingManager.Instance.RequestDamage(this, damage);
    }

    public void TakeLocalHit(int damage)
    {
        if (IsAlive && BuildingManager.Instance != null) BuildingManager.Instance.Damage(this, damage);
    }

    public void SetHealth(int health)
    {
        Health = health;
        Play(Shake());
        if (SoundLibrary.Instance != null) Sfx.Play(SoundLibrary.Instance.hitWood, transform.position + Vector3.up, 0.9f, 0.9f);
    }

    public void PlayPlaced()
    {
        Play(Place());
        if (SoundLibrary.Instance != null) Sfx.Play(SoundLibrary.Instance.hitWoodSoft, transform.position, 1f, 0.85f, PlaceTime);
    }

    void Play(IEnumerator motion)
    {
        if (_visual == transform || !isActiveAndEnabled) return;
        StopAllCoroutines();
        StartCoroutine(motion);
    }

    IEnumerator Shake()
    {
        _visual.localPosition = _restPosition;
        for (float t = 0f; t < ShakeTime; t += Time.deltaTime)
        {
            float angle = Mathf.Sin(t * 55f) * ShakeAngle * (1f - t / ShakeTime);
            _visual.localRotation = Quaternion.Euler(angle, 0f, angle * 0.6f) * _restRotation;
            yield return null;
        }
        _visual.localRotation = _restRotation;
    }

    IEnumerator Place()
    {
        for (float t = 0f; t < PlaceTime; t += Time.deltaTime)
        {
            float fall = t / PlaceTime;
            _visual.localPosition = _restPosition + Vector3.up * (PlaceHeight * (1f - fall * fall));
            yield return null;
        }
        _visual.localPosition = _restPosition;
        yield return Shake();
    }

    public Vector3 ClosestPoint(Vector3 point)
    {
        Vector3 best = transform.position;
        float bestDistance = float.MaxValue;
        foreach (Collider col in _colliders)
        {
            if (col == null || col.isTrigger) continue;
            Vector3 candidate = col.ClosestPoint(point);
            float distance = Flat(candidate - point).sqrMagnitude;
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = candidate;
        }
        return best;
    }

    public float Distance(Vector3 point) => Flat(ClosestPoint(point + Vector3.up * 0.5f) - point).magnitude;

    public static BuildingHealth Blocking(Vector3 from, Vector3 goal, float maxDistance)
    {
        Vector3 toGoal = Flat(goal - from);
        BuildingHealth best = null;
        float bestScore = float.MaxValue;
        foreach (BuildingHealth building in Active)
        {
            if (!building.IsAlive) continue;
            Vector3 delta = Flat(building.ClosestPoint(from + Vector3.up * 0.5f) - from);
            float distance = delta.magnitude;
            if (distance > maxDistance || distance > toGoal.magnitude) continue;
            float facing = distance < 0.05f ? 1f : Vector3.Dot(delta / distance, toGoal.normalized);
            if (facing < 0f) continue;
            float score = distance + (1f - facing) * 2f;
            if (score >= bestScore) continue;
            bestScore = score;
            best = building;
        }
        return best;
    }

    public void Break(Vector3 push)
    {
        if (_visual == null) return;
        if (SoundLibrary.Instance != null) Sfx.Play(SoundLibrary.Instance.treeFall, transform.position + Vector3.up, 0.8f, 1.25f);
        foreach (MeshRenderer part in _visual.GetComponentsInChildren<MeshRenderer>())
            BuildingDebris.Spawn(part, transform.position, push);
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
