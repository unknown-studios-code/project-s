// Turns the FBX files author-clips.py wrote into the player's animation assets. build-player-animations.mjs compiles this
// file in memory in the open Editor (unity command script run), so it is never part of a build and needs no .meta.
//
// It imports each FBX as a humanoid on the character's own avatar, keeps only the clip, and builds the avatar mask, the
// Animator controller and the mesh of the slash. Every asset is updated in place, so its GUID and the prefab's references
// survive another run. The FBX files and the folder they were imported from are deleted at the end.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class PlayerAnimationsImport
{
    private const string ImportFolder = "Assets/PlayerAnimationsImport";
    private const string Home = "Assets/_Project/Content/Characters/PlayerBase/";
    private const string CharacterPath = "Assets/PolygonPrototype/Models/FixedScaleCharacters/Characters.fbx";

    // The speed the runs are authored at, in meters per second: RUN_SPEED in clips.py.
    private const float RunSpeed = 5f;

    // The slash falls from the right shoulder to the left hip, as the attack clip's blade does.
    private const float SlashTiltDegrees = 24f;
    private static readonly Color SlashShade = new(0.3f, 0.7f, 1f);
    private const int SlashColumns = 32;
    private const int SlashRows = 14;

    // Clockwise from the front, 45 degrees apart.
    private static readonly string[] Runs =
    {
        "RunForward", "RunForwardRight", "RunRight", "RunBackwardRight", "RunBackward", "RunBackwardLeft", "RunLeft", "RunForwardLeft",
    };
    private static readonly string[] Dodges = { "DodgeForward", "DodgeRight", "DodgeBackward", "DodgeLeft" };
    private static readonly string[] Jumps = { "JumpForward", "JumpRight", "JumpBackward", "JumpLeft" };

    // The slash that keeps the chest to the front over the pelvis of each run above.
    private static readonly string[] RunningAttacks =
    {
        "Attack", "AttackTurnedRight", "AttackTurnedRight", "AttackTurnedLeft", "Attack", "AttackTurnedRight", "AttackTurnedLeft", "AttackTurnedLeft",
    };

    public static string Run(string fbxFolder, float reachMeters, float radiusMeters, float heightMeters)
    {
        var clips = new Dictionary<string, AnimationClip>();
        try
        {
            Directory.CreateDirectory(ImportFolder);
            foreach (string file in Directory.GetFiles(fbxFolder, "*.fbx")) File.Copy(file, Path.Combine(ImportFolder, Path.GetFileName(file)), true);
            AssetDatabase.Refresh();
            foreach (string file in Directory.GetFiles(ImportFolder, "*.fbx")) clips.Add(Path.GetFileNameWithoutExtension(file), ImportClip(file.Replace('\\', '/')));
        }
        finally
        {
            AssetDatabase.DeleteAsset(ImportFolder);
        }

        AvatarMask upperBody = BuildUpperBodyMask();
        BuildController(clips, upperBody);
        BuildSlashMesh(new Vector3(0f, heightMeters / 2f, reachMeters), radiusMeters);
        AssetDatabase.SaveAssets();
        return $"{clips.Count} clips, the mask, the controller and the slash mesh are in {Home}";
    }

    private static AnimationClip ImportClip(string fbx)
    {
        string name = Path.GetFileNameWithoutExtension(fbx);
        bool isLoop = name == "Idle" || name.StartsWith("Run", StringComparison.Ordinal);
        var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
        importer.sourceAvatar = AssetDatabase.LoadAllAssetsAtPath(CharacterPath).OfType<Avatar>().Single();
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
        importer.animationRotationError = 0.3f;
        importer.animationPositionError = 0.3f;
        ModelImporterClipAnimation take = importer.defaultClipAnimations.Single();
        take.name = "A_PlayerBase_" + name;
        take.loopTime = isLoop;
        // The clips play in place: the network moves the character, so every bit of body motion stays in the pose.
        take.lockRootRotation = take.lockRootHeightY = take.lockRootPositionXZ = true;
        take.keepOriginalOrientation = take.keepOriginalPositionY = take.keepOriginalPositionXZ = true;
        // A flinch adds to whatever the body does, so it plays as the difference from the guard its first frame holds.
        take.hasAdditiveReferencePose = name == "Hit";
        importer.clipAnimations = new[] { take };
        importer.SaveAndReimport();

        AnimationClip imported = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Single(clip => clip.name == take.name);
        AnimationClip copy = UnityEngine.Object.Instantiate(imported);
        copy.name = take.name;
        return Store(copy, Home + take.name + ".anim");
    }

    private static T Store<T>(T asset, string path) where T : UnityEngine.Object
    {
        T existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        EditorUtility.CopySerialized(asset, existing);
        existing.name = Path.GetFileNameWithoutExtension(path);
        EditorUtility.SetDirty(existing);
        UnityEngine.Object.DestroyImmediate(asset);
        return existing;
    }

    private static AvatarMask BuildUpperBodyMask()
    {
        var mask = new AvatarMask();
        for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
        {
            bool isLower = part is AvatarMaskBodyPart.Root or AvatarMaskBodyPart.LeftLeg or AvatarMaskBodyPart.RightLeg
                or AvatarMaskBodyPart.LeftFootIK or AvatarMaskBodyPart.RightFootIK;
            mask.SetHumanoidBodyPartActive(part, !isLower);
        }
        return Store(mask, Home + "AM_PlayerBase_UpperBody.mask");
    }

    // The code names every state, so the controller has no transitions. CharacterAnimationView holds the same names.
    private static void BuildController(Dictionary<string, AnimationClip> clips, AvatarMask upperBody)
    {
        const string path = Home + "AC_PlayerBase.controller";
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.layers = Array.Empty<AnimatorControllerLayer>();
        controller.parameters = Array.Empty<AnimatorControllerParameter>();
        foreach (UnityEngine.Object part in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (part != controller) UnityEngine.Object.DestroyImmediate(part, true);
        }

        foreach (string parameter in new[] { "VelocityRight", "VelocityForward", "SwingTime", "DodgeTime", "JumpTime" })
        {
            controller.AddParameter(parameter, AnimatorControllerParameterType.Float);
        }

        AnimatorStateMachine body = AddLayer(controller, "Body", 1f, null, AnimatorLayerBlendingMode.Override);
        AnimatorState locomotion = AddState(body, "Locomotion", BuildDirections(controller, "Locomotion", clips, Runs, clips["Idle"]));
        AnimatorState dodge = AddState(body, "Dodge", BuildDirections(controller, "Dodge", clips, Dodges, null));
        dodge.timeParameterActive = true;
        dodge.timeParameter = "DodgeTime";
        AnimatorState jump = AddState(body, "Jump", BuildDirections(controller, "Jump", clips, Jumps, clips["JumpInPlace"]));
        jump.timeParameterActive = true;
        jump.timeParameter = "JumpTime";
        AddState(body, "Death", clips["Death"]);
        body.defaultState = locomotion;

        // The same swing twice: the whole body while standing, and only the upper body over running legs.
        AddSwingLayer(controller, "SwingStanding", 0f, null, clips["Attack"]);
        AddSwingLayer(controller, "SwingUpperBody", 1f, upperBody, BuildDirections(controller, "Swing", clips, RunningAttacks, clips["Attack"]));

        AnimatorStateMachine hit = AddLayer(controller, "Hit", 1f, null, AnimatorLayerBlendingMode.Additive);
        hit.defaultState = AddState(hit, "Empty", null);
        AddState(hit, "Hit", clips["Hit"]);
        EditorUtility.SetDirty(controller);
    }

    private static void AddSwingLayer(AnimatorController controller, string name, float weight, AvatarMask mask, Motion motion)
    {
        AnimatorStateMachine layer = AddLayer(controller, name, weight, mask, AnimatorLayerBlendingMode.Override);
        layer.defaultState = AddState(layer, "Empty", null);
        AnimatorState swing = AddState(layer, "Swing", motion);
        swing.timeParameterActive = true;
        swing.timeParameter = "SwingTime";
    }

    private static AnimatorStateMachine AddLayer(AnimatorController controller, string name, float weight, AvatarMask mask, AnimatorLayerBlendingMode blending)
    {
        var machine = new AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(machine, controller);
        controller.AddLayer(new AnimatorControllerLayer
        {
            name = name,
            defaultWeight = weight,
            avatarMask = mask,
            blendingMode = blending,
            stateMachine = machine,
        });
        return machine;
    }

    private static AnimatorState AddState(AnimatorStateMachine machine, string name, Motion motion)
    {
        AnimatorState state = machine.AddState(name);
        state.motion = motion;
        return state;
    }

    // One clip per direction, placed where the body's velocity relative to its facing plays it at full weight.
    private static BlendTree BuildDirections(AnimatorController controller, string name, Dictionary<string, AnimationClip> clips, string[] directions, AnimationClip standing)
    {
        var tree = new BlendTree
        {
            name = name,
            hideFlags = HideFlags.HideInHierarchy,
            blendType = BlendTreeType.SimpleDirectional2D,
            blendParameter = "VelocityRight",
            blendParameterY = "VelocityForward",
        };
        AssetDatabase.AddObjectToAsset(tree, controller);
        if (standing != null) tree.AddChild(standing, Vector2.zero);
        for (int i = 0; i < directions.Length; i++)
        {
            float bearing = 2f * Mathf.PI * i / directions.Length;
            tree.AddChild(clips[directions[i]], new Vector2(Mathf.Sin(bearing), Mathf.Cos(bearing)) * RunSpeed);
        }
        return tree;
    }

    // A disc in the plane of the cut, on the hitbox's own center and radius, so its outline is exactly where the swing hits.
    // The light gathers on the far rim, streaked like a blade's trail and strongest on the side the blade ends on, and the
    // rest stays faint enough to see the opponent through.
    private static void BuildSlashMesh(Vector3 center, float radius)
    {
        var vertices = new List<Vector3>();
        var colors = new List<Color>();
        var triangles = new List<int>();
        Quaternion tilt = Quaternion.AngleAxis(SlashTiltDegrees, Vector3.forward);
        for (int column = 0; column <= SlashColumns; column++)
        {
            // Even steps along the rim rather than across the disc, which would leave its ends coarse.
            float x = Mathf.Sin(Mathf.Lerp(-0.5f, 0.5f, (float)column / SlashColumns) * Mathf.PI);
            float half = Mathf.Sqrt(1f - x * x);
            float sweep = Mathf.Lerp(1f, 0.4f, (x + 1f) / 2f) * Mathf.SmoothStep(0f, 1f, half * 2f);
            for (int row = 0; row <= SlashRows; row++)
            {
                float outward = (float)row / SlashRows;
                vertices.Add(tilt * new Vector3(x, 0f, Mathf.Lerp(-half, half, outward)) * radius + center);
                float streak = row % 3 == 1 ? 0.55f : 1f;
                float light = Mathf.Pow(outward, 1.6f) * streak * sweep;
                Color color = Color.Lerp(SlashShade, Color.white, light * light);
                color.a = Mathf.Lerp(0.2f, 1f, light);
                colors.Add(color);
                if (column == SlashColumns || row == SlashRows) continue;
                int first = column * (SlashRows + 1) + row, next = first + SlashRows + 1;
                triangles.AddRange(new[] { first, first + 1, next, next, first + 1, next + 1 });
            }
        }
        const string path = Home + "SM_PlayerBase_Slash.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) AssetDatabase.CreateAsset(mesh = new Mesh(), path);
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
    }
}
