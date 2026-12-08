using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UdonSharp;
using UdonSharp.Compiler;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDK3.Components;
using VRC.SDKBase;

public static class CarSetupWizard
{
    private const string DefaultScenePath = "Assets/Scenes/VRCDefaultWorldScene.unity";
    private const string TestScenePath = "Assets/Coche/Scenes/Coche.unity";
    private const string PrefabPath = "Assets/Coche/Prefabs/Coche.prefab";
    private const string CarLayerName = "Interactive";
    private const string GroundLayerName = "Environment";

    private static Material bodyMaterial;
    private static Material trimMaterial;
    private static Material tireMaterial;
    private static Material seatMaterial;
    private static Material groundMaterial;
    private static Material rampMaterial;
    private static Material markerMaterial;

    [MenuItem("Bilbao/Coche/Reconstruir coche y escena")]
    public static void RebuildCarAndScene()
    {
        if (!EnsureUdonProgramAssets())
        {
            return;
        }

        if (!ValidateProject())
        {
            return;
        }

        bool outputsExist = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null ||
                           AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScenePath) != null;
        if (outputsExist && !EditorUtility.DisplayDialog(
                "Reconstruir coche de pruebas",
                "Esto sustituirÃ¡ el prefab Coche.prefab y la escena de pruebas Coche.unity por la versiÃ³n generada. Guarda antes cualquier personalizaciÃ³n que quieras conservar.",
                "Reconstruir",
                "Cancelar"))
        {
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        try
        {
            EnsureMaterials();
            EnsureWindClip();
            BuildPrefab();
            BuildTestScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog(
                "Coche de pruebas creado",
                "Se generaron Assets/Coche/Prefabs/Coche.prefab y Assets/Coche/Scenes/Coche.unity. La escena estÃ¡ aÃ±adida a Build Settings y quedÃ³ abierta para probarla.",
                "Perfecto");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog(
                "No se pudo generar el coche",
                "Unity encontrÃ³ un error durante la generaciÃ³n. Revisa la consola para ver el detalle.\n\n" + exception.Message,
                "Cerrar");
        }
    }

    [MenuItem("Bilbao/Coche/Reparar referencias de escenas")]
    public static void RepairSceneReferences()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        Scene previousActiveScene = SceneManager.GetActiveScene();
        List<string> openedScenePaths = new List<string>();
        int removedOverrides = 0;
        int removedNetworkIds = 0;

