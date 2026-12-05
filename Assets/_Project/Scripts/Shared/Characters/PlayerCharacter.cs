using FishNet.Object;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// The networked character a connected player controls in the arena. The server spawns it from FishNet's pool
    /// and binds its identity before the spawn, so everything is in place when <c>OnStartServer</c> runs.
    /// </summary>
    public class PlayerCharacter : NetworkBehaviour
    {
        /// <summary>Gets the character's ID. Set on the server only; clients do not receive it yet.</summary>
        public CharacterId Id { get; private set; }

        /// <summary>Gives the character its server-side identity before the server spawns it.</summary>
        /// <param name="id">The ID the server allocated for this character.</param>
        /// <remarks>
        /// The server check uses <c>UseIsStarted</c> because the bind runs before the spawn, while the object is not
        /// yet initialized on the network.
        /// </remarks>
        [Server(UseIsStarted = true)]
        public void Bind(CharacterId id)
        {
            Id = id;
        }

        /// <inheritdoc/>
        public override void OnStopServer()
        {
            // The pool hands this object to the next player, who must not inherit this ID.
            Id = default;
        }
    }
}
