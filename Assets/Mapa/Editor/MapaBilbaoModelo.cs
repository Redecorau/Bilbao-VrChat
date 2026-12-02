// Al importar el FBX del mapa (Assets/Mapa/Models/MapaBilbao/*.fbx) esconde el suelo original de CityEngine
// (mallas con "TerrainMaterial" en el nombre o en el material), porque el Terrain de Unity lo sustituye.
// Es lo mismo que hace el proyecto de Unity 6 (BilbaoModelPostprocessor). Sin esto ese suelo, con la foto
// de satelite, asoma por encima de las calles y tapa la ria. La malla se queda (solo se apaga el dibujo).
using UnityEditor;
using UnityEngine;

public class MapaBilbaoModelo : AssetPostprocessor
{
    // Subir este numero vuelve a importar el FBX cuando cambie este script.
    public override uint GetVersion() { return 1; }

    static bool EsSuelo(string nombre)
    {
        return nombre != null && nombre.Contains("TerrainMaterial");
    }

    void OnPostprocessModel(GameObject raiz)
    {
        if (!assetPath.StartsWith("Assets/Mapa/Models/MapaBilbao/") || !assetPath.EndsWith(".fbx")) return;

        int escondidos = 0;
        foreach (Renderer r in raiz.GetComponentsInChildren<Renderer>(true))
        {
            if (r.transform == raiz.transform) continue;
            bool suelo = EsSuelo(r.gameObject.name);
            if (!suelo)
                foreach (Material m in r.sharedMaterials)
                    if (m != null && EsSuelo(m.name)) { suelo = true; break; }
            if (suelo)
            {
                r.enabled = false;
                escondidos++;
            }
        }
        Debug.Log("[MapaBilbaoModelo] " + assetPath + ": suelo original de CityEngine escondido (" + escondidos + " mallas)");
    }
}
