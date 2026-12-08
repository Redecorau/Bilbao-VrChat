// Bilbao > Juego > Montar menus, monedas y salida (batch: -executeMethod JuegoBilbao.Montar).
// Pone en Assets/Scenes/Bilbao.unity lo del proyecto de Unity 6 (NoloSeNiyo) que no va dentro del prefab del mapa:
//   - el menu de modos (ludico / aprendizaje), la ficha de las monedas y la coleccion (PanelesBilbao)
//   - las 5 monedas azules de informacion (MonedaInformacion) en los mismos sitios que alli
//   - el circulo rojo bajo el arco de salida: 5 s dentro con el coche arranca la contrarreloj
//   - el menu de modos pegado siempre detras del coche, y el "Punto de aparicion" justo delante de el, mirandolo
// y quita lo de la version anterior (Iris, 6-dic: CanvasExploracion, EventSystem, Monedas, PuntoExplorar),
// sacando antes el "Punto de aparicion", que estaba dentro de "Monedas". Se puede repetir: rehace lo suyo.
using System;
using System.Collections.Generic;
using System.IO;
using UdonSharp;
using UdonSharp.Compiler;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.Udon;

public static class JuegoBilbao
{
    const string Escena = "Assets/Scenes/Bilbao.unity";
    const string Carpeta = "Assets/Mapa/Bilbao/Juego";
    const string CarpetaMonedas = "Assets/Mapa/Bilbao/Monedas";
    const string MaterialUI = "Assets/Mapa/Bilbao/Contrarreloj/UIEncima.mat";
    const int Entorno = 11;    // capa Environment (el mapa)

    static readonly string[] DeAntes = { "CanvasExploracion", "EventSystem", "Monedas", "PuntoExplorar" };
    static readonly string[] Programas = { "Contrarreloj", "MonedaInformacion", "PanelesBilbao" };

    class Lugar
    {
        public string nombre, imagen, ubicacion, anio, arquitecto, descripcion;
        public Vector3 pos;
        public bool apoyar;      // pos.y es la calzada: el centro va 1.3 m por encima del suelo que haya ahi
    }

    // mismos sitios y textos que las monedas de NoloSeNiyo (en el orden de su coleccion)
    static Lugar[] Lugares()
    {
        return new[]
        {
            new Lugar { nombre = "Museo Guggenheim Bilbao", imagen = "Guggenheim", pos = new Vector3(-409.51f, -85.186424f, -411.15f),
                ubicacion = "Abandoibarra, Bilbao", anio = "1997", arquitecto = "Frank Gehry",
                descripcion = "Museo de arte contemporáneo reconocido por su arquitectura de titanio y sus exposiciones de arte moderno y contemporáneo." },
            new Lugar { nombre = "Glorieta de Moyúa", imagen = "Moyua", pos = new Vector3(-413.3445f, -82.36673f, 102.13f),
                ubicacion = "Distrito de Abando", anio = "1940", arquitecto = "Manuel María Smith (intervención urbanística del Ensanche)",
                descripcion = "Plaza urbana de planta elíptica, caracterizada por sus jardines ornamentales, fuentes y edificios históricos. Es uno de los espacios públicos más representativos de Bilbao." },
            new Lugar { nombre = "Torre Iberdrola", imagen = "TorreIberdrola", pos = new Vector3(18.8355f, -87.44651f, -462.03f),
                ubicacion = "Plaza Euskadi, Abandoibarra, Bilbao", anio = "2012", arquitecto = "César Pelli",
                descripcion = "Rascacielos de 165 metros de altura y 41 plantas, reconocido como uno de los principales símbolos de la arquitectura moderna de Bilbao." },
            new Lugar { nombre = "Estadio San Mamés", imagen = "SanMames", pos = new Vector3(622.1155f, -78.30538f, 44.79f),
                ubicacion = "Rafael Moreno Pitxitxi, 48013, Bilbao", anio = "2013", arquitecto = "César Azcárate (ACXT-IDOM)",
                descripcion = "Estadio del Athletic Club, conocido como La Catedral. Destaca por su arquitectura contemporánea, su fachada iluminada y su importancia en la identidad deportiva y cultural de Bilbao." },
            // 2026-12-08: en el arco de salida de la contrarreloj (en modo aprendizaje el arco no se ve); foto: Don Diego Lopez de Haro
            new Lugar { nombre = "Abando", imagen = "Abando", pos = new Vector3(-973.11f, -86.6f, 268.09f), apoyar = true,
                ubicacion = "Plaza Circular (Plaza Biribila), distrito de Abando, 48001 Bilbao (entre el Puente del Arenal y el inicio de la Gran Vía)",
                anio = "Finales del siglo XIX (Ensanche de 1876)", arquitecto = "Plan del Ensanche: Pablo de Alzola, Severino de Achúcarro y Ernesto Hoffmeyer",
                descripcion = "Abando es el corazón comercial y de transporte de Bilbao, y el barrio que dio origen al gran Ensanche de la ciudad a finales del siglo XIX. Presidida por la Plaza Circular y la estatua de Don Diego López de Haro, fundador de la villa, esta zona conecta el Casco Viejo con el inicio de la Gran Vía. Entre edificios históricos, la Estación de Abando y la Torre Bizkaia, refleja como pocos lugares la historia, vitalidad y transformación moderna de Bilbao." },
        };
    }

