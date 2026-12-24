using System.Collections.Generic;
using NUnit.Framework;
using ProjectS.Client.Combat;
using ProjectS.Server.Configuration;
using UnityEditor;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Combat
{
    public class SwingFootprintTests
    {
        private const string PrefabPath = "Assets/_Project/Content/Characters/PlayerBase/PF_PlayerBase.prefab";
        private const float JustInsideMeters = -0.02f;
        private const float JustOutsideMeters = 0.02f;

        [TestCase(JustInsideMeters, true)]
        [TestCase(JustOutsideMeters, false)]
        public void Contains_AtTheEdgeOfTheServersHitbox_AgreesWithTheServer(float edgeMeters, bool isExpected)
        {
            // GIVEN
            ServerConfigFile.TryLoad(ServerConfigFile.DefaultPath, out ServerConfig config, new List<string>());
            BasicAttackConfig attack = config.Combat.BasicAttack;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            float bodyRadius = prefab.GetComponentInChildren<CapsuleCollider>(true).radius;
            float distance = attack.ReachMeters + attack.RadiusMeters + bodyRadius + edgeMeters;
            var swing = new ShownSwing(startTick: 1, tick: 2, new Pose(Vector3.one, Quaternion.Euler(0f, 90f, 0f)));

            // WHEN
            SwingFootprint footprint = prefab.GetComponent<SwingView>().GetFootprint();

            // THEN
            Assert.That(
                footprint.Contains(swing, Vector3.one + (Vector3.right * distance)),
                Is.EqualTo(isExpected),
                "The client tells its own hits apart with the hitbox the server hits with."
            );
        }
    }
}
