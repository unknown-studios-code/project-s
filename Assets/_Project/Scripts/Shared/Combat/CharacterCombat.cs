using System;
using FishNet.Connection;
using FishNet.Managing.Timing;
using FishNet.Object;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Combat;

namespace ProjectS.Shared.Combat
{
    /// <summary>
    /// A character's attacks and dodges on the network. The owner plays its swing at once and sends an
    /// <see cref="AttackRequest"/>; the server decides through the <see cref="IAttackHandler"/> it bound, then tells
    /// the other observers the attack started, or tells the owner why it was refused. The outcome of the hit is not
    /// predicted: other players see it through <see cref="CharacterHealth"/>. A dodge travels in the owner's
    /// <see cref="MoveRequest"/>; this component only shows it, on the owner as its movement predicts it and on the
    /// other observers once the server accepts it.
    /// </summary>
    /// <remarks>
    /// The server binds the character with <see cref="BindServer"/> before it spawns. On a client,
    /// <see cref="SetAttackRules"/> and <see cref="SetDodgeRules"/> give it the timings the server sent, which the
    /// presentation follows.
    /// </remarks>
    public class CharacterCombat : NetworkBehaviour
    {
        private IAttackHandler _attackHandler;
        private CharacterId _characterId;

        /// <summary>
        /// Raised on a client when an attack starts: on the owner as soon as it sends the request, and on every other
        /// observer when the server accepts it. The payload is the aim yaw, as <see cref="AttackRequest.AimYaw"/>.
        /// </summary>
        public event Action<ushort> AttackStarted;

        /// <summary>Raised on the owner when the server refuses one of its attack requests, with the reason.</summary>
        public event Action<AttackRejectionReason> AttackRejected;

        /// <summary>
        /// Raised on a client when a dodge starts: on the owner as soon as its movement predicts it, and on every other
        /// observer when the server accepts it. A dodge cancels the swing of an attack in its Windup.
        /// </summary>
        public event Action DodgeStarted;

        /// <summary>
        /// Raised on the owner when the server refuses a dodge its movement predicted. The payload is the owner's local
        /// tick (TimeManager.LocalTick) of the request that asked for it.
        /// </summary>
        public event Action<uint> DodgeRejected;

        /// <summary>
        /// Gets the attack rules a client presents swings with, built from the timings the server sent; null on the
        /// server and until the settings arrive.
        /// </summary>
        public AttackRules? Rules { get; private set; }

        /// <summary>
        /// Gets the dodge rules a client presents dodges with, built from the ticks the server sent; null on the server
        /// and until the settings arrive.
        /// </summary>
        public DodgeRules? DodgeRules { get; private set; }

        /// <inheritdoc/>
        public override void OnStopServer()
        {
            // The pool hands this object to the next player, who must not inherit this character's server binding.
            _attackHandler = null;
            _characterId = default;
        }

        /// <inheritdoc/>
        public override void OnStopClient()
        {
            // The pool hands this object to the next character, which the client binds again when it spawns.
            Rules = null;
            DodgeRules = null;
        }

        /// <summary>Gives the character, before the server spawns it, what decides its attack requests.</summary>
        /// <param name="id">The character's ID, named in every rejection the handler logs.</param>
        /// <param name="attackHandler">The server's decision on each attack request.</param>
        [Server(UseIsStarted = true)]
        public void BindServer(CharacterId id, IAttackHandler attackHandler)
        {
            _characterId = id;
            _attackHandler = attackHandler;
        }

        /// <summary>Gives the character the attack rules a client presents its swings with.</summary>
        /// <param name="rules">The rules, with the server's timings.</param>
        public void SetAttackRules(AttackRules rules)
        {
            Rules = rules;
        }

        /// <summary>Gives the character the dodge rules a client presents its dodges with.</summary>
        /// <param name="rules">The rules, with the server's invulnerability, cooldown and dash distance.</param>
        public void SetDodgeRules(DodgeRules rules)
        {
            DodgeRules = rules;
        }

        /// <summary>Builds the request for an attack now, aimed where the character faces.</summary>
        /// <returns>
        /// A request whose view tick is the newest server tick this client received, with the fraction of the current
        /// tick, and whose aim is the character's current yaw.
        /// </returns>
        public AttackRequest CreateAttackRequest()
        {
            return BuildAttackRequest();
        }

