using FishNet.Object;
using ProjectS.Simulation.Characters;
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

        /// <summary>Gets the character's ID. Set on the server only; clients do not receive it yet.</summary>
        public CharacterId Id { get; private set; }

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

        /// <inheritdoc/>
        public override void OnStopServer()
        {
            // The pool hands this object to the next player, who must not inherit this ID.
            Id = default;
        }
    }
}
