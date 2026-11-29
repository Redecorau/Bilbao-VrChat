using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDK3.Components;
using VRC.SDKBase;

public static class MapaSetupWizard
{
    private const string MapScenePath = "Assets/Mapa/Scenes/MapaBilbao.unity";
    private const string MapModelPath = "Assets/Mapa/Models/MapaBilbao/MapaBilbao_0.fbx";
    private const string BaseScenePath = "Assets/Scenes/VRCDefaultWorldScene.unity";

    [MenuItem("Bilbao/Mapa/Reconstruir mapa Bilbao")]
    public static void RebuildMapScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        try
        {
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MapModelPath);
            if (modelAsset == null)
            {
                throw new InvalidOperationException("No se encontró el modelo: " + MapModelPath);
            }

            ConfigureModelImporter();

            Scene baseScene = EditorSceneManager.OpenScene(BaseScenePath, OpenSceneMode.Single);
            VRCSceneDescriptor descriptor = UnityEngine.Object.FindObjectOfType<VRCSceneDescriptor>();
            if (descriptor == null)
            {
                throw new InvalidOperationException("La escena base no contiene VRCSceneDescriptor.");
            }

            Scene mapScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            mapScene.name = "MapaBilbao";

            GameObject mapRoot = new GameObject("Mapa Bilbao");
            mapRoot.isStatic = true;

            GameObject mapInstance = UnityEngine.Object.Instantiate(modelAsset, mapRoot.transform);
            mapInstance.name = "MapaBilbao_0";

            Light sun = new GameObject("Directional Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.88f, 1f);
            sun.intensity = 2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.position = Vector3.zero;
            sun.transform.rotation = Quaternion.Euler(40f, 328.5f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.212f, 0.227f, 0.259f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.114f, 0.125f, 0.133f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.047f, 0.043f, 0.035f, 1f);
            RenderSettings.ambientIntensity = 1.2f;
            RenderSettings.fog = false;

            EnsureEnvironmentLayer(mapRoot);
            AddMeshColliders(mapRoot);

            Transform mapSpawn = CreateSpawn(mapRoot.transform);

            GameObject carPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Coche/Prefabs/Coche.prefab");
            if (carPrefab != null)
            {
                GameObject car = PrefabUtility.InstantiatePrefab(carPrefab, mapScene) as GameObject;
                if (car != null)
                {
                    car.name = "Coche - en punto de salida";
                    car.transform.position = mapSpawn.position + Vector3.up * 1.5f;
                    car.transform.rotation = mapSpawn.rotation;
                }
            }
            else
            {
                Debug.LogWarning("No se encontró Assets/Coche/Prefabs/Coche.prefab; se generará el mapa sin coche.");
            }

            VRCSceneDescriptor mapDescriptor = mapRoot.AddComponent<VRCSceneDescriptor>();
            mapDescriptor.spawns = new[] { mapSpawn };
            mapDescriptor.spawnRadius = 0.3f;
            mapDescriptor.spawnOrientation = VRC_SceneDescriptor.SpawnOrientation.AlignPlayerWithSpawnPoint;
            mapDescriptor.RespawnHeightY = -150f;

            EditorUtility.SetDirty(mapDescriptor);
            EditorSceneManager.MarkSceneDirty(mapScene);

            EnsureFolder("Assets/Mapa/Scenes");
            EditorSceneManager.SaveScene(mapScene, MapScenePath);
            AddSceneToBuildSettings(MapScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Single);
            EditorUtility.DisplayDialog(
                "Mapa Bilbao creado",
                "Se generó Assets/Mapa/Scenes/MapaBilbao.unity y quedó abierta. El mapa conserva el Punto de salida del proyecto original.",
                "Perfecto");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog("No se pudo generar el mapa", exception.Message, "Cerrar");
        }
    }

    [MenuItem("Bilbao/Mapa/Seleccionar FBX del mapa")]
    public static void SelectMapModel()
    {
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(MapModelPath);
        EditorGUIUtility.PingObject(Selection.activeObject);
    }

    private static void ConfigureModelImporter()
    {
        ModelImporter importer = AssetImporter.GetAtPath(MapModelPath) as ModelImporter;
        if (importer == null)
        {
            throw new InvalidOperationException("Unity no reconoce el FBX como ModelImporter.");
        }

        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        importer.materialName = ModelImporterMaterialName.BasedOnMaterialName;
        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        importer.isReadable = false;
        importer.generateSecondaryUV = false;
        importer.addCollider = false;
        importer.SaveAndReimport();
    }

    private static void EnsureEnvironmentLayer(GameObject root)
    {
        int environmentLayer = LayerMask.NameToLayer("Environment");
        if (environmentLayer < 0)
        {
            Debug.LogWarning("La capa Environment no existe. Conserva Mapa Bilbao en Default.");
            return;
        }

        root.layer = environmentLayer;
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = environmentLayer;
        }
    }

    private static void AddMeshColliders(GameObject root)
    {
        foreach (MeshFilter meshFilter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            MeshRenderer renderer = meshFilter.GetComponent<MeshRenderer>();
            if (renderer == null)
            {
                continue;
            }

            MeshCollider collider = meshFilter.GetComponent<MeshCollider>();
            if (collider == null)
            {
                collider = meshFilter.gameObject.AddComponent<MeshCollider>();
            }
            collider.sharedMesh = meshFilter.sharedMesh;
            collider.convex = false;
            collider.cookingOptions = MeshColliderCookingOptions.CookForFasterSimulation |
                                      MeshColliderCookingOptions.EnableMeshCleaning |
                                      MeshColliderCookingOptions.WeldColocatedVertices;
        }
    }

    private static Transform CreateSpawn(Transform parent)
    {
        GameObject spawn = new GameObject("Punto de salida - VRChat");
        spawn.transform.SetParent(parent, false);
        spawn.transform.position = new Vector3(-982.94f, -86.71f, 270.33f);
        spawn.transform.rotation = Quaternion.Euler(0f, 110.7f, 0f);
        return spawn.transform;
    }

    private static void EnsureFolder(string folderPath)
    {
        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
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
