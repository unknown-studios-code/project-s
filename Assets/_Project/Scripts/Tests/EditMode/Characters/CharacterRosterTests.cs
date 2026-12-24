using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectS.Client.Characters;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Tests.EditMode.Fakes;
using UnityEditor;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Characters
{
    public class CharacterRosterTests
    {
        private const string PrefabPath = "Assets/_Project/Content/Characters/PlayerBase/PF_PlayerBase.prefab";
        private const int MyId = 7;
        private const int OtherId = 8;
        private const int ThirdId = 9;

        private readonly List<GameObject> _objects = new();
        private readonly List<string> _events = new();
        private FakeCharacterSpawns _spawns;
        private CharacterRoster _roster;

        [SetUp]
        public void SetUp()
        {
            _events.Clear();
            _spawns = new FakeCharacterSpawns();
            _roster = new CharacterRoster(_spawns);
            _roster.CharacterJoined += OnRosterCharacterJoined;
            _roster.CharacterLeft += OnRosterCharacterLeft;
            _roster.CharacterAttacked += OnRosterCharacterAttacked;
            _roster.CharacterHealthChanged += OnRosterCharacterHealthChanged;
        }

        [TearDown]
        public void TearDown()
        {
            _roster.CharacterJoined -= OnRosterCharacterJoined;
            _roster.CharacterLeft -= OnRosterCharacterLeft;
            _roster.CharacterAttacked -= OnRosterCharacterAttacked;
            _roster.CharacterHealthChanged -= OnRosterCharacterHealthChanged;
            _roster.Dispose();
            _objects.ForEach(Object.DestroyImmediate);
            _objects.Clear();
        }

        [Test]
        public void CharacterSpawned_MineAndAnother_KnowsWhichIsWhich()
        {
            // GIVEN
            PlayerCharacter mine = CreateCharacter();
            PlayerCharacter other = CreateCharacter();

            // WHEN
            _spawns.Spawn(OtherId, other);
            _spawns.Spawn(MyId, mine, isMine: true);

            // THEN
            Assert.That(_roster.Mine, Is.SameAs(mine), "The character the local player owns must be the roster's own.");
            Assert.That(
                _roster.Others.Select(member => (member.Id, member.Character)),
                Is.EqualTo(new[] { (OtherId, other) }),
                "Everyone else must be among the others, and the player's own character must not."
            );
            Assert.That(_events, Is.EqualTo(new[] { "8 joined", "7 joined" }), "Each arrival must be told once.");
        }

        [Test]
        public void ObjectRemoved_AnotherCharacter_IsForgottenAndHeardNoMore()
        {
            // GIVEN
            PlayerCharacter other = CreateCharacter();
            _spawns.Spawn(MyId, CreateCharacter(), isMine: true);
            _spawns.Spawn(OtherId, other);
            _events.Clear();

            // WHEN
            _spawns.Remove(OtherId);

            // THEN
            StartAttack(other);
            LoseHealth(other);
            Assert.That(_roster.Others, Is.Empty, "A character that left must not be found as a target any more.");
            Assert.That(
                _events,
                Is.EqualTo(new[] { "8 left" }),
                "A pooled character comes back as another player's, so the roster must have stopped listening to it."
            );
        }

        [Test]
        public void ObjectRemoved_NotACharacter_ChangesNothing()
        {
            // GIVEN
            _spawns.Spawn(OtherId, CreateCharacter());
            _events.Clear();

            // WHEN
            _spawns.Remove(ThirdId);

            // THEN
            Assert.That(
                (_roster.Others.Count, _events.Count),
                Is.EqualTo((1, 0)),
                "FishNet tells of every object that goes, characters or not."
            );
        }

        [Test]
        public void ObjectRemoved_MyCharacter_LeavesThePlayerWithoutOne()
        {
            // GIVEN
            _spawns.Spawn(MyId, CreateCharacter(), isMine: true);

            // WHEN
            _spawns.Remove(MyId);

            // THEN
            Assert.That(_roster.Mine, Is.Null, "Input and camera must not keep acting on a character that is gone.");
        }

        [Test]
        public void ObjectsCleared_ConnectionStopped_TellsThatEachCharacterLeft()
        {
            // GIVEN
            PlayerCharacter other = CreateCharacter();
            _spawns.Spawn(MyId, CreateCharacter(), isMine: true);
            _spawns.Spawn(OtherId, other);
            _events.Clear();

            // WHEN
            _spawns.Clear();

            // THEN
            StartAttack(other);
            Assert.That(_events, Is.EquivalentTo(new[] { "7 left", "8 left" }), "Nobody is here without a connection.");
            Assert.That(
                (_roster.Mine == null, _roster.Others.Count),
                Is.EqualTo((true, 0)),
                "The next connection starts with an empty arena."
            );
        }

        [Test]
        public void AttackStarted_TwoCharacters_TellsWhoAttacked()
        {
            // GIVEN
            PlayerCharacter mine = CreateCharacter();
            PlayerCharacter other = CreateCharacter();
            _spawns.Spawn(MyId, mine, isMine: true);
            _spawns.Spawn(OtherId, other);
            _events.Clear();

            // WHEN
            StartAttack(other);
            StartAttack(mine);

            // THEN
            Assert.That(
                _events,
                Is.EqualTo(new[] { "8 attacked", "7 attacked" }),
                "A character's own event does not say whose it is, so the roster must."
            );
        }

        [Test]
        public void HealthChanged_AnotherCharacter_TellsWhoLostHowMuch()
        {
            // GIVEN
            PlayerCharacter other = CreateCharacter();
            _spawns.Spawn(OtherId, other);
            _events.Clear();

            // WHEN
            LoseHealth(other);

            // THEN
            Assert.That(_events, Is.EqualTo(new[] { "8 from 100 to 90" }), "The hit feedback needs both.");
        }

        private PlayerCharacter CreateCharacter()
        {
            GameObject instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            _objects.Add(instance);
            return instance.GetComponent<PlayerCharacter>();
        }

        private static void StartAttack(PlayerCharacter character)
        {
            character.Combat.ShowAttack(aimYaw: 0);
        }

        private static void LoseHealth(PlayerCharacter character)
        {
            character.Health.ShowChange(new HealthChange(100, 90));
        }

        private void OnRosterCharacterJoined(RosterMember member)
        {
            _events.Add($"{member.Id} joined");
        }

        private void OnRosterCharacterLeft(RosterMember member)
        {
            _events.Add($"{member.Id} left");
        }

        private void OnRosterCharacterAttacked(RosterMember member)
        {
            _events.Add($"{member.Id} attacked");
        }

        private void OnRosterCharacterHealthChanged(MemberHealthChange changed)
        {
            _events.Add($"{changed.Member.Id} from {changed.Change.Previous} to {changed.Change.Current}");
        }
    }
}