    [MenuItem("Bilbao/Juego/Montar menus, monedas y salida")]
    // Batch: -executeMethod JuegoBilbao.CompilarUdon (recompila los programas U# sin tocar la escena)
    public static void CompilarUdon()
    {
        UdonSharpCompilerV1.CompileSync();
        AssetDatabase.SaveAssets();
        Debug.Log("[JuegoBilbao] U# compilado");
    }

    public static void Montar()
    {
        AssetDatabase.Refresh();
        PrepararProgramas();
        Scene escena = EditorSceneManager.OpenScene(Escena, OpenSceneMode.Single);

        // 1) el punto de aparicion fuera de "Monedas" (sigue siendo el de VRCWorld) y fuera lo de antes
        Transform spawn = Buscar(escena, "Punto de aparicion");
        if (spawn == null) throw new Exception("No encuentro el 'Punto de aparicion'");
        if (spawn.parent != null) spawn.SetParent(null, true);
        foreach (string n in DeAntes) Borrar(escena, n);
        foreach (string n in new[] { "Circulo de salida", "Monedas de informacion", "Paneles del juego", "Boton menu" }) Borrar(escena, n);   // el boton MENU ya no hace falta

        Contrarreloj c = UnityEngine.Object.FindObjectOfType<Contrarreloj>(true);
        if (c == null || c.recorrido == null) throw new Exception("No encuentro la contrarreloj o su recorrido");
        Material ui = AssetDatabase.LoadAssetAtPath<Material>(MaterialUI);
        if (ui == null) throw new Exception("Falta " + MaterialUI);
        Directory.CreateDirectory(Carpeta);
        Physics.SyncTransforms();

        // 2) circulo rojo bajo el arco de salida
        Transform salida = c.recorrido.Find("Salida");
        if (salida == null) throw new Exception("El recorrido no tiene 'Salida'");
        float radio = salida.lossyScale.x > 1f ? salida.lossyScale.x : 6.8f;
        Renderer circulo = CrearCirculo(salida.position, radio);

        // 3) paneles
        var raizPaneles = new GameObject("Paneles del juego");
        PanelesBilbao p = raizPaneles.AddUdonSharpComponent<PanelesBilbao>();
        UdonBehaviour udon = UdonSharpEditorUtility.GetBackingUdonBehaviour(p);
        Font fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        CrearMenu(raizPaneles.transform, p, udon, ui, fuente);
        CrearFicha(raizPaneles.transform, p, udon, ui, fuente);
        CrearColeccion(raizPaneles.transform, p, udon, ui, fuente);

        // 4) monedas
        Lugar[] lugares = Lugares();
        var raizMonedas = new GameObject("Monedas de informacion");
        Mesh malla = AssetDatabase.LoadAssetAtPath<Mesh>(CarpetaMonedas + "/IconoInfo.asset");
        AudioClip clink = AssetDatabase.LoadAssetAtPath<AudioClip>(CarpetaMonedas + "/Clink.wav");
        if (malla == null || clink == null) throw new Exception("Faltan la malla o el sonido de las monedas en " + CarpetaMonedas);
        Material[] mats = { MaterialCara(), MaterialCanto() };
        var monedas = new MonedaInformacion[lugares.Length];
        for (int i = 0; i < lugares.Length; i++)
        {
            Lugar l = lugares[i];
            var go = new GameObject("Moneda " + l.imagen);
            go.transform.SetParent(raizMonedas.transform, false);
            go.transform.position = l.apoyar ? new Vector3(l.pos.x, Suelo(l.pos, l.pos.y) + 1.3f, l.pos.z) : l.pos;
            var modelo = new GameObject("Modelo");
            modelo.transform.SetParent(go.transform, false);
            modelo.AddComponent<MeshFilter>().sharedMesh = malla;
            var mr = modelo.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var au = go.AddComponent<AudioSource>();
            au.clip = clink;
            au.playOnAwake = false;
            au.spatialBlend = 0f;
            au.volume = 0.9f;

            MonedaInformacion m = go.AddUdonSharpComponent<MonedaInformacion>();
            m.nombreLugar = l.nombre;
            m.ubicacion = l.ubicacion;
            m.anio = l.anio;
            m.arquitecto = l.arquitecto;
            m.descripcion = l.descripcion;
            m.imagen = Textura(CarpetaMonedas + "/Imagenes/" + l.imagen + ".png", false);
            m.modelo = modelo.transform;
            m.sonido = au;
            m.paneles = p;
            UdonSharpEditorUtility.CopyProxyToUdon(m);
            monedas[i] = m;
        }

        // 5) el menu detras del coche y el punto de aparicion delante del menu
        Transform coche = PonerEnCoche(p, c, spawn);

        // 6) enganchar
        p.contrarreloj = c;
        p.raizMonedas = raizMonedas;
        p.monedas = monedas;
        UdonSharpEditorUtility.CopyProxyToUdon(p);

        c.circulo = circulo;
        c.radioCirculo = radio;
        c.segundosEnCirculo = 5f;
        c.segundosResultado = 5f;
        UdonSharpEditorUtility.CopyProxyToUdon(c);

        EditorSceneManager.MarkSceneDirty(escena);
        EditorSceneManager.SaveScene(escena);
        AssetDatabase.SaveAssets();
        Debug.Log("[JuegoBilbao] Hecho: menu (pegado detras de '" + coche.name + "', en " + p.menu.position + "), ficha, coleccion, " + monedas.Length +
                  " monedas, circulo de salida (radio " + radio.ToString("0.0") + " m); punto de aparicion en " + spawn.position +
                  "; quitado lo de antes (" + string.Join(", ", DeAntes) + ")");
    }

