// Monta la escena principal del mundo (Assets/Scenes/Bilbao.unity) con el mapa que viene del proyecto de
// Unity 6 (NoloSeNiyo) y el coche de Assets/Coche, sin tocar nada de la carpeta del coche.
//
// Antes hay que exportar el mapa en el proyecto de Unity 6 (Tools > Bilbao > Exportar el mapa para VRChat)
// y copiar sus archivos a Assets/Mapa (lo hace Claude; ver Assets/Mapa/LEEME.txt).
// Este script:
//   1. rehace el TerrainData con los datos en crudo del export (Unity 2022 no lee el de Unity 6),
//   2. deja el prefab Assets/Mapa/Prefabs/Mapa Bilbao.prefab listo para VRChat (capa Environment, que es
//      la que pisa el coche; estatico para que pinte rapido; sin scripts que VRChat no admite),
//   3. crea la escena principal: luz y cielo como en Unity 6, el mapa, el coche en la salida de la
//      contrarreloj, el VRCWorld con el punto de aparicion y la contrarreloj (UdonSharp) con su marcador.
// Menu: Bilbao > Mapa > Rehacer escena principal.  En batch: -executeMethod ImportarMapaBilbao.Importar
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UdonSharp;
using UdonSharp.Compiler;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDKBase;

public static class ImportarMapaBilbao
{
    // Donde deja el proyecto de Unity 6 el terreno en crudo y info.json (fuera de Assets)
    const string CarpetaExport = @"C:\Users\aitor\NoloSeNiyo\_ExportVRChat";

    const string PrefabMapa = "Assets/Mapa/Prefabs/Mapa Bilbao.prefab";
    const string CarpetaTerreno = "Assets/Mapa/Bilbao/Terreno";
    const string DatosTerrenoViejo = CarpetaTerreno + "/BilbaoTerrainData.asset";   // de una pieza: 141 MB, ya no se usa
    const string CarpetaTrozos = CarpetaTerreno + "/Trozos";
    // huella del terreno del ultimo export que se puso (si no cambia, ActualizarMapa no toca el terreno)
    const string ArchivoHuella = CarpetaTrozos + "/.export_del_terreno.txt";
    const int Partes = 2;   // el terreno va en 2 x 2 trozos de ~35 MB: GitHub no admite archivos de mas de 100 MB
    const string MaterialTerreno = CarpetaTerreno + "/TerrainBordeSuave.mat";
    const string MaterialMarcador = "Assets/Mapa/Bilbao/Contrarreloj/UIEncima.mat";
    const string ShaderMarcador = "Assets/Mapa/Bilbao/Contrarreloj/UIEncima.shader";
    const string Musica = "Assets/Mapa/Bilbao/Audio/Loopdeloop Galaxy - Super Mario Galaxy Music.mp3";
    const string Turin = "Assets/Mapa/Bilbao/Audio/turin.mp3";
    const string ScriptContrarreloj = "Assets/Mapa/Scripts/Contrarreloj.cs";
    const string ProgramaContrarreloj = "Assets/Mapa/Scripts/Contrarreloj.asset";
    const string EscenaPrincipal = "Assets/Scenes/Bilbao.unity";
    const string PrefabCoche = "Assets/Coche/Prefabs/Coche.prefab";
    const string PrefabVRCWorld = "Packages/com.vrchat.worlds/Samples/UdonExampleScene/Prefabs/VRCWorld.prefab";

    const float AlturaCoche = 0.85f;      // pivote del coche (centro del chasis) sobre el asfalto
    const float AlturaReaparicion = -200f; // el mapa esta entre -120 y -60: por debajo de esto, a la salida

    [Serializable]
    class InfoTerreno
    {
        public Vector3 posicion = Vector3.zero;
        public Vector3 tamano = Vector3.zero;
        public int resAlturas = 0, resPintura = 0, resHuecos = 0, resBase = 0;
        public string[] capas = null;
        public float errorPixel = 5f, distanciaBase = 1000f;
        public int capasPintura = 0, sombras = 1;
    }

