using FishNet.Connection;
using FishNet.Object;
using FishNet.Serializing;
using ProjectS.Shared.Combat;
using UnityEngine;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// The networked character a connected player controls in the arena. The server spawns it from FishNet's pool
    /// and binds it before the spawn, and the spawn carries its <see cref="CharacterRules"/>, so everything is in place
    /// on every side when its start callbacks run.
    /// </summary>
    public class PlayerCharacter : NetworkBehaviour
    {
        [SerializeField]
        [Tooltip("The CharacterMovement on this character, which the server binds with the character.")]
        private CharacterMovement _movement;

        [SerializeField]
        [Tooltip("The CharacterCombat on this character, which the server binds with the character.")]
        private CharacterCombat _combat;

        [SerializeField]
        [Tooltip("The CharacterHealth on this character, which the server binds with the character.")]
        private CharacterHealth _health;

        private CharacterRules _rules;

        /// <summary>Gets the character's ID. Set on the server only; clients do not receive it yet.</summary>
        public CharacterId Id { get; private set; }

        /// <summary>Gets the character's movement.</summary>
        public CharacterMovement Movement => _movement;

        /// <summary>Gets the character's attacks.</summary>
        public CharacterCombat Combat => _combat;

        /// <summary>Gets the character's health.</summary>
        public CharacterHealth Health => _health;

        /// <summary>
        /// Gives the character, before the server spawns it, its identity, its rules and what decides its requests. The
        /// rules reach every client with the spawn.
        /// </summary>
        /// <param name="id">The ID the server allocated for this character.</param>
        /// <param name="rules">How this character moves and fights.</param>
        /// <param name="server">What the character has on the server only.</param>
        /// <remarks>
        /// The server check uses <c>UseIsStarted</c> because the bind runs before the spawn, while the object is not
        /// yet initialized on the network.
        /// </remarks>
        [Server(UseIsStarted = true)]
        public void Bind(CharacterId id, CharacterRules rules, CharacterServerBinding server)
        {
            Id = id;
            SetRules(rules);
            _movement.BindServer(id, server.Movement);
            _combat.BindServer(id, server.Attacks);
            _health.BindServer(server.MaximumHealth);
        }

        /// <inheritdoc/>
        public override void WritePayload(NetworkConnection connection, Writer writer)
        {
            _rules.Write(writer);
        }

        /// <inheritdoc/>
        public override void ReadPayload(NetworkConnection connection, Reader reader)
        {
            // FishNet reads this before any start callback, so the character never runs a tick without its rules.
            SetRules(CharacterRules.Read(reader));
        }

        /// <summary>Brings a dead character back at a spawn point with full health.</summary>
        /// <param name="spawnPoint">Where the character appears and which way it faces.</param>
        [Server]
        public void Respawn(Pose spawnPoint)
        {
            _movement.Teleport(spawnPoint);
            _health.RestoreFullHealth();
        }

        /// <inheritdoc/>
        public override void OnStopServer()
        {
            // The pool hands this object to the next player, who must not inherit this ID.
            Id = default;
        }

        private void SetRules(CharacterRules rules)
        {
            _rules = rules;
            _movement.SetRules(rules.Movement);
            _combat.SetRules(rules.Combat);
        }
    }
}