    // ------------------------------------------------------------------ UdonSharp
    static void PrepararProgramas()
    {
        foreach (string n in Programas)
        {
            string ruta = "Assets/Mapa/Scripts/" + n + ".asset";
            UdonSharpProgramAsset prog = AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(ruta);
            if (prog == null)
            {
                MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>("Assets/Mapa/Scripts/" + n + ".cs");
                if (script == null) throw new Exception("Unity no ha importado " + n + ".cs (¿error de compilacion?)");
                prog = ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
                prog.sourceCsScript = script;
                AssetDatabase.CreateAsset(prog, ruta);
            }
            // un programa nuevo nace con version "desconocida" y en batch UdonSharp no la sube solo
            if (prog.ScriptVersion < UdonSharpProgramVersion.CurrentVersion) prog.ScriptVersion = UdonSharpProgramVersion.CurrentVersion;
            EditorUtility.SetDirty(prog);
        }
        AssetDatabase.SaveAssets();
        UdonSharpCompilerV1.CompileSync();
        AssetDatabase.SaveAssets();
        foreach (string n in Programas)
        {
            var prog = AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>("Assets/Mapa/Scripts/" + n + ".asset");
            if (prog == null || prog.CompiledVersion < UdonSharpProgramVersion.CurrentVersion)
                throw new Exception("UdonSharp no ha compilado " + n + " (mira la consola)");
        }
    }

