// Fotos de comprobacion de la escena principal (solo lee, no guarda nada). Batch:
//   FOTOS_LISTA=<json de NoloSeNiyo/_RepasoCalles> FOTOS_SALIDA=<carpeta> -executeMethod FotosMapa.Sacar
// La lista tiene el mismo formato que las de NoloSeNiyo (Assets/Editor/RepasoCalles.cs): asi se comparan las mismas
// vistas en los dos proyectos.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FotosMapa
{
    [Serializable] class Candidato { public int id; public float x, y, z, ancho, rumbo, inclinacion; public string vista; }
    [Serializable] class Lista { public Candidato[] candidatos; }

    public static void Sacar()
    {
        var lista = JsonUtility.FromJson<Lista>(File.ReadAllText(Environment.GetEnvironmentVariable("FOTOS_LISTA")));
        string dir = Environment.GetEnvironmentVariable("FOTOS_SALIDA");
        Directory.CreateDirectory(dir);
        EditorSceneManager.OpenScene("Assets/Scenes/Bilbao.unity", OpenSceneMode.Single);
        foreach (Terrain t in UnityEngine.Object.FindObjectsOfType<Terrain>()) t.heightmapPixelError = 1f;
        foreach (Candidato c in lista.candidatos)
        {
            Vector3 centro = new Vector3(c.x, c.y, c.z);
            float ancho = Mathf.Max(c.ancho, 30f);
            Quaternion giro = Quaternion.Euler(c.inclinacion > 0f ? c.inclinacion : 55f, c.rumbo, 0f);
            float dist = ancho * 0.5f / Mathf.Tan(30f * Mathf.Deg2Rad) * 1.05f;
            Foto(Path.Combine(dir, c.id.ToString("000") + ".jpg"), centro - giro * Vector3.forward * dist, giro, 960, 540);
        }
        Debug.Log("[FotosMapa] fotos hechas: " + lista.candidatos.Length);
    }

    static void Foto(string ruta, Vector3 pos, Quaternion rot, int w, int h)
    {
        var go = new GameObject("CamaraFotos");
        var cam = go.AddComponent<Camera>();
        cam.transform.SetPositionAndRotation(pos, rot);
        cam.fieldOfView = 60f; cam.nearClipPlane = 0.3f; cam.farClipPlane = 3000f;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render(); cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(ruta, tex.EncodeToJPG(88));
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(go);
    }
}
