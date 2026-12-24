using System.Collections.Generic;
using System.Linq;
using FishNet.Component.ColliderRollback;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Combat
{
    public class PlayerBasePrefabTests
    {
        private const string PrefabPath = "Assets/_Project/Content/Characters/PlayerBase/PF_PlayerBase.prefab";

        private GameObject _prefab;

        [SetUp]
        public void SetUp()
        {
            _prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }

        [Test]
        public void ColliderRollback_ColliderParents_NeverIncludeTheRoot()
        {
            // GIVEN

            // WHEN
            IEnumerable<GameObject> rolledBack = GetColliderParents();

            // THEN
            Assert.That(
                rolledBack,
                Has.None.EqualTo(_prefab),
                "FishNet returns a rolled back object to the local position it spawned with, so rolling back the root "
                    + "sends every character to its spawn point on every swing. Roll back a child that holds the hit capsule."
            );
        }

        [Test]
        public void ColliderRollback_ColliderParents_HoldEveryHitCapsule()
        {
            // GIVEN
            IEnumerable<GameObject> hitCapsules = _prefab
                .GetComponentsInChildren<Collider>(true)
                .Where(collider => collider.isTrigger)
                .Select(collider => collider.gameObject);

            // WHEN
            IEnumerable<GameObject> rolledBack = GetColliderParents();

            // THEN
            Assert.That(
                rolledBack,
                Is.EquivalentTo(hitCapsules),
                "Hits are checked against the trigger capsules where the attacker saw them, so those must roll back."
            );
        }

        private GameObject[] GetColliderParents()
        {
            var rollback = new SerializedObject(_prefab.GetComponent<ColliderRollback>());
            SerializedProperty parents = rollback.FindProperty("_colliderParents");
            return Enumerable
                .Range(0, parents.arraySize)
                .Select(index => (GameObject)parents.GetArrayElementAtIndex(index).objectReferenceValue)
                .ToArray();
        }
    }
}
