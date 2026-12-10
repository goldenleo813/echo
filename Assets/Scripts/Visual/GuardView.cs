using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Echo
{
    // One view per guard, cloned from a prototype. Flashlight guards are always faintly visible (they carry
    // a light) and throw a beam that stops at walls and curtains. Blind guards show only while sound touches them.
    public class GuardView : MonoBehaviour
    {
        public MissionDirector director;
        public GuardVisual prototype;
        readonly List<GuardVisual> live = new List<GuardVisual>();
        StealthSim sim;

        void Awake()
        {
            director.MissionLoaded += Bind;
            prototype.gameObject.SetActive(false);
        }

        void Bind(StealthSim s)
        {
            sim = s;
            foreach (var v in live) Destroy(v.gameObject);
            live.Clear();
            foreach (var g in s.Guards)
            {
                var v = Instantiate(prototype, transform);
                v.gameObject.SetActive(true);
                v.Bind(s, g);
                live.Add(v);
            }
        }

        void LateUpdate()
        {
            foreach (var v in live) v.Refresh(Time.deltaTime);
        }
    }
}