        try
        {
            string[] scenePaths =
            {
                "Assets/Scenes/Bilbao.unity",
                "Assets/Mapa/Scenes/MapaBilbao.unity"
            };

            for (int i = 0; i < scenePaths.Length; i++)
            {
                string scenePath = scenePaths[i];
                Scene scene = SceneManager.GetSceneByPath(scenePath);
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                    openedScenePaths.Add(scenePath);
                }

                int sceneOverrides = RemoveMissingPrefabOverrides(scene);
                int sceneNetworkIds = RemoveMissingNetworkIds(scene);
                removedOverrides += sceneOverrides;
                removedNetworkIds += sceneNetworkIds;

                if (sceneOverrides > 0 || sceneNetworkIds > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
            }

            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog(
                "Referencias revisadas",
                "Se eliminaron " + removedOverrides + " overrides sin objeto de origen y " + removedNetworkIds + " Network IDs vacÃ­os. Las escenas y el resto de sus cambios se conservaron.",
                "Aceptar");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog(
                "No se pudieron reparar las referencias",
                "Revisa la consola de Unity. No se reconstruyeron las escenas.\n\n" + exception.Message,
                "Cerrar");
        }
        finally
        {
            for (int i = 0; i < openedScenePaths.Count; i++)
            {
                Scene openedScene = SceneManager.GetSceneByPath(openedScenePaths[i]);
                if (openedScene.IsValid() && openedScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(openedScene, true);
                }
            }

            if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
            {
                SceneManager.SetActiveScene(previousActiveScene);
            }
        }
    }

    private static int RemoveMissingPrefabOverrides(Scene scene)
    {
        List<GameObject> prefabRoots = new List<GameObject>();
        GameObject[] rootObjects = scene.GetRootGameObjects();
        for (int i = 0; i < rootObjects.Length; i++)
        {
            CollectPrefabInstanceRoots(rootObjects[i].transform, prefabRoots);
        }

        int removedCount = 0;
        for (int i = 0; i < prefabRoots.Count; i++)
        {
            PropertyModification[] modifications = PrefabUtility.GetPropertyModifications(prefabRoots[i]);
            if (modifications == null || modifications.Length == 0)
            {
                continue;
            }

            List<PropertyModification> validModifications = new List<PropertyModification>();
            for (int j = 0; j < modifications.Length; j++)
            {
                PropertyModification modification = modifications[j];
                if (modification == null || modification.target == null)
                {
                    removedCount++;
                    continue;
                }

                validModifications.Add(modification);
            }

            if (validModifications.Count != modifications.Length)
            {
                PrefabUtility.SetPropertyModifications(prefabRoots[i], validModifications.ToArray());
            }
        }

        return removedCount;
    }

    private static void CollectPrefabInstanceRoots(Transform parent, List<GameObject> prefabRoots)
    {
        if (PrefabUtility.IsAnyPrefabInstanceRoot(parent.gameObject))
        {
            prefabRoots.Add(parent.gameObject);
        }

        for (int i = 0; i < parent.childCount; i++)
        {
            CollectPrefabInstanceRoots(parent.GetChild(i), prefabRoots);
        }
    }

    private static int RemoveMissingNetworkIds(Scene scene)
    {
        int removedCount = 0;
        GameObject[] rootObjects = scene.GetRootGameObjects();
        for (int i = 0; i < rootObjects.Length; i++)
        {
            VRCSceneDescriptor[] descriptors = rootObjects[i].GetComponentsInChildren<VRCSceneDescriptor>(true);
            for (int j = 0; j < descriptors.Length; j++)
            {
                SerializedObject serializedDescriptor = new SerializedObject(descriptors[j]);
                SerializedProperty networkIds = serializedDescriptor.FindProperty("NetworkIDs");
                if (networkIds == null || !networkIds.isArray)
                {
                    continue;
                }

                bool changed = false;
                for (int k = networkIds.arraySize - 1; k >= 0; k--)
                {
                    SerializedProperty networkId = networkIds.GetArrayElementAtIndex(k);
                    SerializedProperty networkObject = networkId.FindPropertyRelative("gameObject");
                    if (networkObject == null || networkObject.objectReferenceValue != null)
                    {
                        continue;
                    }

                    int sizeBeforeDelete = networkIds.arraySize;
                    networkIds.DeleteArrayElementAtIndex(k);
                    if (networkIds.arraySize == sizeBeforeDelete)
                    {
                        networkIds.DeleteArrayElementAtIndex(k);
                    }

                    removedCount++;
                    changed = true;
                }

                if (changed)
                {
                    serializedDescriptor.ApplyModifiedProperties();
                    EditorUtility.SetDirty(descriptors[j]);
                }
            }
        }

        return removedCount;
    }

    private static bool EnsureUdonProgramAssets()
    {
        try
        {
            bool createdAsset = false;
            createdAsset |= EnsureUdonProgramAsset("Assets/Coche/Scripts/ArcadeCarController.cs", "Assets/Coche/Scripts/ArcadeCarController.asset");
            createdAsset |= EnsureUdonProgramAsset("Assets/Coche/Scripts/CarSeat.cs", "Assets/Coche/Scripts/CarSeat.asset");

            if (createdAsset)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                UdonSharpCompilerV1.CompileSync();
            }

            return true;
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog(
                "No se pudieron preparar los programas Udon",
                "Revisa la consola de Unity y corrige los errores de compilaciÃ³n antes de volver a ejecutar el generador.\n\n" + exception.Message,
                "Cerrar");
            return false;
        }
    }

    private static bool IsProgramReady(UdonSharpProgramAsset programAsset)
    {
        return programAsset != null &&
               programAsset.sourceCsScript != null &&
               programAsset.CompiledVersion >= programAsset.ScriptVersion;
    }

    private static bool EnsureUdonProgramAsset(string scriptPath, string assetPath)
    {
        if (AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(assetPath) != null)
        {
            return false;
        }

        MonoScript sourceScript = AssetDatabase.LoadAssetAtPath<MonoScript>(scriptPath);
        if (sourceScript == null)
        {
            throw new InvalidOperationException("Unity todavÃ­a no ha importado el script " + scriptPath + ". Espera a que termine la compilaciÃ³n y vuelve a intentarlo.");
        }

        UdonSharpProgramAsset programAsset = ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
        programAsset.sourceCsScript = sourceScript;
        AssetDatabase.CreateAsset(programAsset, assetPath);
        return true;
    }

    private static bool ValidateProject()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(DefaultScenePath) == null)
        {
            EditorUtility.DisplayDialog("No se encontrÃ³ la escena base", "Falta Assets/Scenes/VRCDefaultWorldScene.unity, necesaria para conservar el VRCSceneDescriptor de VRChat.", "Cerrar");
            return false;
        }

        if (LayerMask.NameToLayer(CarLayerName) < 0 || LayerMask.NameToLayer(GroundLayerName) < 0)
        {
            EditorUtility.DisplayDialog("Faltan capas del proyecto", "El generador espera las capas Interactive y Environment que incluye la configuraciÃ³n de VRChat.", "Cerrar");
            return false;
        }

        UdonSharpProgramAsset controllerProgram = UdonSharpEditorUtility.GetUdonSharpProgramAsset(typeof(ArcadeCarController));
        UdonSharpProgramAsset seatProgram = UdonSharpEditorUtility.GetUdonSharpProgramAsset(typeof(CarSeat));
        if (!IsProgramReady(controllerProgram) || !IsProgramReady(seatProgram))
        {
            EditorUtility.DisplayDialog("UdonSharp no estÃ¡ listo", "Unity importÃ³ los scripts, pero UdonSharp todavÃ­a no ha generado los programas. Revisa la consola, espera a que compile y vuelve a ejecutar el menÃº.", "Cerrar");
            return false;
        }

        return true;
    }

    private static void EnsureMaterials()
    {
        bodyMaterial = GetOrCreateMaterial("Assets/Coche/Materials/Coche_Naranja.mat", new Color(0.95f, 0.22f, 0.045f));
        trimMaterial = GetOrCreateMaterial("Assets/Coche/Materials/Coche_Negro.mat", new Color(0.055f, 0.065f, 0.075f));
        tireMaterial = GetOrCreateMaterial("Assets/Coche/Materials/Coche_Goma.mat", new Color(0.035f, 0.04f, 0.045f));
        seatMaterial = GetOrCreateMaterial("Assets/Coche/Materials/Coche_Asientos.mat", new Color(0.12f, 0.22f, 0.28f));
        groundMaterial = GetOrCreateMaterial("Assets/Coche/Materials/Pruebas_Suelo.mat", new Color(0.28f, 0.32f, 0.3f));
        rampMaterial = GetOrCreateMaterial("Assets/Coche/Materials/Pruebas_Rampa.mat", new Color(0.85f, 0.55f, 0.12f));
        markerMaterial = GetOrCreateMaterial("Assets/Coche/Materials/Pruebas_Obstaculos.mat", new Color(0.15f, 0.62f, 0.38f));

        const string physicsMaterialPath = "Assets/Coche/Materials/Coche_Suelo.physicMaterial";
        PhysicMaterial physicsMaterial = AssetDatabase.LoadAssetAtPath<PhysicMaterial>(physicsMaterialPath);
        if (physicsMaterial == null)
        {
            physicsMaterial = new PhysicMaterial("Coche - agarre de pruebas");
            AssetDatabase.CreateAsset(physicsMaterial, physicsMaterialPath);
        }

        physicsMaterial.staticFriction = 0.75f;
        physicsMaterial.dynamicFriction = 0.65f;
        physicsMaterial.frictionCombine = PhysicMaterialCombine.Average;
        physicsMaterial.bounciness = 0f;
        physicsMaterial.bounceCombine = PhysicMaterialCombine.Minimum;
        EditorUtility.SetDirty(physicsMaterial);
    }

    private static Material GetOrCreateMaterial(string path, Color color)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader standardShader = Shader.Find("Standard");
            if (standardShader == null)
            {
                throw new InvalidOperationException("No se encontrÃ³ el shader Standard del Built-in Render Pipeline.");
            }

            material = new Material(standardShader);
            material.name = System.IO.Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(material, path);
        }

        material.color = color;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void BuildPrefab()
    {
        Scene previousActiveScene = SceneManager.GetActiveScene();
        Scene prefabScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        EditorSceneManager.SetActiveScene(prefabScene);

        try
        {
            GameObject car = CreateCarHierarchy();
            ArcadeCarController controller = car.GetComponent<ArcadeCarController>();
            CarSeat driverSeat = car.transform.Find("Seats/Central").GetComponent<CarSeat>();

            controller.body = car.GetComponent<Rigidbody>();
            controller.objectSync = car.GetComponent<VRCObjectSync>();
            controller.visualRoot = car.transform.Find("BodyVisual");
            controller.driverSeat = driverSeat;
            controller.rearLeftSmoke = car.transform.Find("Effects/RearLeftSmoke").GetComponent<ParticleSystem>();
            controller.rearRightSmoke = car.transform.Find("Effects/RearRightSmoke").GetComponent<ParticleSystem>();
            controller.speedLines = car.transform.Find("Effects/SpeedLines").GetComponent<ParticleSystem>();
            controller.windAudio = car.transform.Find("Audio/Wind").GetComponent<AudioSource>();
            controller.probeFrontLeft = car.transform.Find("Suspension/ProbeFrontLeft");
            controller.probeFrontRight = car.transform.Find("Suspension/ProbeFrontRight");
            controller.probeRearLeft = car.transform.Find("Suspension/ProbeRearLeft");
            controller.probeRearRight = car.transform.Find("Suspension/ProbeRearRight");
            controller.wheelFrontLeft = car.transform.Find("Wheels/FrontLeft");
            controller.wheelFrontRight = car.transform.Find("Wheels/FrontRight");
            controller.wheelRearLeft = car.transform.Find("Wheels/RearLeft");
            controller.wheelRearRight = car.transform.Find("Wheels/RearRight");
            controller.tireFrontLeft = controller.wheelFrontLeft.Find("TireSpin");
            controller.tireFrontRight = controller.wheelFrontRight.Find("TireSpin");
            controller.tireRearLeft = controller.wheelRearLeft.Find("TireSpin");
            controller.tireRearRight = controller.wheelRearRight.Find("TireSpin");
            controller.groundMask = 1 << LayerMask.NameToLayer(GroundLayerName);
            controller.maximumSpeed = 30f;
            controller.reverseMaximumSpeed = 8f;
            controller.engineForce = 9000f;
            controller.rollingResistance = 0.06f;
            controller.serviceBrakeDeceleration = 12f;
            controller.driftLateralGrip = 0.9f;
            controller.driftSteeringMultiplier = 1.35f;
            controller.driftTransitionSpeed = 9f;
            controller.driftYawMultiplier = 0.6f;
            controller.driftEntryKick = 0f;
            controller.driftSpeedScrub = 0.20f;
            controller.windMaxVolume = 0.15f;
            controller.speedLinesActivationSpeed = 21f;

            driverSeat.controller = controller;

            UdonSharpEditorUtility.CopyProxyToUdon(controller);
            UdonSharpEditorUtility.CopyProxyToUdon(driverSeat);

            PrefabUtility.SaveAsPrefabAsset(car, PrefabPath);
            UnityEngine.Object.DestroyImmediate(car);
        }
        finally
        {
            if (prefabScene.IsValid() && prefabScene.isLoaded)
            {
                EditorSceneManager.CloseScene(prefabScene, true);
            }

            if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
            {
                EditorSceneManager.SetActiveScene(previousActiveScene);
            }
        }
    }

    private static GameObject CreateCarHierarchy()
    {
        int carLayer = LayerMask.NameToLayer(CarLayerName);
        int groundLayer = LayerMask.NameToLayer(GroundLayerName);

        GameObject car = new GameObject("Coche");
        car.layer = carLayer;

        Rigidbody body = car.AddComponent<Rigidbody>();
        body.mass = 900f;
        body.drag = 0.025f;
        body.angularDrag = 0.35f;
        body.centerOfMass = new Vector3(0f, -0.35f, 0f);
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.maxAngularVelocity = 4.5f;
        body.isKinematic = true;

        BoxCollider chassisCollider = car.AddComponent<BoxCollider>();
        chassisCollider.center = new Vector3(0f, 0.04f, -0.04f);
        chassisCollider.size = new Vector3(1.55f, 0.44f, 2.55f);
        chassisCollider.sharedMaterial = AssetDatabase.LoadAssetAtPath<PhysicMaterial>("Assets/Coche/Materials/Coche_Suelo.physicMaterial");

        VRCObjectSync objectSync = car.AddComponent<VRCObjectSync>();
        objectSync.ForceKinematicOnRemote = true;
        objectSync.AllowCollisionOwnershipTransfer = false;

        GameObject visualRoot = new GameObject("BodyVisual");
        visualRoot.layer = carLayer;
        visualRoot.transform.SetParent(car.transform, false);

        CreateVisualPrimitive("Chasis", PrimitiveType.Cube, visualRoot.transform, new Vector3(0f, 0.08f, -0.02f), Vector3.zero, new Vector3(1.55f, 0.38f, 2.5f), bodyMaterial, carLayer);
        CreateVisualPrimitive("Morro", PrimitiveType.Cube, visualRoot.transform, new Vector3(0f, 0.12f, 1.15f), Vector3.zero, new Vector3(1.38f, 0.28f, 0.62f), bodyMaterial, carLayer);
        CreateVisualPrimitive("Parachoques delantero", PrimitiveType.Cube, visualRoot.transform, new Vector3(0f, -0.02f, 1.52f), Vector3.zero, new Vector3(1.82f, 0.13f, 0.16f), trimMaterial, carLayer);
        CreateVisualPrimitive("Parachoques trasero", PrimitiveType.Cube, visualRoot.transform, new Vector3(0f, -0.02f, -1.35f), Vector3.zero, new Vector3(1.75f, 0.14f, 0.16f), trimMaterial, carLayer);
        CreateVisualPrimitive("Salpicadero", PrimitiveType.Cube, visualRoot.transform, new Vector3(0f, 0.34f, 0.48f), Vector3.zero, new Vector3(1.25f, 0.12f, 0.16f), trimMaterial, carLayer);
        CreateVisualPrimitive("Asiento central", PrimitiveType.Cube, visualRoot.transform, new Vector3(0f, 0.28f, -0.18f), new Vector3(-8f, 0f, 0f), new Vector3(0.58f, 0.48f, 0.62f), seatMaterial, carLayer);

        CreateBeam("Barra lateral izquierda", visualRoot.transform, new Vector3(-0.67f, 0.22f, -0.8f), new Vector3(-0.67f, 1.0f, -0.38f), 0.09f, trimMaterial, carLayer);
        CreateBeam("Barra lateral derecha", visualRoot.transform, new Vector3(0.67f, 0.22f, -0.8f), new Vector3(0.67f, 1.0f, -0.38f), 0.09f, trimMaterial, carLayer);
        CreateBeam("Arco antivuelco superior", visualRoot.transform, new Vector3(-0.67f, 1.0f, -0.38f), new Vector3(0.67f, 1.0f, -0.38f), 0.09f, trimMaterial, carLayer);
        CreateBeam("Barra frontal izquierda", visualRoot.transform, new Vector3(-0.67f, 0.22f, 0.62f), new Vector3(-0.67f, 0.92f, 0.42f), 0.075f, trimMaterial, carLayer);
        CreateBeam("Barra frontal derecha", visualRoot.transform, new Vector3(0.67f, 0.22f, 0.62f), new Vector3(0.67f, 0.92f, 0.42f), 0.075f, trimMaterial, carLayer);
        CreateBeam("Barra parabrisas", visualRoot.transform, new Vector3(-0.67f, 0.92f, 0.42f), new Vector3(0.67f, 0.92f, 0.42f), 0.075f, trimMaterial, carLayer);

        CreateWheelRig(car, "FrontLeft", new Vector3(-0.78f, -0.06f, 1.05f), tireMaterial, carLayer);
        CreateWheelRig(car, "FrontRight", new Vector3(0.78f, -0.06f, 1.05f), tireMaterial, carLayer);
        CreateWheelRig(car, "RearLeft", new Vector3(-0.78f, -0.06f, -1.05f), tireMaterial, carLayer);
        CreateWheelRig(car, "RearRight", new Vector3(0.78f, -0.06f, -1.05f), tireMaterial, carLayer);

        GameObject suspension = new GameObject("Suspension");
        suspension.layer = carLayer;
        suspension.transform.SetParent(car.transform, false);
        CreateProbe(suspension.transform, "ProbeFrontLeft", new Vector3(-0.78f, -0.06f, 1.05f), carLayer);
        CreateProbe(suspension.transform, "ProbeFrontRight", new Vector3(0.78f, -0.06f, 1.05f), carLayer);
        CreateProbe(suspension.transform, "ProbeRearLeft", new Vector3(-0.78f, -0.06f, -1.05f), carLayer);
        CreateProbe(suspension.transform, "ProbeRearRight", new Vector3(0.78f, -0.06f, -1.05f), carLayer);

        GameObject seats = new GameObject("Seats");
        seats.layer = carLayer;
        seats.transform.SetParent(car.transform, false);
        CarSeat driverSeat = CreateSeat(seats.transform, "Central", new Vector3(0f, 0.02f, 0.08f), carLayer);


        GameObject effectsRoot = new GameObject("Effects");
        effectsRoot.layer = carLayer;
        effectsRoot.transform.SetParent(car.transform, false);
        CreateSmokeSystem(effectsRoot.transform, "RearLeftSmoke", new Vector3(-0.78f, -0.3f, -1.05f), carLayer);
        CreateSmokeSystem(effectsRoot.transform, "RearRightSmoke", new Vector3(0.78f, -0.3f, -1.05f), carLayer);
        CreateSpeedLines(effectsRoot.transform, "SpeedLines", new Vector3(0f, 0.30f, 0.9f), carLayer);

        GameObject audioRoot = new GameObject("Audio");
        audioRoot.layer = carLayer;
        audioRoot.transform.SetParent(car.transform, false);

        GameObject windObject = new GameObject("Wind");
        windObject.layer = carLayer;
        windObject.transform.SetParent(audioRoot.transform, false);
        windObject.transform.localPosition = new Vector3(0f, 1.2f, -2f);
        AudioSource windAudio = windObject.AddComponent<AudioSource>();
        windAudio.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Coche/Audio/Viento.wav");
        windAudio.loop = true;
        windAudio.playOnAwake = false;
        windAudio.spatialBlend = 1f;
        windAudio.rolloffMode = AudioRolloffMode.Logarithmic;
        windAudio.minDistance = 1.5f;
        windAudio.maxDistance = 30f;
        windAudio.dopplerLevel = 0f;
        ArcadeCarController controller = car.AddUdonSharpComponent<ArcadeCarController>();
        controller.body = body;
        controller.objectSync = objectSync;
        controller.visualRoot = visualRoot.transform;
        controller.groundMask = 1 << groundLayer;
        controller.maximumSpeed = 30f;
        controller.reverseMaximumSpeed = 8f;
        controller.engineForce = 9000f;
        controller.rollingResistance = 0.06f;
        controller.serviceBrakeDeceleration = 12f;
        controller.driftLateralGrip = 0.9f;
        controller.driftSteeringMultiplier = 1.35f;
        controller.driftTransitionSpeed = 9f;
        controller.driftYawMultiplier = 0.6f;
        controller.driftEntryKick = 0f;
        controller.driftSpeedScrub = 0.20f;
        controller.windMaxVolume = 0.15f;
        driverSeat.controller = controller;
        return car;
    }

    private static ParticleSystem CreateSmokeSystem(Transform parent, string name, Vector3 localPosition, int layer)
    {
        GameObject smokeObject = new GameObject(name);
        smokeObject.layer = layer;
        smokeObject.transform.SetParent(parent, false);
        smokeObject.transform.localPosition = localPosition;

        ParticleSystem smoke = smokeObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = smoke.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.34f, 0.34f, 0.34f, 0.62f), new Color(0.52f, 0.52f, 0.52f, 0.4f));
        main.gravityModifier = -0.08f;
        main.maxParticles = 24;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = smoke.emission;
        emission.enabled = true;
        emission.rateOverTime = 12f;

        ParticleSystem.ShapeModule shape = smoke.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.12f;
        shape.randomDirectionAmount = 0.3f;

        ParticleSystemRenderer particleRenderer = smoke.GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        particleRenderer.sortingFudge = 1f;
        return smoke;
    }

    private static void CreateSpeedLines(Transform parent, string name, Vector3 localPosition, int layer)
    {
        GameObject linesObject = new GameObject(name);
        linesObject.layer = layer;
        linesObject.transform.SetParent(parent, false);
        linesObject.transform.localPosition = localPosition;

        ParticleSystem lines = linesObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = lines.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(11f, 17f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.020f, 0.045f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.55f), new Color(1f, 1f, 1f, 0.30f));
        main.gravityModifier = 0f;
        main.maxParticles = 28;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = lines.emission;
        emission.rateOverTime = 16f;

        ParticleSystem.ShapeModule shape = lines.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        shape.radius = 1.1f;
        shape.rotation = new Vector3(180f, 0f, 0f);

        ParticleSystemRenderer renderer = lines.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.1f;
        renderer.lengthScale = 6f;
        renderer.sortingFudge = 1f;
    }

    private static void EnsureWindClip()
    {
        const string folder = "Assets/Coche/Audio";
        Directory.CreateDirectory(folder);
        string path = folder + "/Viento.wav";
        if (File.Exists(path))
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return;
        }

        const int sampleRate = 44100;
        const int sampleCount = sampleRate * 2;
        byte[] sampleBytes;
        using (MemoryStream stream = new MemoryStream(sampleCount * 2))
        using (BinaryWriter writer = new BinaryWriter(stream))
        {
            System.Random random = new System.Random(4242);
            float lowPassed = 0f;
            float valuePeak = 0f;
            float[] samples = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float white = ((float)random.NextDouble() * 2f - 1f);
                lowPassed = Mathf.Lerp(lowPassed, white, 0.018f);
                float gust = 0.65f + Mathf.Sin(2f * Mathf.PI * 0.33f * i / sampleRate) * 0.15f;
                float sample = lowPassed * gust;
                samples[i] = sample;
                valuePeak = Mathf.Max(valuePeak, Mathf.Abs(sample));
            }

            float normalization = valuePeak > 0.001f ? 0.6f / valuePeak : 1f;
            for (int i = 0; i < sampleCount; i++)
            {
                writer.Write((short)Mathf.Clamp(samples[i] * normalization * 32767f, -32767f, 32767f));
            }
            sampleBytes = stream.ToArray();
        }

        using (FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (BinaryWriter writer = new BinaryWriter(stream))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + sampleBytes.Length);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(sampleBytes.Length);
            writer.Write(sampleBytes);
        }

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }

    private static void CreateWheelRig(GameObject car, string wheelName, Vector3 probePosition, Material material, int layer)
    {
        Transform wheels = car.transform.Find("Wheels");
        if (wheels == null)
        {
            GameObject wheelsObject = new GameObject("Wheels");
            wheelsObject.layer = layer;
            wheelsObject.transform.SetParent(car.transform, false);
            wheels = wheelsObject.transform;
        }

        bool left = wheelName.EndsWith("Left", StringComparison.Ordinal);
        bool front = wheelName.StartsWith("Front", StringComparison.Ordinal);
        float x = left ? -0.78f : 0.78f;
        float z = front ? 1.05f : -1.05f;
        GameObject pivot = new GameObject(wheelName);
        pivot.layer = layer;
        pivot.transform.SetParent(wheels, false);
        pivot.transform.localPosition = new Vector3(x, probePosition.y - 0.42f, z);

        GameObject tireSpin = new GameObject("TireSpin");
        tireSpin.layer = layer;
        tireSpin.transform.SetParent(pivot.transform, false);

        GameObject tire = CreateVisualPrimitive("Rueda", PrimitiveType.Cylinder, tireSpin.transform, Vector3.zero, new Vector3(0f, 0f, 90f), new Vector3(0.72f, 0.32f, 0.72f), material, layer);
        tire.name = "Rueda";
    }

    private static void CreateProbe(Transform parent, string name, Vector3 position, int layer)
    {
        GameObject probe = new GameObject(name);
        probe.layer = layer;
        probe.transform.SetParent(parent, false);
        probe.transform.localPosition = position;
    }

    private static CarSeat CreateSeat(Transform parent, string name, Vector3 position, int layer)
    {
        GameObject seatObject = new GameObject(name);
        seatObject.layer = layer;
        seatObject.transform.SetParent(parent, false);
        seatObject.transform.localPosition = position;

        BoxCollider stationCollider = seatObject.AddComponent<BoxCollider>();
        stationCollider.isTrigger = true;
        stationCollider.center = new Vector3(0f, 0.64f, 0f);
        stationCollider.size = new Vector3(0.74f, 1.25f, 1.05f);

        VRC.SDK3.Components.VRCStation station = seatObject.AddComponent<VRC.SDK3.Components.VRCStation>();
        station.PlayerMobility = VRC.SDKBase.VRCStation.Mobility.ImmobilizeForVehicle;
        station.canUseStationFromStation = false;
        station.disableStationExit = true;
        station.seated = true;

        Transform enterPoint = CreateChildTransform(seatObject.transform, "StationEnter", new Vector3(0f, -0.52f, 0.02f));
        Transform exitPoint = CreateChildTransform(seatObject.transform, "StationExit", new Vector3(-1.25f, 0.08f, 0.12f));
        station.stationEnterPlayerLocation = enterPoint;
        station.stationExitPlayerLocation = exitPoint;

        Color handleColor = new Color(0.25f, 0.95f, 0.28f);
        GameObject handle = CreateVisualPrimitive("Manilla interactuable", PrimitiveType.Cube, seatObject.transform, new Vector3(-0.92f, 0.2f, 0.05f), Vector3.zero, new Vector3(0.12f, 0.4f, 0.12f), GetOrCreateMaterial("Assets/Coche/Materials/Coche_Manilla_Conductor.mat", handleColor), layer);
        handle.GetComponent<MeshRenderer>().enabled = false;

        CarSeat seat = seatObject.AddUdonSharpComponent<CarSeat>();
        seat.station = station;
        return seat;
    }

    private static Transform CreateChildTransform(Transform parent, string name, Vector3 localPosition)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(parent, false);
        child.transform.localPosition = localPosition;
        return child.transform;
    }

    private static GameObject CreateVisualPrimitive(string name, PrimitiveType type, Transform parent, Vector3 localPosition, Vector3 localEuler, Vector3 localScale, Material material, int layer)
    {
        GameObject primitive = GameObject.CreatePrimitive(type);
        primitive.name = name;
        primitive.layer = layer;
        primitive.transform.SetParent(parent, false);
        primitive.transform.localPosition = localPosition;
        primitive.transform.localRotation = Quaternion.Euler(localEuler);
        primitive.transform.localScale = localScale;
        Collider collider = primitive.GetComponent<Collider>();
        if (collider != null)
        {
            UnityEngine.Object.DestroyImmediate(collider);
        }

        Renderer renderer = primitive.GetComponent<Renderer>();
        if (renderer != null && material != null)
        {
            renderer.sharedMaterial = material;
        }

        return primitive;
    }

    private static GameObject CreateBeam(string name, Transform parent, Vector3 start, Vector3 end, float thickness, Material material, int layer)
    {
        Vector3 direction = end - start;
        GameObject beam = CreateVisualPrimitive(name, PrimitiveType.Cube, parent, (start + end) * 0.5f, Vector3.zero, new Vector3(thickness, direction.magnitude, thickness), material, layer);
        beam.transform.localRotation = Quaternion.FromToRotation(Vector3.up, direction.normalized);
        return beam;
    }

    private static void BuildTestScene()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScenePath) != null)
        {
            Scene existingScene = SceneManager.GetSceneByPath(TestScenePath);
            if (existingScene.IsValid() && existingScene.isLoaded)
            {
                EditorSceneManager.CloseScene(existingScene, true);
            }
            AssetDatabase.DeleteAsset(TestScenePath);
        }

        if (!AssetDatabase.CopyAsset(DefaultScenePath, TestScenePath))
        {
            throw new InvalidOperationException("No se pudo copiar la escena base de VRChat.");
        }

        Scene testScene = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);
        EditorSceneManager.SetActiveScene(testScene);
        int environmentLayer = LayerMask.NameToLayer(GroundLayerName);

        GameObject starterFloor = GameObject.Find("Floor");
        if (starterFloor != null)
        {
            Renderer starterFloorRenderer = starterFloor.GetComponent<Renderer>();
            if (starterFloorRenderer != null)
            {
                starterFloorRenderer.enabled = false;
            }
        }

        CreateEnvironmentBox("Suelo de pruebas", new Vector3(0f, -0.5f, 0f), new Vector3(130f, 1f, 130f), Vector3.zero, groundMaterial, environmentLayer, true);
        CreateEnvironmentBox("Rampa principal", new Vector3(0f, 1f, 18f), new Vector3(8f, 0.5f, 12f), new Vector3(-7f, 0f, 0f), rampMaterial, environmentLayer, true);
        CreateEnvironmentBox("Cuesta lateral", new Vector3(17f, 0.9f, 17f), new Vector3(12f, 0.5f, 12f), new Vector3(0f, 0f, 7f), rampMaterial, environmentLayer, true);

        CreateSlalom(environmentLayer);
        CreateBoundaries(environmentLayer);

        GameObject spawn = new GameObject("Player Spawn - coche");
        spawn.layer = environmentLayer;
        spawn.transform.position = new Vector3(0f, 0.1f, -9f);
        spawn.transform.rotation = Quaternion.identity;

        GameObject carPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (carPrefab == null)
        {
            throw new InvalidOperationException("No se pudo cargar el prefab generado del coche.");
        }

        GameObject car = PrefabUtility.InstantiatePrefab(carPrefab, testScene) as GameObject;
        if (car == null)
        {
            throw new InvalidOperationException("No se pudo colocar el prefab del coche en la escena de pruebas.");
        }
        car.name = "Coche - pruebas";
        car.transform.position = new Vector3(0f, 0.82f, 0f);
        car.transform.rotation = Quaternion.identity;

        VRCSceneDescriptor descriptor = UnityEngine.Object.FindObjectOfType<VRCSceneDescriptor>();
        if (descriptor == null)
        {
            throw new InvalidOperationException("La escena base no contiene un VRCSceneDescriptor.");
        }
        descriptor.spawns = new[] { spawn.transform };
        descriptor.spawnRadius = 0.3f;
        descriptor.spawnOrientation = VRC_SceneDescriptor.SpawnOrientation.AlignPlayerWithSpawnPoint;
        descriptor.RespawnHeightY = -30f;
        EditorUtility.SetDirty(descriptor);

        EditorSceneManager.MarkSceneDirty(testScene);
        EditorSceneManager.SaveScene(testScene);
        AddSceneToBuildSettings(TestScenePath);
    }

    private static void CreateSlalom(int layer)
    {
        float[] zPositions = { 7f, 12f, 17f, 22f, 27f, 32f };
        for (int i = 0; i < zPositions.Length; i++)
        {
            float x = (i % 2 == 0) ? -16f : -11f;
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            marker.name = "Slalom - cono " + (i + 1);
            marker.layer = layer;
            marker.transform.position = new Vector3(x, 0.55f, zPositions[i]);
            marker.transform.localScale = new Vector3(0.8f, 0.55f, 0.8f);
            marker.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            marker.GetComponent<Collider>().sharedMaterial = AssetDatabase.LoadAssetAtPath<PhysicMaterial>("Assets/Coche/Materials/Coche_Suelo.physicMaterial");
        }

        CreateEnvironmentBox("LÃ­mite slalom izquierdo", new Vector3(-21f, 1f, 20f), new Vector3(0.5f, 2f, 34f), Vector3.zero, trimMaterial, layer, true);
        CreateEnvironmentBox("LÃ­mite slalom derecho", new Vector3(-6f, 1f, 20f), new Vector3(0.5f, 2f, 34f), Vector3.zero, trimMaterial, layer, true);
    }

    private static void CreateBoundaries(int layer)
    {
        CreateEnvironmentBox("Muro norte", new Vector3(0f, 1.5f, 61f), new Vector3(124f, 3f, 1f), Vector3.zero, trimMaterial, layer, true);
        CreateEnvironmentBox("Muro sur", new Vector3(0f, 1.5f, -61f), new Vector3(124f, 3f, 1f), Vector3.zero, trimMaterial, layer, true);
        CreateEnvironmentBox("Muro este", new Vector3(61f, 1.5f, 0f), new Vector3(1f, 3f, 124f), Vector3.zero, trimMaterial, layer, true);
        CreateEnvironmentBox("Muro oeste", new Vector3(-61f, 1.5f, 0f), new Vector3(1f, 3f, 124f), Vector3.zero, trimMaterial, layer, true);
    }

    private static GameObject CreateEnvironmentBox(string name, Vector3 position, Vector3 scale, Vector3 euler, Material material, int layer, bool addCollider)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.layer = layer;
        box.transform.position = position;
        box.transform.rotation = Quaternion.Euler(euler);
        box.transform.localScale = scale;

        Renderer renderer = box.GetComponent<Renderer>();
        if (renderer != null && material != null)
        {
            renderer.sharedMaterial = material;
        }

        Collider collider = box.GetComponent<Collider>();
        if (collider != null && !addCollider)
        {
            UnityEngine.Object.DestroyImmediate(collider);
        }
        else if (collider != null)
        {
            collider.sharedMaterial = AssetDatabase.LoadAssetAtPath<PhysicMaterial>("Assets/Coche/Materials/Coche_Suelo.physicMaterial");
        }

        return box;
    }

    private static void AddSceneToBuildSettings(string scenePath)
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].path == scenePath)
            {
                scenes[i] = new EditorBuildSettingsScene(scenePath, true);
                EditorBuildSettings.scenes = scenes.ToArray();
                return;
            }
        }

        scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
