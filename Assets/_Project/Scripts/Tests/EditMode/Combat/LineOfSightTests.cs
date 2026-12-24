using NUnit.Framework;
using ProjectS.Server.Combat;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AllocationConstraints = UnityEngine.TestTools.Constraints.ConstraintExtensions;

namespace ProjectS.Tests.EditMode.Combat
{
    public class LineOfSightTests
    {
        private const string ArenaPath = "Assets/_Project/Scenes/Sandbox/CombatArena.unity";

        private static readonly Vector3 _attacker = new(0f, 0.9f, 0f);
        private static readonly Vector3 _target = new(0f, 0.9f, 2.6f);

        private Scene _scene;
        private LineOfSight _lineOfSight;

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.NewPreviewScene();
            _lineOfSight = new LineOfSight(_scene.GetPhysicsScene(), capacity: 8);
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        [Test]
        public void IsClear_NothingBetween_IsTrue()
        {
            // GIVEN

            // WHEN
            bool isClear = _lineOfSight.IsClear(_attacker, _target);

            // THEN
            Assert.That(isClear, Is.True, "In the open an attack reaches whoever its hitbox touches.");
        }

        [Test]
        public void IsClear_WallBetween_IsFalse()
        {
            // GIVEN
            Add<BoxCollider>(new Vector3(0f, 0.9f, 1.3f));

            // WHEN
            bool isClear = _lineOfSight.IsClear(_attacker, _target);

            // THEN
            Assert.That(isClear, Is.False, "A character behind a wall must be safe from a swing at the wall.");
        }

        [Test]
        public void IsClear_WallBehindTheTarget_IsTrue()
        {
            // GIVEN
            Add<BoxCollider>(new Vector3(0f, 0.9f, 3.5f));

            // WHEN
            bool isClear = _lineOfSight.IsClear(_attacker, _target);

            // THEN
            Assert.That(isClear, Is.True, "A character with its back to a wall can still be hit.");
        }

        [Test]
        public void IsClear_AnotherCharacterBetween_IsTrue()
        {
            // GIVEN
            Add<CharacterController>(new Vector3(0f, 0.9f, 1.3f));

            // WHEN
            bool isClear = _lineOfSight.IsClear(_attacker, _target);

            // THEN
            Assert.That(
                isClear,
                Is.True,
                "A swing hits everyone in front of it, so nobody hides behind another player."
            );
        }

        [Test]
        public void IsClear_WallBehindAnotherCharacter_IsFalse()
        {
            // GIVEN
            Add<CharacterController>(new Vector3(0f, 0.9f, 0.6f));
            Add<BoxCollider>(new Vector3(0f, 0.9f, 1.7f));

            // WHEN
            bool isClear = _lineOfSight.IsClear(_attacker, _target);

            // THEN
            Assert.That(isClear, Is.False, "Another character on the way must not open the wall behind it.");
        }

        [Test]
        public void IsClear_AcrossAPillarOfTheArena_IsFalse()
        {
            // GIVEN
            Scene arena = EditorSceneManager.OpenPreviewScene(ArenaPath);
            var lineOfSight = new LineOfSight(arena.GetPhysicsScene(), capacity: 8);
            Bounds pillar = FindPillar(arena);
            Vector3 middle = new(pillar.center.x, 0.9f, pillar.center.z);
            Vector3 side = Vector3.forward * (pillar.extents.z + 0.35f);

            // WHEN
            bool isClear = lineOfSight.IsClear(middle - side, middle + side);
            EditorSceneManager.ClosePreviewScene(arena);

            // THEN
            Assert.That(
                isClear,
                Is.False,
                "The pillars are the arena's cover, so their colliders must stop an attack."
            );
        }

        [Test]
        public void IsClear_AWallAndACharacter_AllocatesNothing()
        {
            // GIVEN
            Add<CharacterController>(new Vector3(0f, 0.9f, 0.6f));
            Add<BoxCollider>(new Vector3(0f, 0.9f, 1.7f));

            // WHEN
            void look() => _lineOfSight.IsClear(_attacker, _target);

            // THEN
            Assert.That(
                look,
                AllocationConstraints.AllocatingGCMemory(Is.Not),
                "Every character a swing touches is looked at, so a big fight must leave no garbage."
            );
        }

        private void Add<T>(Vector3 position)
            where T : Collider
        {
            var body = new GameObject(typeof(T).Name);
            SceneManager.MoveGameObjectToScene(body, _scene);
            body.transform.position = position;
            body.AddComponent<T>();
            Physics.SyncTransforms();
        }

        private static Bounds FindPillar(Scene arena)
        {
            foreach (GameObject root in arena.GetRootGameObjects())
            {
                Transform pillar = root.name == "Pillars" ? root.transform.GetChild(0) : root.transform.Find("Pillars");
                if (pillar != null)
                {
                    return pillar.GetComponentInChildren<Collider>().bounds;
                }
            }

            throw new AssertionException("The arena has no Pillars object.");
        }
    }
}
