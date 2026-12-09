
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;

public class GeneradorMonedasBilbao : EditorWindow
{
    public GameObject prefabMoneda;
    public Transform calles;
    public GameObject coche;
    public ExploracionBilbao exploracion;
    public AudioSource audioMonedas;
    public AudioClip sonidoRecoger;

    public int cantidadMonedas = 1500;
    public float alturaMoneda = 1f;
    public float separacionMinima = 10f;

    [MenuItem("Bilbao/Generar monedas")]
    public static void Abrir()
    {
        GetWindow<GeneradorMonedasBilbao>("Monedas Bilbao");
    }

    private void OnGUI()
    {
        GUILayout.Label("Generador de monedas de Bilbao",
            EditorStyles.boldLabel);

        prefabMoneda = (GameObject)EditorGUILayout.ObjectField(
            "Prefab de moneda", prefabMoneda, typeof(GameObject), false);

        calles = (Transform)EditorGUILayout.ObjectField(
            "Calles (MapaBilbao_0)", calles, typeof(Transform), true);

        coche = (GameObject)EditorGUILayout.ObjectField(
            "Coche", coche, typeof(GameObject), true);

        exploracion = (ExploracionBilbao)EditorGUILayout.ObjectField(
            "ExploracionBilbao", exploracion, typeof(ExploracionBilbao), true);

        audioMonedas = (AudioSource)EditorGUILayout.ObjectField(
            "Audio monedas", audioMonedas, typeof(AudioSource), true);

        sonidoRecoger = (AudioClip)EditorGUILayout.ObjectField(
            "Sonido recoger", sonidoRecoger, typeof(AudioClip), false);

        cantidadMonedas = EditorGUILayout.IntField("Cantidad", cantidadMonedas);
        alturaMoneda = EditorGUILayout.FloatField("Altura sobre calle", alturaMoneda);
        separacionMinima = EditorGUILayout.FloatField("Separacion minima", separacionMinima);

        if (GUILayout.Button("GENERAR MONEDAS"))
            Generar();
    }

    private void Generar()
    {
        if (prefabMoneda == null || calles == null ||
            coche == null || exploracion == null)
        {
            Debug.LogError("Faltan referencias por asignar.");
            return;
        }

        List<Collider> superficies = new List<Collider>();

        foreach (MeshCollider mc in calles.GetComponentsInChildren<MeshCollider>())
        {
            if (mc != null && mc.enabled && mc.sharedMesh != null)
                superficies.Add(mc);
        }

        if (superficies.Count == 0)
        {
            Debug.LogError("No se encontraron Mesh Colliders en las calles.");
            return;
        }

        GameObject grupo = new GameObject("MonedasGeneradas");
        Undo.RegisterCreatedObjectUndo(grupo, "Crear monedas");
        grupo.transform.SetParent(calles.parent, false);

        List<Vector3> posiciones = new List<Vector3>();
        Bounds limites = superficies[0].bounds;

        foreach (Collider col in superficies)
            limites.Encapsulate(col.bounds);

        int generadas = 0;
        int intentos = 0;
        int maxIntentos = cantidadMonedas * 200;

        while (generadas < cantidadMonedas && intentos < maxIntentos)
        {
            intentos++;

            Vector3 origen = new Vector3(
                Random.Range(limites.min.x, limites.max.x),
                limites.max.y + 100f,
                Random.Range(limites.min.z, limites.max.z)
            );

            RaycastHit impacto;
            if (!Physics.Raycast(origen, Vector3.down, out impacto, 300f))
                continue;

            bool esCalle = false;

            foreach (Collider superficie in superficies)
            {
                if (impacto.collider == superficie)
                {
                    esCalle = true;
                    break;
                }
            }

            if (!esCalle)
                continue;

            bool muyCerca = false;

            foreach (Vector3 posicion in posiciones)
            {
                if (Vector3.Distance(posicion, impacto.point) < separacionMinima)
                {
                    muyCerca = true;
                    break;
                }
            }

            if (muyCerca)
                continue;

            GameObject moneda = (GameObject)PrefabUtility.InstantiatePrefab(prefabMoneda);

            Undo.RegisterCreatedObjectUndo(moneda, "Crear moneda");
            moneda.transform.SetParent(grupo.transform, true);
            moneda.transform.position = impacto.point + Vector3.up * alturaMoneda;

            MonedaExploracion script = moneda.GetComponent<MonedaExploracion>();

            if (script != null)
            {
                script.coche = coche;
                script.exploracion = exploracion;
                script.audioMonedas = audioMonedas;
                script.sonidoRecoger = sonidoRecoger;
            }

            moneda.SetActive(false);
            posiciones.Add(impacto.point);
            generadas++;
        }

        exploracion.monedas = grupo.GetComponentsInChildren<MonedaExploracion>(true);

        EditorSceneManager.MarkSceneDirty(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene());

        Debug.Log("Monedas generadas: " + generadas + " de " + cantidadMonedas);
    }
}
