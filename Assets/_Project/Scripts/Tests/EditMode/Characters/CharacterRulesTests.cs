using System.Collections.Generic;
using System.IO;
using System.Numerics;
using FishNet.Serializing;
using NUnit.Framework;
using ProjectS.Server.Configuration;
using ProjectS.Shared.Characters;

namespace ProjectS.Tests.EditMode.Characters
{
    public class CharacterRulesTests
    {
        private const string CommittedConfigPath = "Assets/_Project/Data/Server/ServerConfig.json";
        private const int TicksPerSecond = 30;
        private const float TickDeltaSeconds = 1f / TicksPerSecond;

        private CharacterRules _server;
        private CharacterRules _client;

        [SetUp]
        public void SetUp()
        {
            ServerConfigParser.TryParse(
                File.ReadAllText(CommittedConfigPath),
                out ServerConfig config,
                new List<string>()
            );
            _server = config.ToCharacterRules(TicksPerSecond);

            var writer = new Writer();
            _server.Write(writer);
            _client = CharacterRules.Read(new Reader(writer.GetArraySegment(), networkManager: null));
        }

        [Test]
        public void Read_WhatTheServerWrote_RunsTheCharacterAtTheServersSpeed()
        {
            // GIVEN
            const sbyte fullEast = sbyte.MaxValue;

            // WHEN
            Vector2 step = _client.Movement.GetDisplacement(fullEast, 0, TickDeltaSeconds);

            // THEN
            Assert.That(step.X, Is.GreaterThan(0f), "The committed config must give the character a speed.");
            Assert.That(
                step,
                Is.EqualTo(_server.Movement.GetDisplacement(fullEast, 0, TickDeltaSeconds)),
                "A client must predict with the running speed the server moves characters at."
            );
        }

        [Test]
        public void Read_WhatTheServerWrote_CarriesTheServersJumpAndDash()
        {
            // THEN
            Assert.That(
                (
                    _client.Movement.Jump.Definition,
                    _client.Movement.Dash.DurationTicks,
                    _client.Movement.Dash.MetersPerTick
                ),
                Is.EqualTo(
                    (
                        _server.Movement.Jump.Definition,
                        _server.Movement.Dash.DurationTicks,
                        _server.Movement.Dash.MetersPerTick
                    )
                ),
                "A client must predict jumps and dashes with the height, the ticks and the distance the server uses."
            );
        }

        [Test]
        public void Read_WhatTheServerWrote_CarriesTheServersAttackAndDodge()
        {
            // THEN
            Assert.That(
                (_client.Combat.Attack, _client.Combat.Dodge),
                Is.EqualTo((_server.Combat.Attack, _server.Combat.Dodge)),
                "A client must show and gate attacks and dodges with the ticks the server decides them with."
            );
        }

        [Test]
        public void Read_WhatTheServerWrote_LeavesTheDisplacementToleranceBehind()
        {
            // GIVEN
            Vector2 step = _server.Movement.GetDisplacement(sbyte.MaxValue, 0, TickDeltaSeconds);
            Vector2 slightlyMore = step * 1.01f;

            // WHEN
            bool isAllowedOnTheServer = _server.Movement.CheckDisplacement(slightlyMore, TickDeltaSeconds).IsAllowed;
            bool isAllowedOnTheClient = _client.Movement.CheckDisplacement(slightlyMore, TickDeltaSeconds).IsAllowed;

            // THEN
            Assert.That(
                (isAllowedOnTheServer, isAllowedOnTheClient),
                Is.EqualTo((true, false)),
                "How far over the speed the server lets a character move stays on the server, or a cheater would use all of it."
            );
        }
    }
}
