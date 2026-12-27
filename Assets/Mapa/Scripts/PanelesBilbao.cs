
// Menus del juego (version VRChat de MenuInicial, la ficha de BaldosaInformacion y AlbumMonedas).
// Son paneles en el mundo, para que valgan con gafas y en ordenador.
//
// menu      "¿Cómo quieres jugar?" -> MODO LUDICO o MODO APRENDIZAJE.
// ficha     al coger una moneda: nombre, foto, datos y descripcion.
// coleccion las monedas, 4 por fila y 2 filas: 8 espacios que muestran distintas paginas.
//
// La coleccion tiene paginacion: 8 monedas por pagina.
// Las monedas fisicas del mapa NO se desactivan al cambiar de pagina.
// Todo es local.

using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class PanelesBilbao : UdonSharpBehaviour
{
    public Contrarreloj contrarreloj;
    public GameObject raizMonedas;
    public MonedaInformacion[] monedas;

    [Header("Paneles (canvas en el mundo)")]
    public Transform menu;
    public Transform ficha;
    public Transform coleccion;

    public float distancia = 1.4f;
    public float bajada = 0.15f;

    [Tooltip("La ficha: a cuantos metros de los ojos")]
    public float distanciaFicha = 1.1f;

    [Tooltip("Lo rapido que la ficha alcanza la mirada al girar la cabeza")]
    public float suavizadoFicha = 15f;

    [Header("Menu pegado detras del coche")]
    public Transform coche;

    [Tooltip("Donde va el centro del menu, en el coche")]
    public Vector3 sitioEnCoche = new Vector3(0f, 0.55f, -1.9f);

    [Tooltip("En modo aprendizaje el coche va a esta parte de su velocidad maxima")]
    public float velocidadAprendizaje = 0.5f;

    [Tooltip("Latigazo al empezar a derrapar en modo ludico")]
    public float latigazoDerrapeLudico = 0.45f;

    [Header("Menu")]
    public Text menuPie;
    public GameObject menuCerrar;

    [Header("Ficha")]
    public Text fichaTitulo;
    public Text fichaDatos;
    public Text fichaDescripcion;
    public RawImage fichaImagen;

    [Header("Coleccion")]
    public Text coleccionCuenta;

    // Estos arrays contienen los espacios visuales del album.
    // Se pueden dejar 22 referencias, pero solo se utilizan los primeros 8.
    public GameObject[] hueco;
    public RawImage[] huecoImagen;
    public Text[] huecoNombre;
    public GameObject[] huecoBloqueado;

    [Header("Paginacion de la coleccion")]
    public Text coleccionPagina;
    public GameObject botonAnterior;
    public GameObject botonSiguiente;

    private const int MONEDAS_POR_PAGINA = 8;
    private int paginaActual = 0;

    private int modo;
    private bool[] cogidas;
    private int fichaAbierta = -1;
    private bool volverAColeccion;

    private Transform flotante;
    private bool anclaCoche;
    private Vector3 offPos;
    private Quaternion offRot;
    private Quaternion rotFicha;

    private float velMax0;
    private float fuerza0;
    private float latigazo0;

    void Start()
    {
        if (monedas == null)
        {
            Debug.LogError("PanelesBilbao: no has asignado el array de monedas.");
            return;
        }

        cogidas = new bool[monedas.Length];

        ArcadeCarController a = Arcade();

        if (a != null)
        {
            velMax0 = a.maximumSpeed;
            fuerza0 = a.engineForce;
            latigazo0 = a.driftEntryKick;
        }

        Cerrar(menu);
        Cerrar(ficha);
        Cerrar(coleccion);

        // Importante: esto controla las monedas fisicas del mapa.
        // No se modifica al cambiar de pagina en la coleccion.
        if (raizMonedas != null)
            raizMonedas.SetActive(false);

        SendCustomEventDelayedSeconds("Inicio", 1f);
    }

    public void Inicio()
    {
        if (modo != 0) return;

        if (contrarreloj != null)
            contrarreloj.Activar(false);

        AbrirMenu();
    }

    void Update()
    {
        if (coche == null && Input.GetKeyDown(KeyCode.M))
        {
            if (Abierto(menu))
                CerrarMenu();
            else
                AbrirMenu();
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            if (Abierto(ficha))
                CerrarFicha();
            else if (Abierto(coleccion))
                CerrarColeccion();
            else if (coche != null || !Abierto(menu))
                AbrirColeccion();
        }

        // Cambiar de pagina con las flechas del teclado.
        // Solo funcionan mientras la coleccion esta abierta.
        if (Abierto(coleccion))
        {
            if (Input.GetKeyDown(KeyCode.LeftArrow))
                AnteriorPagina();

            if (Input.GetKeyDown(KeyCode.RightArrow))
                SiguientePagina();
        }
    }

    public override void PostLateUpdate()
    {
        if (coche != null)
            PegarAlCoche();

        Seguir();
    }

    // ------------------------------------------------------------
    // COCHE

    ArcadeCarController Arcade()
    {
        return contrarreloj != null ? contrarreloj.coche : null;
    }

    Transform CocheT()
    {
        if (coche != null)
            return coche;

        ArcadeCarController a = Arcade();

        return a != null ? a.transform : null;
    }

    bool EnElCoche(VRCPlayerApi yo)
    {
        ArcadeCarController a = Arcade();

        return a != null && a.syncedDriverPlayerId == yo.playerId;
    }

    Quaternion Giro(Transform t)
    {
        Vector3 f = t.forward;
        f.y = 0f;

        if (f.sqrMagnitude < 0.0001f)
            f = Vector3.forward;

        f.Normalize();

        return Quaternion.LookRotation(f, Vector3.up);
    }

    void Velocidad(bool lento)
    {
        ArcadeCarController a = Arcade();

        if (a == null || velMax0 <= 0f)
            return;

        a.maximumSpeed = lento ? velMax0 * velocidadAprendizaje : velMax0;

        a.engineForce = lento
            ? fuerza0 * Mathf.Lerp(velocidadAprendizaje, 1f, 0.4f)
            : fuerza0;

        a.driftEntryKick = lento ? latigazo0 : latigazoDerrapeLudico;
    }

    // ------------------------------------------------------------
    // COLOCAR LOS PANELES

    void Guardar(Transform p, VRCPlayerApi yo)
    {
        flotante = p;

        Transform c = CocheT();

        anclaCoche = c != null && EnElCoche(yo);

        if (anclaCoche)
        {
            Quaternion inv = Quaternion.Inverse(Giro(c));

            offPos = inv * (p.position - c.position);
            offRot = inv * p.rotation;
        }
        else
        {
            offPos = p.position - yo.GetPosition();
            offRot = p.rotation;
        }
    }

    void Seguir()
    {
        if (flotante == null)
            return;

        if (!flotante.gameObject.activeSelf)
        {
            flotante = null;
            return;
        }

        VRCPlayerApi yo = Networking.LocalPlayer;

        if (yo == null)
            return;

        if (flotante == ficha)
        {
            VRCPlayerApi.TrackingData t =
                yo.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);

            rotFicha = Quaternion.Slerp(
                rotFicha,
                t.rotation,
                1f - Mathf.Exp(-suavizadoFicha * Time.deltaTime)
            );

            ficha.position =
                t.position + rotFicha * new Vector3(0f, 0f, distanciaFicha);

            ficha.rotation = rotFicha;

            return;
        }

        Transform c = CocheT();

        if ((c != null && EnElCoche(yo)) != anclaCoche)
            Guardar(flotante, yo);

        if (anclaCoche)
        {
            Quaternion g = Giro(c);

            flotante.position = c.position + g * offPos;
            flotante.rotation = g * offRot;
        }
        else
        {
            flotante.position = yo.GetPosition() + offPos;
            flotante.rotation = offRot;
        }
    }

    void Colocar(Transform p)
    {
        if (p == null)
            return;

        VRCPlayerApi yo = Networking.LocalPlayer;

        if (yo != null)
        {
            VRCPlayerApi.TrackingData t =
                yo.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);

            Vector3 f = t.rotation * Vector3.forward;
            f.y = 0f;

            if (f.sqrMagnitude < 0.0001f)
                f = Vector3.forward;

            f.Normalize();

            if (p == ficha)
            {
                rotFicha = t.rotation;

                p.position =
                    t.position + rotFicha * new Vector3(0f, 0f, distanciaFicha);

                p.rotation = rotFicha;
                flotante = p;
            }
            else
            {
                p.position =
                    t.position + f * distancia + Vector3.down * bajada;

                p.rotation = Quaternion.LookRotation(f, Vector3.up);

                Guardar(p, yo);
            }
        }

        p.gameObject.SetActive(true);
    }

    void PegarAlCoche()
    {
        Transform p = Abierto(coleccion) ? coleccion : menu;

        if (p == null || !p.gameObject.activeSelf)
            return;

        Quaternion giro = Giro(coche);

        p.position = coche.position + giro * sitioEnCoche;
        p.rotation = giro;
    }

    bool Abierto(Transform p)
    {
        return p != null && p.gameObject.activeSelf;
    }

    void Cerrar(Transform p)
    {
        if (p != null)
            p.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------
    // MENU

    public void AbrirMenu()
    {
        Cerrar(coleccion);
        Cerrar(ficha);

        fichaAbierta = -1;
        volverAColeccion = false;

        Pie();

        if (menuCerrar != null)
            menuCerrar.SetActive(coche == null && modo != 0);

        if (coche != null)
        {
            menu.gameObject.SetActive(true);
            PegarAlCoche();
        }
        else
        {
            Colocar(menu);
        }
    }

    void Pie()
    {
        if (menuPie == null)
            return;

        if (coche != null)
        {
            menuPie.text =
                (modo == 0
                    ? "Elige un modo"
                    : (modo == 1
                        ? "Ahora: <b>MODO LÚDICO</b>"
                        : "Ahora: <b>MODO APRENDIZAJE</b>"))
                + " · Este menú va siempre detrás del coche: vuelve aquí para cambiar\n"
                + "En ordenador, E abre tu colección de monedas";
        }
        else
        {
            menuPie.text = modo == 0
                ? "En ordenador: M vuelve a este menú · E abre tu colección de monedas"
                : "Elige el mismo modo para seguir donde estabas · M: este menú · E: colección";
        }
    }

    public void CerrarMenu()
    {
        if (coche != null)
            return;

        if (modo != 0)
            Cerrar(menu);
    }

    void QuitarMenu()
    {
        if (coche == null)
            Cerrar(menu);
        else
            Pie();
    }

    public void Ludico()
    {
        if (modo != 1)
        {
            modo = 1;

            if (contrarreloj != null)
                contrarreloj.Activar(true);

            Velocidad(false);

            if (raizMonedas != null)
                raizMonedas.SetActive(false);
        }

        QuitarMenu();
    }

    public void Aprendizaje()
    {
        if (modo != 2)
        {
            modo = 2;

            if (contrarreloj != null)
                contrarreloj.Activar(false);

            // Activa las monedas fisicas del mapa.
            if (raizMonedas != null)
                raizMonedas.SetActive(true);

            Velocidad(true);
        }

        QuitarMenu();
    }

    // ------------------------------------------------------------
    // FICHA

    public void MonedaCogida(MonedaInformacion m)
    {
        ArcadeCarController a = Arcade();
        VRCPlayerApi yo = Networking.LocalPlayer;

        if (a != null && yo != null &&
            a.syncedDriverPlayerId == yo.playerId)
        {
            a.Frenar();
        }

        for (int i = 0; i < monedas.Length; i++)
        {
            if (monedas[i] == m)
            {
                cogidas[i] = true;
                volverAColeccion = false;

                VerFicha(i);

                return;
            }
        }
    }

    void VerFicha(int i)
    {
        if (i < 0 || i >= monedas.Length)
            return;

        MonedaInformacion m = monedas[i];

        if (m == null)
            return;

        fichaAbierta = i;

        if (fichaTitulo != null)
            fichaTitulo.text = m.nombreLugar;

        if (fichaDatos != null)
        {
            fichaDatos.text =
                "<b>Ubicación:</b> " + m.ubicacion +
                "\n<b>Año:</b> " + m.anio +
                "\n<b>Arquitecto:</b> " + m.arquitecto;
        }

        if (fichaDescripcion != null)
            fichaDescripcion.text = m.descripcion;

        if (fichaImagen != null)
        {
            fichaImagen.texture = m.imagen;
            Encajar(fichaImagen, m.imagen);
        }

        if (coche == null)
        {
            Cerrar(menu);
            Cerrar(coleccion);
        }

        Colocar(ficha);
    }

    public void CerrarFicha()
    {
        fichaAbierta = -1;

        Cerrar(ficha);

        if (volverAColeccion)
        {
            volverAColeccion = false;
            AbrirColeccion();
        }
    }

    // ------------------------------------------------------------
    // COLECCION Y PAGINACION

    public void AbrirColeccion()
    {
        // Actualiza las 8 casillas de la pagina actual.
        ActualizarColeccion();

        Cerrar(ficha);

        if (coche != null)
        {
            Cerrar(menu);

            if (flotante == coleccion)
                flotante = null;

            coleccion.gameObject.SetActive(true);

            PegarAlCoche();
        }
        else
        {
            Cerrar(menu);
            Colocar(coleccion);
        }
    }

    void ActualizarColeccion()
    {
        if (monedas == null || cogidas == null)
            return;

        int encontradas = 0;

        // Cuenta TODAS las monedas encontradas, no solo las de esta pagina.
        for (int i = 0; i < monedas.Length; i++)
        {
            if (cogidas[i])
                encontradas++;
        }

        int totalPaginas = Mathf.Max(
            1,
            Mathf.CeilToInt((float)monedas.Length / MONEDAS_POR_PAGINA)
        );

        paginaActual = Mathf.Clamp(paginaActual, 0, totalPaginas - 1);

        int inicio = paginaActual * MONEDAS_POR_PAGINA;

        // Solo se utilizan los primeros 8 espacios visuales.
        int espacios = hueco != null
            ? Mathf.Min(MONEDAS_POR_PAGINA, hueco.Length)
            : 0;

        for (int i = 0; i < espacios; i++)
        {
            int indiceMoneda = inicio + i;

            bool hayMoneda = indiceMoneda < monedas.Length;

            if (hueco[i] != null)
                hueco[i].SetActive(hayMoneda);

            if (!hayMoneda)
                continue;

            MonedaInformacion m = monedas[indiceMoneda];

            if (m == null)
                continue;

            bool encontrada = cogidas[indiceMoneda];

            if (huecoImagen != null && i < huecoImagen.Length &&
                huecoImagen[i] != null)
            {
                huecoImagen[i].texture = m.imagen;

                Recortar(huecoImagen[i], m.imagen, 1.33f);

                huecoImagen[i].color =
                    encontrada ? Color.white : Color.black;
            }

            if (huecoNombre != null && i < huecoNombre.Length &&
                huecoNombre[i] != null)
            {
                huecoNombre[i].text = m.nombreLugar;

                huecoNombre[i].color = encontrada
                    ? Color.white
                    : new Color(0.6f, 0.6f, 0.6f);
            }

            if (huecoBloqueado != null &&
                i < huecoBloqueado.Length &&
                huecoBloqueado[i] != null)
            {
                huecoBloqueado[i].SetActive(!encontrada);
            }
        }

        // Si hay 22 objetos en el array, oculta los espacios sobrantes.
        // Esto NO afecta a las monedas fisicas del mapa.
        if (hueco != null)
        {
            for (int i = MONEDAS_POR_PAGINA; i < hueco.Length; i++)
            {
                if (hueco[i] != null)
                    hueco[i].SetActive(false);
            }
        }

        // Contador global de monedas encontradas.
        if (coleccionCuenta != null)
        {
            coleccionCuenta.text =
                "Encontradas: " + encontradas + " / " + monedas.Length;
        }

        // Texto de pagina.
        if (coleccionPagina != null)
        {
            coleccionPagina.text =
                "Página " + (paginaActual + 1) + " / " + totalPaginas;
        }

        // Boton anterior: solo aparece si no estamos en la primera pagina.
        if (botonAnterior != null)
            botonAnterior.SetActive(paginaActual > 0);

        // Boton siguiente: solo aparece si quedan mas paginas.
        if (botonSiguiente != null)
            botonSiguiente.SetActive(paginaActual < totalPaginas - 1);
    }

    public void SiguientePagina()
    {
        if (monedas == null)
            return;

        int totalPaginas = Mathf.Max(
            1,
            Mathf.CeilToInt((float)monedas.Length / MONEDAS_POR_PAGINA)
        );

        if (paginaActual < totalPaginas - 1)
        {
            paginaActual++;
            ActualizarColeccion();
        }
    }

    public void AnteriorPagina()
    {
        if (paginaActual > 0)
        {
            paginaActual--;
            ActualizarColeccion();
        }
    }

    public void CerrarColeccion()
    {
        Cerrar(coleccion);

        if (coche != null)
            AbrirMenu();
    }

    // ------------------------------------------------------------
    // BOTONES DE LAS 8 CASILLAS VISIBLES

    void Hueco(int i)
    {
        if (i < 0 || i >= MONEDAS_POR_PAGINA)
            return;

        int indiceReal = paginaActual * MONEDAS_POR_PAGINA + i;

        if (indiceReal >= monedas.Length)
            return;

        if (!cogidas[indiceReal])
            return;

        volverAColeccion = true;

        VerFicha(indiceReal);
    }

    public void Hueco0() { Hueco(0); }
    public void Hueco1() { Hueco(1); }
    public void Hueco2() { Hueco(2); }
    public void Hueco3() { Hueco(3); }
    public void Hueco4() { Hueco(4); }
    public void Hueco5() { Hueco(5); }
    public void Hueco6() { Hueco(6); }
    public void Hueco7() { Hueco(7); }

    // Se conservan por compatibilidad con los botones antiguos.
    // La coleccion paginada utiliza solamente Hueco0 a Hueco7.
    public void Hueco8() { Hueco(8); }
    public void Hueco9() { Hueco(9); }
    public void Hueco10() { Hueco(10); }
    public void Hueco11() { Hueco(11); }
    public void Hueco12() { Hueco(12); }
    public void Hueco13() { Hueco(13); }
    public void Hueco14() { Hueco(14); }
    public void Hueco15() { Hueco(15); }
    public void Hueco16() { Hueco(16); }
    public void Hueco17() { Hueco(17); }
    public void Hueco18() { Hueco(18); }
    public void Hueco19() { Hueco(19); }
    public void Hueco20() { Hueco(20); }
    public void Hueco21() { Hueco(21); }

    // ------------------------------------------------------------
    // IMAGENES

    // La foto entera dentro de su hueco, sin deformarla.
    void Encajar(RawImage img, Texture t)
    {
        if (img == null || t == null)
            return;

        img.uvRect = new Rect(0f, 0f, 1f, 1f);

        RectTransform rt = img.GetComponent<RectTransform>();
        RectTransform padre = rt.parent.GetComponent<RectTransform>();

        if (padre == null)
            return;

        float W = padre.rect.width *
            (rt.anchorMax.x - rt.anchorMin.x);

        float H = padre.rect.height *
            (rt.anchorMax.y - rt.anchorMin.y);

        float a = (float)t.width / Mathf.Max(1, t.height);

        float w = W;
        float h = W / a;

        if (h > H)
        {
            h = H;
            w = H * a;
        }

        rt.sizeDelta = new Vector2(w - W, h - H);
    }

    // La foto llena el hueco sin deformarse.
    void Recortar(RawImage img, Texture t, float aspectoHueco)
    {
        if (img == null || t == null)
            return;

        float a = (float)t.width / Mathf.Max(1, t.height);

        if (a > aspectoHueco)
        {
            float w = aspectoHueco / a;

            img.uvRect = new Rect(
                (1f - w) * 0.5f,
                0f,
                w,
                1f
            );
        }
        else
        {
            float h = a / aspectoHueco;

            img.uvRect = new Rect(
                0f,
                (1f - h) * 0.5f,
                1f,
                h
            );
        }
    }
}