        /// <summary>Plays the owner's swing at once and sends the request to the server.</summary>
        /// <param name="request">The request, normally from <see cref="CreateAttackRequest"/>.</param>
        public void StartAttack(AttackRequest request)
        {
            PlayAndSendAttack(request);
        }

        // FishNet strips client-only methods from server builds, which it cannot do for a call from another
        // assembly, so the Client assembly calls the public methods above and they call these.
        [Client]
        private AttackRequest BuildAttackRequest()
        {
            // LastPacketTick.Value() estimates the server tick forward from the last packet, and when this clock runs
            // ahead or a packet is late it passes the server's own tick, which the server rejects as TickInFuture.
            // RemoteTick is a tick the server already sent, so it can never be ahead.
            PreciseTick viewTick = TimeManager.GetPreciseTick(TimeManager.LastPacketTick.RemoteTick);
            return new AttackRequest(viewTick, MoveInputQuantization.QuantizeYaw(transform.eulerAngles.y));
        }

        [Client(RequireOwnership = true)]
        private void PlayAndSendAttack(AttackRequest request)
        {
            RaiseAttackStarted(request.AimYaw);
            RequestAttack(request);
        }

        /// <summary>
        /// Sends an attack request to the server without playing a swing. FishNet drops a request from a connection
        /// that does not own the character before it runs; the handler checks ownership again.
        /// </summary>
        /// <param name="request">The request as the owner sends it.</param>
        /// <param name="sender">Filled by FishNet with the connection that sent the request.</param>
        [ServerRpc(RequireOwnership = true)]
        public void RequestAttack(AttackRequest request, NetworkConnection sender = null)
        {
            var receipt = new AttackReceipt(_characterId, sender == Owner, TimeManager.Tick);
            AttackRejectionReason rejection = _attackHandler.Handle(receipt, request);

            if (rejection == AttackRejectionReason.None)
            {
                NotifyAttackStarted(request.AimYaw);
            }
            else if (rejection != AttackRejectionReason.OverRateAgain)
            {
                NotifyAttackRejected(sender, rejection);
            }
        }

        /// <summary>
        /// Plays the owner's dodge at once. The dodge itself travels in the owner's movement request; its movement calls
        /// this on the tick it predicts the dash, never on a replay.
        /// </summary>
        [Client(RequireOwnership = true)]
        public void PlayDodge()
        {
            RaiseDodgeStarted();
        }

        /// <summary>
        /// Tells every observer but the owner, which already plays it, that the server accepted a dodge. The server's
        /// movement calls this on the tick its <see cref="IDodgeValidator"/> starts the dodge.
        /// </summary>
        [ObserversRpc(ExcludeOwner = true)]
        public void NotifyDodgeStarted()
        {
            RaiseDodgeStarted();
        }

        /// <summary>
        /// Tells the owner that the server refused a dodge it predicted. The reconcile takes back the dash; this gives
        /// back the cooldown the owner counted, which it would otherwise wait out for a dodge that never happened.
        /// </summary>
        /// <param name="target">The owner's connection, which FishNet sends the call to.</param>
        /// <param name="requestTick">The tick of the refused request, <see cref="MoveRequest.GetTick"/>.</param>
        [TargetRpc]
        public void NotifyDodgeRejected(NetworkConnection target, uint requestTick)
        {
            // FishNet requires the target connection in the signature and sends the call to it; the body runs there.
            _ = target;
            RaiseDodgeRejected(requestTick);
        }

        [ObserversRpc(ExcludeOwner = true)]
        private void NotifyAttackStarted(ushort aimYaw)
        {
            RaiseAttackStarted(aimYaw);
        }

        [TargetRpc]
        private void NotifyAttackRejected(NetworkConnection target, AttackRejectionReason reason)
        {
            // FishNet requires the target connection in the signature and sends the call to it; the body runs there.
            _ = target;
            RaiseAttackRejected(reason);
        }

        private void RaiseAttackStarted(ushort aimYaw)
        {
            AttackStarted?.Invoke(aimYaw);
        }

        private void RaiseAttackRejected(AttackRejectionReason reason)
        {
            AttackRejected?.Invoke(reason);
        }

        private void RaiseDodgeStarted()
        {
            DodgeStarted?.Invoke();
        }

        private void RaiseDodgeRejected(uint requestTick)
        {
            DodgeRejected?.Invoke(requestTick);
        }
    }
}
