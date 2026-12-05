using FishNet.Managing;
using FishNet.Managing.Timing;
using FishNet.Object;
using ProjectS.Client.Input;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectS.Client.UI.Debug
{
    /// <summary>
    /// Lets the developer send, in development builds, a request a modified client could send, to watch the server
    /// reject it in Multiplayer Play Mode. A forged move or dodge goes through the owned character's own input path and
    /// a forged attack through its own <see cref="CharacterCombat.RequestAttack"/>, so each reaches the server exactly
    /// as a real one would. It sits on a client-only object of the bootstrap scene; no client code references it.
    /// </summary>
    public sealed class ForgedRequestDebugPanel : MonoBehaviour
    {
        // Two seconds ahead at 30 ticks per second: well past any view a client can have of the server.
        private const uint FutureViewTicks = 60;

        [SerializeField]
        [Tooltip("The UIDocument that shows the forged request panel's layout.")]
        private UIDocument _document;

        [SerializeField]
        [Tooltip("The NetworkManager of the bootstrap scene.")]
        private NetworkManager _networkManager;

        [SerializeField]
        [Tooltip("The local player's input, which passes through between forged requests.")]
        private PlayerInputSource _playerInput;

        private ForgedMoveInputProvider _forgedInput;
        private ForgedRequestView _view;
        private ForgedRequestPresenter _presenter;
        private PlayerCharacter _cooldownAttacker;
        private uint _cooldownAttackLocalTick;

        private TimeManager TimeManager => _networkManager.TimeManager;

        private void OnEnable()
        {
            _forgedInput = new ForgedMoveInputProvider(_playerInput);
            _view = new ForgedRequestView(_document.rootVisualElement);
            _presenter = new ForgedRequestPresenter(_view);
            _view.ForgeMoveClicked += OnViewForgeMoveClicked;
            _view.ForgeAttackOnCooldownClicked += OnViewForgeAttackOnCooldownClicked;
            _view.ForgeAttackFromFutureClicked += OnViewForgeAttackFromFutureClicked;
            _view.ForgeDodgeOnCooldownClicked += OnViewForgeDodgeOnCooldownClicked;
            TimeManager.OnTick += OnTimeManagerTick;
        }

        private void OnDisable()
        {
            _view.ForgeMoveClicked -= OnViewForgeMoveClicked;
            _view.ForgeAttackOnCooldownClicked -= OnViewForgeAttackOnCooldownClicked;
            _view.ForgeAttackFromFutureClicked -= OnViewForgeAttackFromFutureClicked;
            _view.ForgeDodgeOnCooldownClicked -= OnViewForgeDodgeOnCooldownClicked;
            TimeManager.OnTick -= OnTimeManagerTick;
            _view.Dispose();
            _cooldownAttacker = null;
        }

        private void OnViewForgeMoveClicked()
        {
            PlayerCharacter ownedCharacter = FindOwnedCharacter();
            if (ownedCharacter == null)
            {
                _presenter.ShowNoOwnedCharacter();
                return;
            }

            // When the character spawns again, the binder gives it the player's input and removes the forger until
            // the next click installs it again.
            ownedCharacter.Movement.SetInputProvider(_forgedInput);
            _forgedInput.QueueForgedMove();
            _presenter.ShowForgedMoveQueued(TimeManager.Tick);
        }

        // A real attack goes first; the forged one follows once that attack has ended but its cooldown has not, the
        // only ticks the server refuses as OnCooldown rather than WrongState.
        private void OnViewForgeAttackOnCooldownClicked()
        {
            PlayerCharacter ownedCharacter = FindOwnedCharacter();
            if (ownedCharacter == null || !ownedCharacter.Combat.Rules.HasValue)
            {
                _presenter.ShowNoOwnedCharacter();
                return;
            }

            AttackTimings timings = ownedCharacter.Combat.Rules.Value.Timings;
            uint swingTicks = timings.WindupTicks + timings.ActiveTicks + timings.RecoveryTicks;
            if (timings.CooldownTicks <= swingTicks)
            {
                _presenter.ShowNoCooldownWindow();
                return;
            }

            CharacterCombat combat = ownedCharacter.Combat;
            combat.StartAttack(combat.CreateAttackRequest());
            _cooldownAttacker = ownedCharacter;
            _cooldownAttackLocalTick = TimeManager.LocalTick + ((swingTicks + timings.CooldownTicks) / 2);
            _presenter.ShowCooldownAttackQueued(TimeManager.Tick);
        }

        private void OnTimeManagerTick()
        {
            if (_cooldownAttacker == null || TimeManager.LocalTick < _cooldownAttackLocalTick)
            {
                return;
            }

            CharacterCombat combat = _cooldownAttacker.Combat;
            _cooldownAttacker = null;
            combat.RequestAttack(combat.CreateAttackRequest());
            _presenter.ShowForgedAttackSent(TimeManager.Tick, AttackRejectionReason.OnCooldown);
        }

        private void OnViewForgeAttackFromFutureClicked()
        {
            PlayerCharacter ownedCharacter = FindOwnedCharacter();
            if (ownedCharacter == null)
            {
                _presenter.ShowNoOwnedCharacter();
                return;
            }

            CharacterCombat combat = ownedCharacter.Combat;
            AttackRequest real = combat.CreateAttackRequest();
            var futureView = new PreciseTick(real.ViewTick.Tick + FutureViewTicks, real.ViewTick.PercentAsByte);
            combat.RequestAttack(new AttackRequest(futureView, real.AimYaw));
            _presenter.ShowForgedAttackSent(TimeManager.Tick, AttackRejectionReason.TickInFuture);
        }

        // A dodge goes first, through the same forged input path, and the forged one follows once that dodge's window
        // has ended but its cooldown has not, the only ticks the server refuses as OnCooldown rather than WrongState.
        // The owner predicts both, so the second dash shows the reconcile pulling the character back.
        private void OnViewForgeDodgeOnCooldownClicked()
        {
            PlayerCharacter ownedCharacter = FindOwnedCharacter();
            if (ownedCharacter == null || !ownedCharacter.Combat.DodgeRules.HasValue)
            {
                _presenter.ShowNoOwnedCharacter();
                return;
            }

            DodgeDefinition dodge = ownedCharacter.Combat.DodgeRules.Value.Definition;
            if (dodge.CooldownTicks <= dodge.InvulnerabilityTicks)
            {
                _presenter.ShowNoDodgeCooldownWindow();
                return;
            }

            ownedCharacter.Movement.SetInputProvider(_forgedInput);
            _forgedInput.QueueDodgeThenOneOnCooldown((dodge.InvulnerabilityTicks + dodge.CooldownTicks) / 2);
            _presenter.ShowDodgeOnCooldownQueued(TimeManager.Tick);
        }

        private PlayerCharacter FindOwnedCharacter()
        {
            foreach (NetworkObject spawned in _networkManager.ClientManager.Objects.Spawned.Values)
            {
                if (spawned.IsOwner && spawned.TryGetComponent(out PlayerCharacter character))
                {
                    return character;
                }
            }

            return null;
        }
    }
}
