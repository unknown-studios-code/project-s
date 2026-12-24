using System;
using System.Collections.Generic;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectS.Tests.EditMode.Characters
{
    /// <summary>
    /// A floor with a character on it that a test moves tick by tick, in a preview scene with physics of its own. The bodies
    /// have the real character's <see cref="CharacterController"/>, because what a jump lands on is up to the controller.
    /// </summary>
    internal sealed class MotorArena : IDisposable
    {
        public const float TickDeltaSeconds = 1f / 30f;
        public const float SpeedMetersPerSecond = 5f;
        public const float HeightMeters = 1.2f;
        public const int AirTimeTicks = 21;

        // The controller rests its skin above the floor.
        public const float RestingHeightMeters = 0.08f;

        private const string PrefabPath = "Assets/_Project/Content/Characters/PlayerBase/PF_PlayerBase.prefab";

        private readonly Scene _scene;

        public MotorArena()
        {
            _scene = EditorSceneManager.NewPreviewScene();
            var floor = new GameObject("Floor");
            SceneManager.MoveGameObjectToScene(floor, _scene);
            floor.AddComponent<BoxCollider>().size = new Vector3(60f, 1f, 60f);
            floor.transform.position = Vector3.down * 0.5f;

            Controller = AddCharacter(new Vector3(0f, RestingHeightMeters, 0f));
            Motor = new CharacterMotor(Controller);
            var jump = new JumpDefinition(HeightMeters, AirTimeTicks);
            Motor.SetMovementRules(new MovementRules(new MovementSettings(SpeedMetersPerSecond, 1.1f, jump)));
            Motor.SetDodgeRules(new DodgeRules(new DodgeDefinition(30, 11, 4f)));
        }

        public CharacterController Controller { get; }

        public CharacterMotor Motor { get; }

        public Vector3 Position => Controller.transform.position;

        public void Dispose()
        {
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        /// <summary>Puts a character that does not move on the floor.</summary>
        public CharacterController AddCharacter(Vector3 position)
        {
            CharacterController model = AssetDatabase
                .LoadAssetAtPath<GameObject>(PrefabPath)
                .GetComponent<CharacterController>();
            var body = new GameObject("Body");
            SceneManager.MoveGameObjectToScene(body, _scene);
            body.transform.position = position;
            CharacterController controller = body.AddComponent<CharacterController>();
            EditorUtility.CopySerialized(model, controller);
            Physics.SyncTransforms();
            return controller;
        }

        public void PlaceAt(Vector3 position)
        {
            Motor.SetPose(new Pose(position, Quaternion.identity));
        }

        /// <summary>Runs the same request for a number of ticks.</summary>
        /// <returns>The height of the character after each of them.</returns>
        public List<float> Run(MoveRequest request, int ticks)
        {
            var heights = new List<float>(ticks);
            for (int tick = 0; tick < ticks; tick++)
            {
                Motor.Move(request, TickDeltaSeconds);
                heights.Add(Position.y);
            }

            return heights;
        }
    }
}
