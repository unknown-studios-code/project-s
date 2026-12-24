using System;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using ProjectS.Simulation.Combat;

namespace ProjectS.Shared.Combat
{
    /// <summary>
    /// A character's health, decided by the server and replicated to every observer, so a late joiner sees it too.
    /// The server lowers it through <see cref="ApplyDamage"/> and fills it again on respawn; clients follow the
    /// changes through <see cref="HealthChanged"/>. At zero the character is dead until its respawn.
    /// </summary>
    /// <remarks>
    /// FishNet sends a changed value once per tick, so the other players see a hit through this change and no hit
    /// message is sent (unity-netcode Rule 8).
    /// </remarks>
    public class CharacterHealth : NetworkBehaviour, IDamageable
    {
        private readonly SyncVar<int> _current = new();
        private int _maximum;

        /// <summary>Raised on a client each time the health it received changes, the spawn value included.</summary>
        public event Action<HealthChange> HealthChanged;

        /// <summary>Gets the health, in hit points. Zero before the server starts the character.</summary>
        public int Current => _current.Value;

        /// <inheritdoc/>
        public bool IsDead => HealthRules.IsDead(_current.Value);

        /// <inheritdoc/>
        public override void OnStartNetwork()
        {
            _current.OnChange += OnCurrentChange;
        }

        /// <inheritdoc/>
        public override void OnStartServer()
        {
            _current.Value = _maximum;
        }

        /// <inheritdoc/>
        public override void OnStopNetwork()
        {
            _current.OnChange -= OnCurrentChange;
        }

        /// <summary>Gives the character, before the server spawns it, the health it has at spawn and at respawn.</summary>
        /// <param name="maximumHealth">The server config's maximum health, in hit points. Positive.</param>
        [Server(UseIsStarted = true)]
        public void BindServer(int maximumHealth)
        {
            _maximum = maximumHealth;
        }

        /// <inheritdoc/>
        [Server]
        public void ApplyDamage(int damage)
        {
            _current.Value = HealthRules.ApplyDamage(_current.Value, damage);
        }

        /// <summary>Fills the health to the bound maximum, as a respawn does.</summary>
        [Server]
        public void RestoreFullHealth()
        {
            _current.Value = _maximum;
        }

        private void OnCurrentChange(int previous, int next, bool isAsServer)
        {
            if (!isAsServer)
            {
                ShowChange(new HealthChange(previous, next));
            }
        }

        /// <summary>Tells the client's listeners of a change the server sent.</summary>
        internal void ShowChange(HealthChange change)
        {
            RaiseHealthChanged(change);
        }

        private void RaiseHealthChanged(HealthChange change)
        {
            HealthChanged?.Invoke(change);
        }
    }
}
