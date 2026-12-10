using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Echo
{
    public class CameraShake : MonoBehaviour
    {
        public float maxOffset = 0.35f;
        float trauma;
        Vector3 rest;
        void Awake() => rest = transform.localPosition;
        public void Add(float amount) => trauma = Mathf.Clamp01(trauma + amount);
        void LateUpdate()
        {
            trauma = Mathf.MoveTowards(trauma, 0f, Time.unscaledDeltaTime * 1.6f);
            float k = trauma * trauma * maxOffset, t = Time.unscaledTime * 30f;
            transform.localPosition = rest + new Vector3(Mathf.PerlinNoise(t, 0.1f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * 2f * k;
        }
    }
}
