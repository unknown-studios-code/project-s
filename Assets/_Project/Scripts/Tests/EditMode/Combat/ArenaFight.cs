using System;
using System.Collections.Generic;
using FishNet.Managing.Timing;
using FishNet.Object.Prediction;
using ProjectS.Server.Combat;
using ProjectS.Server.Core;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using ProjectS.Tests.EditMode.Fakes;

namespace ProjectS.Tests.EditMode.Combat
{
    /// <summary>
    /// A fight a test runs through <see cref="ArenaCombat"/> as the server does. The test says whom each swing finds; the
    /// attacks and dodges come in as the players would ask for them.
    /// </summary>
    internal sealed class ArenaFight : IDisposable
    {
        public const uint WindupTicks = 8;
        public const uint AttackCooldownTicks = 30;
        public const uint DodgeTicks = 11;
        public const uint DodgeCooldownTicks = 30;
        public const uint MaximumRewindTicks = 9;
        public const uint RespawnTicks = 90;
        public const uint RateWindowTicks = 30;
        public const int MaximumAttacksPerWindow = 5;
        public const int Damage = 10;
        public const int MaximumTargets = 2;
        public const uint ViewDelayTicks = 5;
        public const byte ViewPercent = 40;
        public const ushort AimYaw = 16384;

        private const int Capacity = 8;

        private readonly List<HitResolution> _hits = new();

        public ArenaFight()
        {
            // Active for 3 ticks and recovering for 11: idle again 22 ticks after an attack starts.
            var timings = new AttackTimings(WindupTicks, 3, 11, AttackCooldownTicks);
            var settings = new ArenaCombatSettings(
                new AttackDefinition(timings, 2f, 1f, 2f, Damage, MaximumTargets),
                new DodgeDefinition(DodgeCooldownTicks, DodgeTicks, 4f),
                new RequestRate(MaximumAttacksPerWindow, RateWindowTicks),
                MaximumRewindTicks,
                RespawnTicks,
                Capacity
            );
            Combat = new ArenaCombat(settings, HitValidator, RejectionLogger);
            Combat.HitResolved += OnCombatHitResolved;
        }

        public ArenaCombat Combat { get; }

        public FakeHitValidator HitValidator { get; } = new();

        public FakeRejectionLogger RejectionLogger { get; } = new();

        public IReadOnlyList<HitResolution> Hits => _hits;

        public void Dispose()
        {
            Combat.HitResolved -= OnCombatHitResolved;
        }

        public FakeCombatant Join(CharacterId id, int health = FakeCombatant.FullHealth)
        {
            var combatant = new FakeCombatant(id, health);
            Combat.Join(combatant);
            return combatant;
        }

        /// <summary>Asks for an attack the way a client 150 ms away does, seeing the world a few ticks late.</summary>
        public AttackRejectionReason Attack(CharacterId attacker, uint tick)
        {
            return Attack(attacker, tick, new PreciseTick(tick - ViewDelayTicks, ViewPercent));
        }

        public AttackRejectionReason Attack(CharacterId attacker, uint tick, PreciseTick view)
        {
            var receipt = new AttackReceipt(attacker, isSenderOwner: true, tick);
            return Combat.Handle(receipt, new AttackRequest(view, AimYaw));
        }

        public bool Dodge(CharacterId dodger, uint tick, MovementPhase phase = MovementPhase.Grounded)
        {
            return Combat.TryStartDodge(
                new MovementTick(dodger, tick, ReplicateState.Ticked | ReplicateState.Created, phase)
            );
        }

        /// <summary>Starts a swing whose hitbox opens on <paramref name="hitTick"/> and finds the targets, closest first.</summary>
        public void SwingToHitOn(uint hitTick, CharacterId attacker, params CharacterId[] targets)
        {
            HitValidator.SetTargets(attacker, targets);
            Attack(attacker, hitTick - WindupTicks);
        }

        private void OnCombatHitResolved(HitResolution resolution)
        {
            _hits.Add(resolution);
        }
    }
}