    // ------------------------------------------------------------------ escena
    static Transform Buscar(Scene escena, string nombre)
    {
        foreach (GameObject r in escena.GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                if (t.name == nombre) return t;
        return null;
    }

    static void Borrar(Scene escena, string nombre)
    {
        foreach (GameObject r in escena.GetRootGameObjects())
            if (r.name == nombre) UnityEngine.Object.DestroyImmediate(r);
    }

    static float Suelo(Vector3 p, float porDefecto)
    {
        RaycastHit hit;
        if (Physics.Raycast(p + Vector3.up * 25f, Vector3.down, out hit, 80f, 1 << Entorno, QueryTriggerInteraction.Ignore))
            return hit.point.y;
        return porDefecto;
    }

    // ------------------------------------------------------------------ circulo de salida
    static Renderer CrearCirculo(Vector3 arco, float radio)
    {
        float y0 = Suelo(arco, arco.y);
        Vector3 centro = new Vector3(arco.x, y0, arco.z);
        const int anillos = 12, lados = 72;
        var vs = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        vs.Add(new Vector3(0f, 0.08f, 0f));
        uvs.Add(new Vector2(0f, 0.5f));
        for (int a = 1; a <= anillos; a++)
        {
            float r = radio * a / anillos;
            for (int l = 0; l < lados; l++)
            {
                float ang = l * Mathf.PI * 2f / lados;
                Vector3 w = centro + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                vs.Add(new Vector3(w.x - centro.x, Suelo(w, y0) + 0.08f - y0, w.z - centro.z));
                uvs.Add(new Vector2((float)a / anillos, 0.5f));
            }
        }
        for (int l = 0; l < lados; l++)
        {
            int b = 1 + l, n = 1 + (l + 1) % lados;
            tris.Add(0); tris.Add(n); tris.Add(b);
        }
        for (int a = 1; a < anillos; a++)
            for (int l = 0; l < lados; l++)
            {
                int i0 = 1 + (a - 1) * lados + l, i1 = 1 + (a - 1) * lados + (l + 1) % lados;
                int o0 = i0 + lados, o1 = i1 + lados;
                tris.Add(i0); tris.Add(i1); tris.Add(o1);
                tris.Add(i0); tris.Add(o1); tris.Add(o0);
            }
        var m = new Mesh { name = "CirculoSalida" };
        m.SetVertices(vs);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        string rm = Carpeta + "/CirculoSalida.asset";
        if (AssetDatabase.LoadMainAssetAtPath(rm) != null) AssetDatabase.DeleteAsset(rm);
        AssetDatabase.CreateAsset(m, rm);

        var go = new GameObject("Circulo de salida");
        go.transform.position = centro;
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = MaterialCirculo();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return mr;
    }

    // textura radial: relleno suave y borde marcado (u = distancia al centro / radio)
    static Material MaterialCirculo()
    {
        string rt = Carpeta + "/CirculoSalida.png";
        var t = new Texture2D(256, 4, TextureFormat.RGBA32, false);
        for (int x = 0; x < 256; x++)
        {
            float u = x / 255f;
            float a = u < 0.88f ? 0.3f : (u < 0.93f ? Mathf.Lerp(0.3f, 0.95f, (u - 0.88f) / 0.05f) : 0.95f);
            if (u > 0.985f) a *= (1f - u) / 0.015f;
            for (int y = 0; y < 4; y++) t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        File.WriteAllBytes(rt, t.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(t);
        Texture2D tex = Textura(rt, true);
        var mat = CrearMat(Carpeta + "/CirculoSalida.mat", "Sprites/Default");
        mat.mainTexture = tex;
        mat.color = new Color(1f, 0.12f, 0.08f, 1f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Texture2D Textura(string ruta, bool clamp)
    {
        AssetDatabase.ImportAsset(ruta, ImportAssetOptions.ForceUpdate);
        var imp = AssetImporter.GetAtPath(ruta) as TextureImporter;
        if (imp != null)
        {
            imp.textureType = TextureImporterType.Default;
            imp.alphaIsTransparency = true;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.mipmapEnabled = !clamp;
            imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            imp.maxTextureSize = 2048;
            imp.SaveAndReimport();
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
        if (tex == null) throw new Exception("No se ha importado " + ruta);
        return tex;
    }

    static Material CrearMat(string ruta, string shader)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        Shader s = Shader.Find(shader);
        if (s == null) throw new Exception("No encuentro el shader " + shader);
        if (mat == null)
        {
            mat = new Material(s);
            AssetDatabase.CreateAsset(mat, ruta);
        }
        mat.shader = s;
        return mat;
    }

    static Material MaterialCara()
    {
        var mat = CrearMat(CarpetaMonedas + "/MonedaCara.mat", "Unlit/Texture");
        mat.mainTexture = Textura(CarpetaMonedas + "/IconoInfo.png", true);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material MaterialCanto()
    {
        var mat = CrearMat(CarpetaMonedas + "/MonedaCanto.mat", "Standard");
        mat.color = new Color(0f, 63f / 255f, 192f / 255f);
        mat.SetFloat("_Metallic", 0.5f);
        mat.SetFloat("_Glossiness", 0.75f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ------------------------------------------------------------------ UI
    static GameObject Panel(Transform padre, string nombre, float w, float h, Material ui, Color fondo)
    {
        var go = new GameObject(nombre, typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        go.transform.SetParent(padre, false);
        go.layer = 0;
        var cv = go.GetComponent<Canvas>();
        cv.renderMode = RenderMode.WorldSpace;
        cv.sortingOrder = 20;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(w, h);
        rt.localScale = Vector3.one * 0.001f;
        go.AddComponent<VRCUiShape>();
        var bc = go.GetComponent<BoxCollider>();
        if (bc == null) bc = go.AddComponent<BoxCollider>();
        bc.size = new Vector3(w, h, 20f);
        bc.isTrigger = true;
        Imagen(go.transform, "Fondo", 0f, 0f, 1f, 1f, fondo, ui, false);
        return go;
    }

    static RectTransform Hijo(Transform padre, string nombre, float x0, float y0, float x1, float y1, params Type[] comps)
    {
        var tipos = new List<Type> { typeof(RectTransform) };
        tipos.AddRange(comps);
        var go = new GameObject(nombre, tipos.ToArray());
        go.transform.SetParent(padre, false);
        go.layer = padre.gameObject.layer;
        var r = (RectTransform)go.transform;
        r.anchorMin = new Vector2(x0, y0);
        r.anchorMax = new Vector2(x1, y1);
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        return r;
    }

    static Image Imagen(Transform padre, string nombre, float x0, float y0, float x1, float y1, Color color, Material ui, bool rayos)
    {
        var img = Hijo(padre, nombre, x0, y0, x1, y1, typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
        img.color = color;
        img.material = ui;
        img.raycastTarget = rayos;
        return img;
    }

    static Text Texto(Transform padre, string nombre, float x0, float y0, float x1, float y1, string texto, int tam, Color color,
                      TextAnchor alin, Material ui, Font fuente, bool negrita = false)
    {
        var t = Hijo(padre, nombre, x0, y0, x1, y1, typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
        t.font = fuente;
        t.fontSize = tam;
        t.color = color;
        t.alignment = alin;
        t.material = ui;
        t.raycastTarget = false;
        t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        if (negrita) t.fontStyle = FontStyle.Bold;
        t.text = texto;
        return t;
    }

    static Button Boton(Transform padre, string nombre, float x0, float y0, float x1, float y1, Color fondo, string texto, int tam,
                        Color colorTexto, UdonBehaviour udon, string evento, Material ui, Font fuente)
    {
        Image img = Imagen(padre, nombre, x0, y0, x1, y1, fondo, ui, true);
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var cb = b.colors;
        cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        b.colors = cb;
        UnityEventTools.AddStringPersistentListener(b.onClick, new UnityAction<string>(udon.SendCustomEvent), evento);
        if (texto != null)
        {
            Text t = Texto(img.transform, "Texto", 0.04f, 0.04f, 0.96f, 0.96f, texto, tam, colorTexto, TextAnchor.MiddleCenter, ui, fuente);
            t.verticalOverflow = VerticalWrapMode.Overflow;
        }
        return b;
    }

    static readonly Color Oscuro = new Color(0.04f, 0.06f, 0.14f, 0.92f);
    static readonly Color Rojo = new Color(0.85f, 0.15f, 0.12f, 1f);

    static void CrearMenu(Transform padre, PanelesBilbao p, UdonBehaviour udon, Material ui, Font f)
    {
        GameObject go = Panel(padre, "Menu", 1000f, 640f, ui, Oscuro);
        Texto(go.transform, "Titulo", 0.05f, 0.84f, 0.95f, 0.97f, "¿Cómo quieres jugar?", 58, Color.white, TextAnchor.MiddleCenter, ui, f, true);
        Boton(go.transform, "Modo ludico", 0.04f, 0.29f, 0.49f, 0.81f, new Color(1f, 0.8f, 0.15f, 1f),
              "<size=50><b>MODO LÚDICO</b></size>\n\nContrarreloj: quédate 5 segundos en el círculo rojo de la salida y pasa por los aros lo más rápido que puedas",
              30, new Color(0.1f, 0.08f, 0.02f), udon, "Ludico", ui, f);
        Boton(go.transform, "Modo aprendizaje", 0.51f, 0.29f, 0.96f, 0.81f, new Color(0.18f, 0.45f, 0.95f, 1f),
              "<size=50><b>MODO APRENDIZAJE</b></size>\n\nRecoge las monedas de información y descubre los lugares de Bilbao",
              30, Color.white, udon, "Aprendizaje", ui, f);
        Boton(go.transform, "Coleccion", 0.34f, 0.15f, 0.66f, 0.25f, new Color(0.25f, 0.3f, 0.45f, 1f), "COLECCIÓN DE MONEDAS", 30, Color.white,
              udon, "AbrirColeccion", ui, f);
        p.menuPie = Texto(go.transform, "Pie", 0.03f, 0.01f, 0.97f, 0.14f, "", 24, new Color(0.75f, 0.78f, 0.85f), TextAnchor.MiddleCenter, ui, f);
        p.menuCerrar = Boton(go.transform, "Cerrar", 0.92f, 0.88f, 0.985f, 0.985f, Rojo, "X", 40, Color.white, udon, "CerrarMenu", ui, f).gameObject;
        p.menu = go.transform;
        go.SetActive(false);
    }

    static void CrearFicha(Transform padre, PanelesBilbao p, UdonBehaviour udon, Material ui, Font f)
    {
        GameObject go = Panel(padre, "Ficha", 1150f, 660f, ui, Oscuro);
        // la ficha sigue a la cabeza: en ordenador el punto del centro siempre cae en ella y no se llega a la X, asi que un
        // clic en cualquier sitio la cierra (boton transparente debajo de todo; sin X, no hace falta)
        Boton(go.transform, "Clic para cerrar", 0f, 0f, 1f, 1f, new Color(0f, 0f, 0f, 0f), null, 0, Color.white, udon, "CerrarFicha", ui, f);
        p.fichaTitulo = Texto(go.transform, "Titulo", 0.03f, 0.86f, 0.9f, 0.98f, "", 52, new Color(1f, 0.85f, 0.25f), TextAnchor.MiddleLeft, ui, f, true);
        var raw = Hijo(go.transform, "Foto", 0.03f, 0.06f, 0.5f, 0.84f, typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
        raw.material = ui;
        raw.raycastTarget = false;
        p.fichaImagen = raw;
        p.fichaDatos = Texto(go.transform, "Datos", 0.53f, 0.6f, 0.97f, 0.84f, "", 28, Color.white, TextAnchor.UpperLeft, ui, f);
        p.fichaDescripcion = Texto(go.transform, "Descripcion", 0.53f, 0.06f, 0.97f, 0.58f, "", 28, new Color(0.88f, 0.9f, 0.95f), TextAnchor.UpperLeft, ui, f);
        Texto(go.transform, "Pie", 0.03f, 0.0f, 0.97f, 0.06f, "Haz clic en la ficha para cerrarla (en ordenador también con E)", 22,
              new Color(0.75f, 0.78f, 0.85f), TextAnchor.MiddleCenter, ui, f);
        p.ficha = go.transform;
        go.SetActive(false);
    }

    static void CrearColeccion(Transform padre, PanelesBilbao p, UdonBehaviour udon, Material ui, Font f)
    {
        GameObject go = Panel(padre, "Coleccion", 1100f, 720f, ui, Oscuro);
        Texto(go.transform, "Titulo", 0.05f, 0.88f, 0.9f, 0.98f, "Colección de monedas", 52, Color.white, TextAnchor.MiddleCenter, ui, f, true);
        p.coleccionCuenta = Texto(go.transform, "Cuenta", 0.05f, 0.81f, 0.95f, 0.88f, "", 30, new Color(1f, 0.85f, 0.25f), TextAnchor.MiddleCenter, ui, f);
        Boton(go.transform, "Cerrar", 0.925f, 0.88f, 0.985f, 0.985f, Rojo, "X", 40, Color.white, udon, "CerrarColeccion", ui, f);
        const int n = 8;
        var huecos = new GameObject[n];
        var imgs = new RawImage[n];
        var nombres = new Text[n];
        var bloq = new GameObject[n];
        for (int i = 0; i < n; i++)
        {
            int col = i % 4, fila = i / 4;
            float x0 = 0.03f + col * 0.2375f, y1 = fila == 0 ? 0.79f : 0.43f;
            Button b = Boton(go.transform, "Moneda " + (i + 1), x0, y1 - 0.35f, x0 + 0.22f, y1, new Color(0.12f, 0.14f, 0.22f, 1f), null, 0,
                             Color.white, udon, "Hueco" + i, ui, f);
            Transform t = b.transform;
            var raw = Hijo(t, "Foto", 0.04f, 0.26f, 0.96f, 0.96f, typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
            raw.material = ui;
            raw.raycastTarget = false;
            Text nom = Texto(t, "Nombre", 0.03f, 0.02f, 0.97f, 0.25f, "", 22, Color.white, TextAnchor.MiddleCenter, ui, f);
            var bl = Hijo(t, "Bloqueada", 0.04f, 0.26f, 0.96f, 0.96f).gameObject;
            Texto(bl.transform, "Interrogacion", 0f, 0.35f, 1f, 1f, "?", 90, new Color(0.55f, 0.55f, 0.6f), TextAnchor.MiddleCenter, ui, f, true);
            Texto(bl.transform, "Aviso", 0f, 0f, 1f, 0.35f, "Desbloquéame para verme", 20, new Color(0.7f, 0.7f, 0.75f), TextAnchor.MiddleCenter, ui, f);
            huecos[i] = b.gameObject;
            imgs[i] = raw;
            nombres[i] = nom;
            bloq[i] = bl;
        }
        Texto(go.transform, "Pie", 0.03f, 0.0f, 0.97f, 0.07f, "Pulsa una moneda encontrada para volver a ver su ficha · E: cerrar", 22,
              new Color(0.75f, 0.78f, 0.85f), TextAnchor.MiddleCenter, ui, f);
        p.hueco = huecos;
        p.huecoImagen = imgs;
        p.huecoNombre = nombres;
        p.huecoBloqueado = bloq;
        p.coleccion = go.transform;
        go.SetActive(false);
    }

    // el menu va siempre detras del coche (lo mueve PanelesBilbao cada frame; aqui se deja ya en su sitio para verlo en
    // la escena) y el punto de aparicion 1.5 m mas atras, en el suelo, mirando al menu (y al coche)
    static Transform PonerEnCoche(PanelesBilbao p, Contrarreloj c, Transform spawn)
    {
        ArcadeCarController car = c.coche != null ? c.coche : UnityEngine.Object.FindObjectOfType<ArcadeCarController>(true);
        if (car == null) throw new Exception("No encuentro el coche (ArcadeCarController)");
        Transform coche = car.body != null ? car.body.transform : car.transform;
        Vector3 cp = coche.position;
        float alto = cp.y - Suelo(cp, cp.y - 0.82f);
        if (alto < 0.3f || alto > 2f) alto = 0.82f;
        p.coche = coche;
        p.sitioEnCoche = new Vector3(0f, 1.35f - alto, -1.9f);     // parachoques trasero en z = -1.43; centro del menu a 1.35 m del suelo

        Vector3 f = coche.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.0001f) f = Vector3.forward;
        f.Normalize();
        Quaternion giro = Quaternion.LookRotation(f, Vector3.up);
        p.menu.SetPositionAndRotation(cp + giro * p.sitioEnCoche, giro);

        Vector3 pie = cp + giro * new Vector3(0f, 0f, p.sitioEnCoche.z - 1.5f);
        pie.y = Suelo(pie, cp.y - alto);
        Undo.RecordObject(spawn, "Punto de aparicion");
        spawn.SetPositionAndRotation(pie, giro);
        return coche;
    }

    // se monta solo una vez al abrir/recompilar Unity (2026-12-08: menu pegado detras del coche)
    const string ClaveAuto = "Bilbao.Juego.FichaSinX.v3";      // v1 (8-dic): menu pegado detras del coche; v2: ficha centrada

    [InitializeOnLoadMethod]
    static void Auto()
    {
        if (EditorPrefs.GetBool(ClaveAuto, false)) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(ClaveAuto, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                Auto();
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;   // cancelado: se vuelve a intentar la proxima vez
            EditorPrefs.SetBool(ClaveAuto, true);
            try { Montar(); }
            catch (Exception e) { Debug.LogError("[JuegoBilbao] No se ha podido montar: " + e); }
        };
    }
}
