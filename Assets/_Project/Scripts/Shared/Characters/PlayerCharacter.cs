using FishNet.Object;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using UnityEngine;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// The networked character a connected player controls in the arena. The server spawns it from FishNet's pool
    /// and binds its identity and its server handlers before the spawn, so everything is in place when
    /// <c>OnStartServer</c> runs.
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

        /// <summary>Gets the character's ID. Set on the server only; clients do not receive it yet.</summary>
        public CharacterId Id { get; private set; }

        /// <summary>Gets the character's movement.</summary>
        public CharacterMovement Movement => _movement;

        /// <summary>Gets the character's attacks.</summary>
        public CharacterCombat Combat => _combat;

        /// <summary>Gets the character's health.</summary>
        public CharacterHealth Health => _health;

        /// <summary>Gives the character its server-side identity and handlers before the server spawns it.</summary>
        /// <param name="id">The ID the server allocated for this character.</param>
        /// <param name="movementValidator">The server's check of every movement tick.</param>
        /// <param name="movementRules">The movement rules built from the server config.</param>
        /// <remarks>
        /// The server check uses <c>UseIsStarted</c> because the bind runs before the spawn, while the object is not
        /// yet initialized on the network.
        /// </remarks>
        [Server(UseIsStarted = true)]
        public void Bind(CharacterId id, IMovementValidator movementValidator, MovementRules movementRules)
        {
            Id = id;
            _movement.BindServer(id, movementValidator, movementRules);
        }

        /// <summary>Gives the character, after <see cref="Bind"/> and before the spawn, its combat handler and health.</summary>
        /// <param name="attackHandler">The server's decision on each attack request.</param>
        /// <param name="maximumHealth">The health the character has at spawn and at respawn, in hit points. Positive.</param>
        [Server(UseIsStarted = true)]
        public void BindCombat(IAttackHandler attackHandler, int maximumHealth)
        {
            _combat.BindServer(Id, attackHandler);
            _health.BindServer(maximumHealth);
        }

        /// <summary>Gives the character, after <see cref="Bind"/> and before the spawn, what decides and runs its dodges.</summary>
        /// <param name="dodgeValidator">The server's decision on each dodge the owner asks for.</param>
        /// <param name="dodgeRules">The dodge rules built from the server config, which the dash follows.</param>
        [Server(UseIsStarted = true)]
        public void BindDodge(IDodgeValidator dodgeValidator, DodgeRules dodgeRules)
        {
            _movement.BindDodge(dodgeValidator, dodgeRules);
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
    }
}
