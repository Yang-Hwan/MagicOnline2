using System;
using UnityEngine;

namespace Assets.Scripts.Often
{
    public sealed class SocialVerificationLifetime : MonoBehaviour
    {
        public Action Closed;
        void OnDisable() { Closed?.Invoke(); Closed = null; }
    }
}