    [Serializable]
    class Info
    {
        public Vector3 solRotacion = Vector3.zero;
        public Color solColor = Color.white;
        public float solIntensidad = 1f, solFuerzaSombra = 1f;
        public int solSombras = 2;
        public int ambienteModo = 0;
        public Color ambienteCielo = Color.gray, ambienteHorizonte = Color.gray, ambienteSuelo = Color.gray, ambienteLuz = Color.gray;
        public float ambienteIntensidad = 1f, reflejoIntensidad = 1f;
        public bool niebla = false;
        public Color nieblaColor = Color.gray;
        public int nieblaModo = 3;
        public float nieblaDensidad = 0.01f, nieblaInicio = 0f, nieblaFin = 300f;
        public float camaraLejos = 6000f;
        public int arcosVisibles = 2;
        public float volumenMusica = 0.7f, fundidoAlLlegar = 4f, volumenSonido = 0.8f;
    }

    [MenuItem("Bilbao/Mapa/Rehacer escena principal (mapa de Unity 6 + coche)")]
    public static void Menu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        try
        {
            Hacer();
            EditorSceneManager.OpenScene(EscenaPrincipal, OpenSceneMode.Single);
            EditorUtility.DisplayDialog("Escena principal", "Lista: " + EscenaPrincipal, "OK");
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("No se pudo montar la escena", e.Message, "Cerrar");
        }
    }

    // Para -batchmode -quit -executeMethod ImportarMapaBilbao.Importar
    public static void Importar()
    {
        Hacer();
    }

    // Solo el mapa (despues de copiar un export nuevo con Tools/actualizar_vrchat.py de NoloSeNiyo): rehace los
    // trozos del terreno y deja el prefab listo, SIN tocar la escena (la escena principal ya lleva cosas de los
    // companeros: modo exploracion, monedas...). Batch: -executeMethod ImportarMapaBilbao.ActualizarMapa
    [MenuItem("Bilbao/Mapa/Actualizar solo el mapa (sin tocar la escena)")]
    public static void ActualizarMapaMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        try
        {
            ActualizarMapa();
            EditorUtility.DisplayDialog("Mapa", "Mapa actualizado (la escena no se ha tocado)", "OK");
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("No se pudo actualizar el mapa", e.Message, "Cerrar");
        }
    }

    public static void ActualizarMapa()
    {
        AssetDatabase.Refresh();
        string jt = Path.Combine(CarpetaExport, "Terreno", "terreno.json");
        if (!File.Exists(jt)) throw new Exception("No encuentro el export del mapa en " + CarpetaExport);
        InfoTerreno it = JsonUtility.FromJson<InfoTerreno>(File.ReadAllText(jt));
        // El terreno se pinta tambien aqui a mano: si el de NoloSeNiyo no ha cambiado (p. ej. solo cambian edificios)
        // no se toca. Si ha cambiado, se guarda antes una copia y CrearTrozos conserva las capas puestas a mano.
        string huella = HuellaTerreno();
        TerrainData[,] trozos = File.Exists(ArchivoHuella) && File.ReadAllText(ArchivoHuella).Trim() == huella ? TrozosQueHay() : null;
        if (trozos != null)
            Debug.Log("[ImportarMapaBilbao] El terreno del export no ha cambiado: no se toca (se conserva lo pintado aqui)");
        else
        {
            CopiaTerreno();
            trozos = CrearTrozos(it);
            File.WriteAllText(ArchivoHuella, huella);
        }
        PrepararMateriales();
        ArreglarPrefab(trozos, it);
        AssetDatabase.SaveAssets();
        Debug.Log("[ImportarMapaBilbao] Mapa actualizado sin tocar la escena");
    }

    // Comprobacion en batch: abre la escena principal y mira que el mapa y la contrarreloj siguen enlazados
    public static void Comprobar()
    {
        Scene escena = EditorSceneManager.OpenScene(EscenaPrincipal, OpenSceneMode.Single);
        int malos = 0;
        foreach (GameObject r in escena.GetRootGameObjects())
        {
            if (r.name == "Mapa Bilbao")
            {
                var origen = PrefabUtility.GetCorrespondingObjectFromSource(r);
                Debug.Log("[Comprobar] Mapa Bilbao: prefab " + (origen != null ? AssetDatabase.GetAssetPath(origen) : "PERDIDO") +
                          ", hijos " + r.transform.childCount + ", contrarreloj " + (r.transform.Find("Contrarreloj") != null));
                if (origen == null) malos++;
            }
            foreach (var mb in r.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb == null) { malos++; Debug.LogWarning("[Comprobar] script perdido en " + r.name); }
        }
        foreach (var c in UnityEngine.Object.FindObjectsOfType<Contrarreloj>(true))
        {
            var so = new SerializedObject(c);
            var rec = so.FindProperty("recorrido");
            bool ok = rec != null && rec.objectReferenceValue != null;
            Debug.Log("[Comprobar] Contrarreloj en " + c.gameObject.name + ": recorrido " + (ok ? rec.objectReferenceValue.name : "VACIO"));
            if (!ok) malos++;
        }
        Debug.Log("[Comprobar] " + (malos == 0 ? "todo bien" : malos + " problemas"));
    }

    static void Hacer()
    {
        AssetDatabase.Refresh();
        string ji = Path.Combine(CarpetaExport, "info.json");
        string jt = Path.Combine(CarpetaExport, "Terreno", "terreno.json");
        if (!File.Exists(ji) || !File.Exists(jt))
            throw new Exception("No encuentro el export del mapa en " + CarpetaExport + " (se hace desde el proyecto de Unity 6)");
        Info info = JsonUtility.FromJson<Info>(File.ReadAllText(ji));
        InfoTerreno it = JsonUtility.FromJson<InfoTerreno>(File.ReadAllText(jt));

        TerrainData[,] trozos = CrearTrozos(it);
        Material marcador = PrepararMateriales();
        PrepararPrograma();
        ArreglarPrefab(trozos, it);
        CrearEscena(info, marcador);
        Debug.Log("[ImportarMapaBilbao] Hecho: " + EscenaPrincipal);
    }

    // ------------------------------------------------------------------ terreno
    static string HuellaTerreno()
    {
        string dir = Path.Combine(CarpetaExport, "Terreno");
        using (var md5 = System.Security.Cryptography.MD5.Create())
        {
            foreach (string f in new[] { "terreno.json", "alturas.f32", "pintura.u8", "huecos.u8" })
            {
                byte[] b = File.ReadAllBytes(Path.Combine(dir, f));
                md5.TransformBlock(b, 0, b.Length, null, 0);
            }
            md5.TransformFinalBlock(new byte[0], 0, 0);
            return BitConverter.ToString(md5.Hash).Replace("-", "").ToLowerInvariant();
        }
    }

    static TerrainData[,] TrozosQueHay()
    {
        var res = new TerrainData[Partes, Partes];
        for (int tz = 0; tz < Partes; tz++)
            for (int tx = 0; tx < Partes; tx++)
            {
                res[tx, tz] = AssetDatabase.LoadAssetAtPath<TerrainData>(CarpetaTrozos + "/Terreno_" + tx + "_" + tz + ".asset");
                if (res[tx, tz] == null) return null;
            }
        return res;
    }

    // copia de los trozos (con lo pintado) en Downloads/eder/_copias_terreno_vrchat/<fecha>; se guardan las 3 ultimas
    static void CopiaTerreno()
    {
        string origen = Path.GetFullPath(CarpetaTrozos);
        if (!Directory.Exists(origen)) return;
        string raiz = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "_copias_terreno_vrchat"));
        string destino = Path.Combine(raiz, DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        Directory.CreateDirectory(destino);
        foreach (string f in Directory.GetFiles(origen)) File.Copy(f, Path.Combine(destino, Path.GetFileName(f)), true);
        var viejas = Directory.GetDirectories(raiz).OrderBy(d => d).ToList();
        for (int i = 0; i < viejas.Count - 3; i++) Directory.Delete(viejas[i], true);
        Debug.Log("[ImportarMapaBilbao] Copia del terreno antes de cambiarlo: " + destino);
    }

    static TerrainData[,] CrearTrozos(InfoTerreno it)
    {
        string dir = Path.Combine(CarpetaExport, "Terreno");
        int hr = it.resAlturas, ar = it.resPintura, nl = it.capasPintura, hor = it.resHuecos;
        byte[] bytes = File.ReadAllBytes(Path.Combine(dir, "alturas.f32"));
        if (bytes.Length != hr * hr * 4) throw new Exception("alturas.f32 no mide lo que deberia");
        var alturas = new float[hr * hr];
        Buffer.BlockCopy(bytes, 0, alturas, 0, bytes.Length);
        bytes = null;
        byte[] pintura = File.ReadAllBytes(Path.Combine(dir, "pintura.u8"));
        if (pintura.Length != (long)ar * ar * nl) throw new Exception("pintura.u8 no mide lo que deberia");
        byte[] huecos = File.ReadAllBytes(Path.Combine(dir, "huecos.u8"));
        if (huecos.Length != hor * hor) throw new Exception("huecos.u8 no mide lo que deberia");

        int ht = (hr - 1) / Partes + 1, at = ar / Partes, ot = hor / Partes;   // 2049, 2048, 2048
        if (!AssetDatabase.IsValidFolder(CarpetaTrozos)) AssetDatabase.CreateFolder(CarpetaTerreno, "Trozos");
        var capasBase = it.capas.Select(c =>
        {
            var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(CarpetaTerreno + "/" + Path.GetFileName(c));
            if (l == null) throw new Exception("Falta la capa del terreno " + c);
            return l;
        }).ToArray();

        var res = new TerrainData[Partes, Partes];
        int huecosTot = 0;
        for (int tz = 0; tz < Partes; tz++)
            for (int tx = 0; tx < Partes; tx++)
            {
                string ruta = CarpetaTrozos + "/Terreno_" + tx + "_" + tz + ".asset";
                TerrainData td = AssetDatabase.LoadAssetAtPath<TerrainData>(ruta);
                bool nuevo = td == null;
                // capas puestas a mano en este trozo (las que no son de Trozos/): se conservan con lo pintado con ellas
                var extra = new List<TerrainLayer>();
                float[,,] pintadoExtra = null;
                if (!nuevo && td.alphamapResolution == at && td.terrainLayers != null)
                {
                    TerrainLayer[] viejas = td.terrainLayers;
                    var idx = new List<int>();
                    for (int k = 0; k < viejas.Length; k++)
                        if (viejas[k] != null && !AssetDatabase.GetAssetPath(viejas[k]).StartsWith(CarpetaTrozos + "/")) idx.Add(k);
                    if (idx.Count > 0)
                    {
                        float[,,] todo = td.GetAlphamaps(0, 0, at, at);
                        pintadoExtra = new float[at, at, idx.Count];
                        for (int j = 0; j < at; j++)
                            for (int i = 0; i < at; i++)
                                for (int e = 0; e < idx.Count; e++)
                                    pintadoExtra[j, i, e] = todo[j, i, idx[e]];
                        foreach (int k in idx) extra.Add(viejas[k]);
                        Debug.Log("[ImportarMapaBilbao] Terreno_" + tx + "_" + tz + ": se conservan " + idx.Count + " capas puestas a mano");
                    }
                }
                if (nuevo)
                {
                    // se guarda ya como archivo: si se rellena antes, Unity pierde la pintura al guardarlo
                    td = new TerrainData();
                    AssetDatabase.CreateAsset(td, ruta);
                }
                td.heightmapResolution = ht;
                td.size = new Vector3(it.tamano.x / Partes, it.tamano.y, it.tamano.z / Partes);
                // los trozos comparten la fila del borde: las alturas casan exactas
                var h = new float[ht, ht];
                int i0 = tx * (ht - 1), j0 = tz * (ht - 1);
                for (int j = 0; j < ht; j++)
                    for (int i = 0; i < ht; i++)
                        h[j, i] = alturas[(j0 + j) * hr + i0 + i];
                td.SetHeights(0, 0, h);

                td.alphamapResolution = at;
                td.baseMapResolution = it.resBase > 0 ? it.resBase : 1024;
                // cada trozo lleva sus capas con el desplazamiento del trozo (la foto cubre el mapa entero de una vez)
                var desp = new Vector2(tx * it.tamano.x / Partes, tz * it.tamano.z / Partes);
                td.terrainLayers = capasBase.Select(b => CapaTrozo(b, desp, tx, tz)).Concat(extra).ToArray();
                int ne = extra.Count;
                var a = new float[at, at, nl + ne];
                int ai0 = tx * at, aj0 = tz * at;
                for (int j = 0; j < at; j++)
                    for (int i = 0; i < at; i++)
                    {
                        float suma = 0f;
                        for (int e = 0; e < ne; e++) { a[j, i, nl + e] = pintadoExtra[j, i, e]; suma += pintadoExtra[j, i, e]; }
                        float resto = Mathf.Clamp01(1f - suma);
                        for (int l = 0; l < nl; l++)
                            a[j, i, l] = pintura[((long)(aj0 + j) * ar + ai0 + i) * nl + l] / 255f * resto;
                    }
                td.SetAlphamaps(0, 0, a);

                var hh = new bool[ot, ot];
                int hi0 = tx * ot, hj0 = tz * ot;
                for (int j = 0; j < ot; j++)
                    for (int i = 0; i < ot; i++)
                    {
                        hh[j, i] = huecos[(hj0 + j) * hor + hi0 + i] != 0;
                        if (!hh[j, i]) huecosTot++;
                    }
                td.SetHoles(0, 0, hh);

                EditorUtility.SetDirty(td);
                res[tx, tz] = td;
            }
        AssetDatabase.SaveAssets();
        if (AssetDatabase.LoadAssetAtPath<TerrainData>(DatosTerrenoViejo) != null) AssetDatabase.DeleteAsset(DatosTerrenoViejo);
        Debug.Log("[ImportarMapaBilbao] Terreno en " + Partes + "x" + Partes + " trozos de " + ht + " alturas y " + at + " de pintura; " + huecosTot + " casillas de hueco");
        return res;
    }

    static TerrainLayer CapaTrozo(TerrainLayer b, Vector2 desp, int tx, int tz)
    {
        string ruta = CarpetaTrozos + "/" + b.name + "_" + tx + "_" + tz + ".terrainlayer";
        TerrainLayer l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(ruta);
        bool nuevo = l == null;
        if (nuevo) l = new TerrainLayer();
        EditorUtility.CopySerialized(b, l);
        l.tileOffset = b.tileOffset + desp;
        if (nuevo) AssetDatabase.CreateAsset(l, ruta);
        else EditorUtility.SetDirty(l);
        return l;
    }

    // ------------------------------------------------------------------ materiales
    static Material PrepararMateriales()
    {
        Material mt = AssetDatabase.LoadAssetAtPath<Material>(MaterialTerreno);
        if (mt == null) throw new Exception("Falta " + MaterialTerreno);
        mt.EnableKeyword("_ALPHATEST_ON");   // hay huecos (la ria)
        mt.SetFloat("_HuecosRes", 4096f / Partes);   // resolucion de la mascara de huecos de cada trozo
        EditorUtility.SetDirty(mt);

        Material mm = AssetDatabase.LoadAssetAtPath<Material>(MaterialMarcador);
        if (mm == null)
        {
            Shader s = AssetDatabase.LoadAssetAtPath<Shader>(ShaderMarcador);
            if (s == null) throw new Exception("Falta " + ShaderMarcador);
            mm = new Material(s) { name = "UIEncima" };
            AssetDatabase.CreateAsset(mm, MaterialMarcador);
        }

        // Ningun material del mapa puede quedarse con un shader que aqui no existe (se veria rosa)
        foreach (string g in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Mapa/Bilbao" }))
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
            if (m != null && (m.shader == null || m.shader.name == "Hidden/InternalErrorShader"))
                Debug.LogError("[ImportarMapaBilbao] Material sin shader valido: " + AssetDatabase.GetAssetPath(m));
        }
        AssetDatabase.SaveAssets();
        return mm;
    }

    // ------------------------------------------------------------------ UdonSharp
    static void PrepararPrograma()
    {
        UdonSharpProgramAsset p = AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(ProgramaContrarreloj);
        if (p == null)
        {
            MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(ScriptContrarreloj);
            if (script == null) throw new Exception("Unity no ha importado " + ScriptContrarreloj);
            p = ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
            p.sourceCsScript = script;
            AssetDatabase.CreateAsset(p, ProgramaContrarreloj);
        }
        // Un programa nuevo nace con version "desconocida" y UdonSharp solo la sube cuando el editor esta
        // abierto con ventana; el script ya esta escrito en el formato actual, asi que se marca aqui.
        if (p.ScriptVersion < UdonSharpProgramVersion.CurrentVersion) p.ScriptVersion = UdonSharpProgramVersion.CurrentVersion;
        AssetDatabase.SaveAssets();
        UdonSharpCompilerV1.CompileSync();
        AssetDatabase.SaveAssets();
        UdonSharpProgramAsset prog = UdonSharpEditorUtility.GetUdonSharpProgramAsset(typeof(Contrarreloj));
        if (prog == null) throw new Exception("UdonSharp no ha generado el programa de la contrarreloj");
        if (prog.CompiledVersion < UdonSharpProgramVersion.CurrentVersion)
            throw new Exception("UdonSharp no ha compilado la contrarreloj (mira la consola)");
    }

    // ------------------------------------------------------------------ prefab del mapa
    static void ArreglarPrefab(TerrainData[,] trozos, InfoTerreno it)
    {
        GameObject raiz = PrefabUtility.LoadPrefabContents(PrefabMapa);
        try
        {
            int quitados = 0;
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                quitados += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);

            Transform tb = raiz.transform.Find("Terrain Bilbao");
            if (tb == null) throw new Exception("El prefab del mapa no tiene 'Terrain Bilbao'");
            TerrainCollider colViejo = tb.GetComponent<TerrainCollider>();
            if (colViejo != null) UnityEngine.Object.DestroyImmediate(colViejo);
            Terrain terViejo = tb.GetComponent<Terrain>();
            if (terViejo != null) UnityEngine.Object.DestroyImmediate(terViejo);
            for (int k = tb.childCount - 1; k >= 0; k--)
                if (tb.GetChild(k).name.StartsWith("Terreno ")) UnityEngine.Object.DestroyImmediate(tb.GetChild(k).gameObject);
            tb.SetPositionAndRotation(it.posicion, Quaternion.identity);
            tb.localScale = Vector3.one;
            Material matTerreno = AssetDatabase.LoadAssetAtPath<Material>(MaterialTerreno);
            for (int tz = 0; tz < Partes; tz++)
                for (int tx = 0; tx < Partes; tx++)
                {
                    var go = new GameObject("Terreno " + tx + "_" + tz);
                    go.transform.SetParent(tb, false);
                    go.transform.localPosition = new Vector3(tx * it.tamano.x / Partes, 0f, tz * it.tamano.z / Partes);
                    Terrain ter = go.AddComponent<Terrain>();
                    TerrainCollider col = go.AddComponent<TerrainCollider>();
                    ter.terrainData = trozos[tx, tz];
                    col.terrainData = trozos[tx, tz];
                    ter.materialTemplate = matTerreno;
                    ter.heightmapPixelError = it.errorPixel;
                    ter.basemapDistance = 20000f;      // siempre el shader de borde suave (el base map recorta en escalera)
                    ter.drawInstanced = true;
                    ter.shadowCastingMode = (ShadowCastingMode)it.sombras;
                    ter.allowAutoConnect = true;       // los cuatro trozos se cosen solos (sin grietas entre niveles de detalle)
                }

            // La contrarreloj: aqui solo quedan los arcos (la logica, la musica y el marcador van en la escena)
            Transform cr = raiz.transform.Find("Contrarreloj");
            if (cr != null)
            {
                foreach (AudioSource a in cr.GetComponents<AudioSource>()) UnityEngine.Object.DestroyImmediate(a);
            }

            int entorno = LayerMask.NameToLayer("Environment");
            if (entorno < 0) entorno = 11;
            var estaticos = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic |
                            StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            {
                GameObject g = t.gameObject;
                bool esContrarreloj = cr != null && (t == cr || t.IsChildOf(cr));
                // sin estatico: las fotos que giran hacia la camara (shader BillboardFoto) y las paredes de campo de fuerza
                // (su shader usa la escala de cada pared): el batching estatico las juntaria y lo perderian
                bool esEstatua = false;
                for (Transform p = t; p != null && p != raiz.transform; p = p.parent)
                    if (p.name == "Estatua" || p.name == "Sagrado Corazon" || p.name == "Escultura de acero" || p.name == "Paredes del mapa") { esEstatua = true; break; }
                g.layer = esContrarreloj ? 0 : entorno;
                GameObjectUtility.SetStaticEditorFlags(g, esContrarreloj || esEstatua ? 0 : estaticos);
            }

            PrefabUtility.SaveAsPrefabAsset(raiz, PrefabMapa);
            Debug.Log("[ImportarMapaBilbao] Prefab del mapa listo (" + quitados + " scripts que no valen en VRChat quitados)");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(raiz);
        }
    }

    // ------------------------------------------------------------------ escena principal
    static void CrearEscena(Info info, Material materialMarcador)
    {
        Scene escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Luz y cielo como en el proyecto de Unity 6
        var sol = new GameObject("Directional Light").AddComponent<Light>();
        sol.type = LightType.Directional;
        sol.transform.rotation = Quaternion.Euler(info.solRotacion);
        sol.color = info.solColor;
        sol.intensity = info.solIntensidad;
        sol.shadows = (LightShadows)info.solSombras;
        sol.shadowStrength = info.solFuerzaSombra;
        RenderSettings.sun = sol;
        RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
        RenderSettings.ambientMode = (AmbientMode)info.ambienteModo;
        RenderSettings.ambientSkyColor = info.ambienteCielo;
        RenderSettings.ambientEquatorColor = info.ambienteHorizonte;
        RenderSettings.ambientGroundColor = info.ambienteSuelo;
        RenderSettings.ambientLight = info.ambienteLuz;
        RenderSettings.ambientIntensity = info.ambienteIntensidad;
        RenderSettings.reflectionIntensity = info.reflejoIntensidad;
        RenderSettings.fog = info.niebla;
        RenderSettings.fogColor = info.nieblaColor;
        RenderSettings.fogMode = (FogMode)info.nieblaModo;
        RenderSettings.fogDensity = info.nieblaDensidad;
        RenderSettings.fogStartDistance = info.nieblaInicio;
        RenderSettings.fogEndDistance = info.nieblaFin;

        // Mapa
        GameObject mapaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabMapa);
        var mapa = (GameObject)PrefabUtility.InstantiatePrefab(mapaPrefab, escena);
        mapa.name = "Mapa Bilbao";
        Physics.SyncTransforms();

        Transform recorrido = mapa.transform.Find("Contrarreloj");
        Transform puntoSalida = recorrido != null ? recorrido.Find("PuntoDeSalida") : null;
        if (puntoSalida == null) throw new Exception("No encuentro Contrarreloj/PuntoDeSalida en el mapa");
        Quaternion giro = Quaternion.Euler(0f, puntoSalida.eulerAngles.y, 0f);

        // Coche de Assets/Coche, en la salida (sin tocar el prefab)
        GameObject cochePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabCoche);
        if (cochePrefab == null) throw new Exception("Falta " + PrefabCoche);
        var coche = (GameObject)PrefabUtility.InstantiatePrefab(cochePrefab, escena);
        coche.name = "Coche";
        Vector3 suelo = Suelo(puntoSalida.position);
        coche.transform.SetPositionAndRotation(suelo + Vector3.up * AlturaCoche, giro);

        // VRCWorld: aparicion junto al coche, mirando hacia donde mira el coche
        var aparicion = new GameObject("Punto de aparicion");
        aparicion.transform.SetPositionAndRotation(Suelo(suelo + giro * new Vector3(-3.5f, 0f, -1f)) + Vector3.up * 0.05f, giro);

        var camRef = new GameObject("Camara de referencia (VRChat)");
        Camera cam = camRef.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = Mathf.Max(info.camaraLejos, 5000f);
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.enabled = false;
        camRef.transform.SetPositionAndRotation(aparicion.transform.position + Vector3.up * 1.6f, giro);

        GameObject mundoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabVRCWorld);
        if (mundoPrefab == null) throw new Exception("Falta " + PrefabVRCWorld);
        var mundo = (GameObject)PrefabUtility.InstantiatePrefab(mundoPrefab, escena);
        mundo.transform.SetPositionAndRotation(aparicion.transform.position, giro);
        VRCSceneDescriptor desc = mundo.GetComponent<VRCSceneDescriptor>();
        desc.spawns = new[] { aparicion.transform };
        desc.spawnRadius = 0.3f;
        desc.spawnOrientation = VRC_SceneDescriptor.SpawnOrientation.AlignPlayerWithSpawnPoint;
        desc.RespawnHeightY = AlturaReaparicion;
        desc.ReferenceCamera = camRef;
        EditorUtility.SetDirty(desc);

        // Contrarreloj (UdonSharp) con su musica y su marcador
        var logica = new GameObject("Contrarreloj (logica)");
        AudioSource musica = logica.AddComponent<AudioSource>();
        musica.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Musica);
        musica.playOnAwake = false;
        musica.loop = true;
        musica.spatialBlend = 0f;
        musica.volume = info.volumenMusica;
        var sfxGo = new GameObject("Sonido de los arcos");
        sfxGo.transform.SetParent(logica.transform, false);
        AudioSource sfx = sfxGo.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        sfx.loop = false;
        sfx.spatialBlend = 0f;

        Text l1, l2, l3;
        Transform panel = CrearMarcador(logica.transform, materialMarcador, out l1, out l2, out l3);

        Contrarreloj c = logica.AddUdonSharpComponent<Contrarreloj>();
        c.recorrido = recorrido;
        c.coche = coche.GetComponent<ArcadeCarController>();
        if (c.coche == null) throw new Exception("El coche no tiene ArcadeCarController");
        c.arcosVisibles = Mathf.Max(1, info.arcosVisibles);
        c.alturaCoche = AlturaCoche;
        c.musica = musica;
        c.volumenMusica = info.volumenMusica;
        c.fundidoAlLlegar = info.fundidoAlLlegar;
        c.sfx = sfx;
        c.sonidoArco = AssetDatabase.LoadAssetAtPath<AudioClip>(Turin);
        c.volumenSonido = info.volumenSonido;
        c.marcador = panel;
        c.linea1 = l1;
        c.linea2 = l2;
        c.linea3 = l3;
        c.marcadorDelante = new Vector3(0f, 0.3f, 1.1f);
        UdonSharpEditorUtility.CopyProxyToUdon(c);
        if (musica.clip == null || c.sonidoArco == null) Debug.LogWarning("[ImportarMapaBilbao] Falta algun sonido de la contrarreloj");

        EditorSceneManager.MarkSceneDirty(escena);
        if (!EditorSceneManager.SaveScene(escena, EscenaPrincipal)) throw new Exception("No se pudo guardar " + EscenaPrincipal);

        // Luz ambiente y reflejo del cielo (sin lightmaps): sin esto el agua no refleja nada en VRChat
        var ajustes = new LightingSettings { name = "Bilbao (solo cielo)", bakedGI = false, realtimeGI = false };
        Lightmapping.lightingSettings = ajustes;
        Lightmapping.Bake();
        EditorSceneManager.SaveScene(escena);

        PonerPrimeraEnBuild(EscenaPrincipal);
        AssetDatabase.SaveAssets();
        Debug.Log("[ImportarMapaBilbao] Coche en " + coche.transform.position + ", aparicion en " + aparicion.transform.position);
    }

    static Vector3 Suelo(Vector3 p)
    {
        RaycastHit hit;
        int mascara = 1 << (LayerMask.NameToLayer("Environment") >= 0 ? LayerMask.NameToLayer("Environment") : 11);
        if (Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out hit, 120f, mascara, QueryTriggerInteraction.Ignore))
            return hit.point;
        Debug.LogWarning("[ImportarMapaBilbao] No encuentro suelo bajo " + p);
        return p;
    }

    static Transform CrearMarcador(Transform padre, Material mat, out Text l1, out Text l2, out Text l3)
    {
        var go = new GameObject("Marcador", typeof(RectTransform), typeof(Canvas));
        go.transform.SetParent(padre, false);
        go.layer = 0;
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(620f, 190f);
        rt.localScale = Vector3.one * 0.0009f;

        var fondo = new GameObject("Fondo", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fondo.transform.SetParent(go.transform, false);
        Estirar((RectTransform)fondo.transform, 0f, 1f);
        var img = fondo.GetComponent<Image>();
        img.color = new Color(0.05f, 0.08f, 0.2f, 0.55f);
        img.material = mat;
        img.raycastTarget = false;

        Font fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        l1 = Linea(go.transform, "Tiempo", fuente, mat, 70, 0.52f, 0.98f);
        l2 = Linea(go.transform, "Mejor", fuente, mat, 40, 0.27f, 0.52f);
        l3 = Linea(go.transform, "Ayuda", fuente, mat, 36, 0.02f, 0.27f);
        l1.text = "TIEMPO  00:00.00";
        l2.text = "MEJOR  --:--.--";
        l3.text = "Cruza el arco de SALIDA";
        l1.fontStyle = FontStyle.Bold;
        go.SetActive(false);
        return go.transform;
    }

    static Text Linea(Transform padre, string nombre, Font fuente, Material mat, int tamano, float y0, float y1)
    {
        var go = new GameObject(nombre, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.transform.SetParent(padre, false);
        Estirar((RectTransform)go.transform, y0, y1);
        var t = go.GetComponent<Text>();
        t.font = fuente;
        t.fontSize = tamano;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.material = mat;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    static void Estirar(RectTransform r, float y0, float y1)
    {
        r.anchorMin = new Vector2(0f, y0);
        r.anchorMax = new Vector2(1f, y1);
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    static void PonerPrimeraEnBuild(string ruta)
    {
        var lista = new List<EditorBuildSettingsScene>();
        lista.Add(new EditorBuildSettingsScene(ruta, true));
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            if (s.path != ruta) lista.Add(s);
        EditorBuildSettings.scenes = lista.ToArray();
    }
}
