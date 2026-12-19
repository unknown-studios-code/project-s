using System;
using NUnit.Framework;
using ProjectS.Server.Metrics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectS.Tests.EditMode.Metrics
{
    public class ServerTrafficCounterTests
    {
        private GameObject _gameObject;
        private ServerTrafficCounter _counter;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject(nameof(ServerTrafficCounterTests));
            _counter = _gameObject.AddComponent<ServerTrafficCounter>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_gameObject);
        }

        [Test]
        public void HandleOutgoing_MessagesToClientsAndToTheServer_CountsOnlyTheServersOwn()
        {
            // GIVEN
            _counter.HandleOutgoing(Message(10), toServer: false);
            _counter.HandleOutgoing(Message(5), toServer: true);

            // WHEN
            _counter.HandleOutgoing(Message(20), toServer: false);

            // THEN
            Assert.That(
                _counter.SentBytes,
                Is.EqualTo(30),
                "Bytes the server sends to its clients add up; a client's own sends are not the server's traffic."
            );
        }

        [Test]
        public void HandleIncoming_MessagesFromClientsAndFromTheServer_CountsOnlyTheServersOwn()
        {
            // GIVEN
            _counter.HandleIncoming(Message(7), fromServer: false);
            _counter.HandleIncoming(Message(3), fromServer: true);

            // WHEN
            _counter.HandleIncoming(Message(8), fromServer: false);

            // THEN
            Assert.That(
                _counter.ReceivedBytes,
                Is.EqualTo(15),
                "Bytes the server receives from its clients add up; what a client receives is not counted."
            );
        }

        [Test]
        public void HandleOutgoing_AnyMessage_PassesItThroughUnchanged()
        {
            // GIVEN
            ArraySegment<byte> message = Message(12);

            // WHEN
            ArraySegment<byte> passed = _counter.HandleOutgoing(message, toServer: false);

            // THEN
            Assert.That(passed, Is.EqualTo(message), "Counting must never alter what FishNet sends.");
        }

        private static ArraySegment<byte> Message(int length)
        {
            return new ArraySegment<byte>(new byte[length + 4], 2, length);
        }
    }
}
