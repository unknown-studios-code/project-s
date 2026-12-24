using System;
using ProjectS.Shared.Combat;
using UnityEngine;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// How strong one piece of hit feedback is for the damage a hit did, which is the only weight a client knows: twice the
    /// damage is twice the feedback, up to a maximum that keeps a huge hit bearable.
    /// </summary>
    [Serializable]
    public struct DamageScale
    {
        private const float ReferenceDamage = 10f;

        [Tooltip("The strength of a hit of 10 damage, in the unit of the field that holds this scale. Above 0.")]
        [Min(0f)]
        public float ForTenDamage;

        [Tooltip("The most a hit may do, however heavy, in the same unit. At least the strength for 10 damage.")]
        [Min(0f)]
        public float Maximum;

        public DamageScale(float forTenDamage, float maximum)
        {
            ForTenDamage = forTenDamage;
            Maximum = maximum;
        }

        /// <param name="change">The change of health the hit caused.</param>
        /// <returns>The strength for the health lost; zero when none was, as on a respawn.</returns>
        public readonly float GetStrength(HealthChange change)
        {
            float damage = Mathf.Max(0, change.Previous - change.Current);
            return Mathf.Min(ForTenDamage * damage / ReferenceDamage, Maximum);
        }
    }
}
