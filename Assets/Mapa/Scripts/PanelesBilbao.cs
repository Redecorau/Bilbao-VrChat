// Menus del juego (version VRChat de MenuInicial, la ficha de BaldosaInformacion y AlbumMonedas del proyecto de
// Unity 6). Son paneles en el mundo, para que valgan con gafas (puntero del mando) y en ordenador (punto del centro + clic):
//   menu      "¿Cómo quieres jugar?" -> MODO LUDICO (contrarreloj) o MODO APRENDIZAJE (monedas). Va SIEMPRE pegado
//             detras del coche (coche + sitioEnCoche), siempre a la vista; el punto de aparicion esta justo delante
//   ficha     al coger una moneda: nombre, foto, datos y descripcion, con X para cerrar
//   coleccion las monedas, 4 por fila: las encontradas con su foto (pulsandolas se ve su ficha), las demas en negro
// La ficha sale en el centro de la vista y sigue a la cabeza (arriba, abajo, a los lados); se cierra con clic en
// cualquier sitio de ella o con E. Con coche, la coleccion SUSTITUYE al menu en su sitio detras del coche y al
// cerrarla (X o E) vuelve el selector de modos; sin coche se pone delante del jugador y va con el, sin saltos. Al coger una moneda el coche para en seco; en modo aprendizaje el coche va mas lento. Escritorio: E abre la coleccion; con
// gafas, el boton COLECCION del menu. Sin coche asignado, el menu vuelve a ser flotante (M lo abre). Todo es local.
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
    [Tooltip("La ficha: a cuantos metros de los ojos (menos = mas grande)")]
    public float distanciaFicha = 1.1f;
    [Tooltip("Lo rapido que la ficha alcanza la mirada al girar la cabeza")]
    public float suavizadoFicha = 15f;

    [Header("Menu pegado detras del coche")]
    public Transform coche;
    [Tooltip("Donde va el centro del menu, en el coche: x derecha, y arriba (desde el centro del chasis), z adelante")]
    public Vector3 sitioEnCoche = new Vector3(0f, 0.55f, -1.9f);
    [Tooltip("En modo aprendizaje el coche va a esta parte de su velocidad maxima (0.5 = la mitad)")]
    public float velocidadAprendizaje = 0.5f;
    [Tooltip("Latigazo al empezar a derrapar en modo ludico (el de antes, 0.45); en aprendizaje se queda el del coche de Eder")]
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
    public GameObject[] hueco;
    public RawImage[] huecoImagen;
    public Text[] huecoNombre;
    public GameObject[] huecoBloqueado;

    private int modo;                 // 0 sin elegir, 1 ludico, 2 aprendizaje
    private bool[] cogidas;
    private int fichaAbierta = -1;
    private bool volverAColeccion;

    private Transform flotante;           // el panel abierto que va con el jugador
    private bool anclaCoche;              // true: su sitio se guarda respecto al coche; false: respecto al jugador
    private Vector3 offPos;
    private Quaternion offRot;
    private Quaternion rotFicha;          // la mirada, suavizada
    private float velMax0;                // los del coche al empezar
    private float fuerza0;
    private float latigazo0;

    void Start()
    {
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
        if (raizMonedas != null) raizMonedas.SetActive(false);
        // despues del Start de la contrarreloj (que enciende la salida) y con el jugador ya dentro
        SendCustomEventDelayedSeconds("Inicio", 1f);
    }

    public void Inicio()
    {
        if (modo != 0) return;
        if (contrarreloj != null) contrarreloj.Activar(false);
        AbrirMenu();
    }

    void Update()
    {
        if (coche == null && Input.GetKeyDown(KeyCode.M))
        {
            if (Abierto(menu)) CerrarMenu();
            else AbrirMenu();
        }
        if (Input.GetKeyDown(KeyCode.E))
        {
            if (Abierto(ficha)) CerrarFicha();
            else if (Abierto(coleccion)) CerrarColeccion();
            else if (coche != null || !Abierto(menu)) AbrirColeccion();
        }
    }

    public override void PostLateUpdate()
    {
        if (coche != null) PegarAlCoche();
        Seguir();
    }

    // ------------------------------------------------------------------ coche
    ArcadeCarController Arcade() { return contrarreloj != null ? contrarreloj.coche : null; }

    Transform CocheT()
    {
        if (coche != null) return coche;
        ArcadeCarController a = Arcade();
        return a != null ? a.transform : null;
    }

    bool EnElCoche(VRCPlayerApi yo)
    {
        ArcadeCarController a = Arcade();
        return a != null && a.syncedDriverPlayerId == yo.playerId;
    }

    // solo el giro horizontal del coche (aunque se incline)
    Quaternion Giro(Transform t)
    {
        Vector3 f = t.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.0001f) f = Vector3.forward;
        f.Normalize();
        return Quaternion.LookRotation(f, Vector3.up);
    }

    void Velocidad(bool lento)
    {
        ArcadeCarController a = Arcade();
        if (a == null || velMax0 <= 0f) return;
        a.maximumSpeed = lento ? velMax0 * velocidadAprendizaje : velMax0;
        a.engineForce = lento ? fuerza0 * Mathf.Lerp(velocidadAprendizaje, 1f, 0.4f) : fuerza0;
        a.driftEntryKick = lento ? latigazo0 : latigazoDerrapeLudico;
    }

    // ------------------------------------------------------------------ colocar los paneles
    // al abrirse se ponen delante de la cabeza y se guarda donde quedan respecto al jugador (o al coche si va en el);
    // cada frame se vuelven a poner ahi, asi van a la vez que el jugador en vez de quedarse atras y saltar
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
        if (flotante == null) return;
        if (!flotante.gameObject.activeSelf)
        {
            flotante = null;
            return;
        }
        VRCPlayerApi yo = Networking.LocalPlayer;
        if (yo == null) return;
        if (flotante == ficha)
        {
            // pegada a la mirada: va con la cabeza sin retraso y gira con ella un pelin suavizado
            VRCPlayerApi.TrackingData t = yo.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            rotFicha = Quaternion.Slerp(rotFicha, t.rotation, 1f - Mathf.Exp(-suavizadoFicha * Time.deltaTime));
            ficha.position = t.position + rotFicha * new Vector3(0f, 0f, distanciaFicha);
            ficha.rotation = rotFicha;
            return;
        }
        Transform c = CocheT();
        if ((c != null && EnElCoche(yo)) != anclaCoche) Guardar(flotante, yo);   // ha subido o bajado del coche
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
        if (p == null) return;
        VRCPlayerApi yo = Networking.LocalPlayer;
        if (yo != null)
        {
            VRCPlayerApi.TrackingData t = yo.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            Vector3 f = t.rotation * Vector3.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 0.0001f) f = Vector3.forward;
            f.Normalize();
            if (p == ficha)
            {
                rotFicha = t.rotation;
                p.position = t.position + rotFicha * new Vector3(0f, 0f, distanciaFicha);
                p.rotation = rotFicha;
                flotante = p;
            }
            else
            {
                p.position = t.position + f * distancia + Vector3.down * bajada;
                p.rotation = Quaternion.LookRotation(f, Vector3.up);
                Guardar(p, yo);
            }
        }
        p.gameObject.SetActive(true);
    }

    // el menu detras del coche, de pie aunque el coche se incline, mirando hacia donde mira el coche
    // (o la coleccion, que ocupa su sitio mientras esta abierta)
    void PegarAlCoche()
    {
        Transform p = Abierto(coleccion) ? coleccion : menu;
        if (p == null || !p.gameObject.activeSelf) return;
        Quaternion giro = Giro(coche);
        p.position = coche.position + giro * sitioEnCoche;
        p.rotation = giro;
    }

    bool Abierto(Transform p) { return p != null && p.gameObject.activeSelf; }

    void Cerrar(Transform p) { if (p != null) p.gameObject.SetActive(false); }

    // ------------------------------------------------------------------ menu
    public void AbrirMenu()
    {
        Cerrar(coleccion);
        Cerrar(ficha);
        fichaAbierta = -1;
        volverAColeccion = false;
        Pie();
        if (menuCerrar != null) menuCerrar.SetActive(coche == null && modo != 0);
        if (coche != null)
        {
            menu.gameObject.SetActive(true);
            PegarAlCoche();
        }
        else Colocar(menu);
    }

    void Pie()
    {
        if (menuPie == null) return;
        if (coche != null)
            menuPie.text = (modo == 0 ? "Elige un modo" : (modo == 1 ? "Ahora: <b>MODO LÚDICO</b>" : "Ahora: <b>MODO APRENDIZAJE</b>")) +
                           " · Este menú va siempre detrás del coche: vuelve aquí para cambiar\nEn ordenador, E abre tu colección de monedas";
        else
            menuPie.text = modo == 0
                ? "En ordenador: M vuelve a este menú · E abre tu colección de monedas"
                : "Elige el mismo modo para seguir donde estabas · M: este menú · E: colección";
    }

    public void CerrarMenu()
    {
        if (coche != null) return;         // pegado al coche: siempre a la vista
        if (modo != 0) Cerrar(menu);       // la primera vez hay que elegir
    }

    void QuitarMenu()
    {
        if (coche == null) Cerrar(menu);
        else Pie();
    }

    public void Ludico()
    {
        if (modo != 1)
        {
            modo = 1;
            if (contrarreloj != null) contrarreloj.Activar(true);
            Velocidad(false);
            if (raizMonedas != null) raizMonedas.SetActive(false);
        }
        QuitarMenu();
    }

    public void Aprendizaje()
    {
        if (modo != 2)
        {
            modo = 2;
            if (contrarreloj != null) contrarreloj.Activar(false);
            if (raizMonedas != null) raizMonedas.SetActive(true);
            Velocidad(true);
        }
        QuitarMenu();
    }

    // ------------------------------------------------------------------ ficha
    public void MonedaCogida(MonedaInformacion m)
    {
        // el coche para en seco (si lo conduce este jugador)
        ArcadeCarController a = Arcade();
        VRCPlayerApi yo = Networking.LocalPlayer;
        if (a != null && yo != null && a.syncedDriverPlayerId == yo.playerId) a.Frenar();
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
        MonedaInformacion m = monedas[i];
        fichaAbierta = i;
        if (fichaTitulo != null) fichaTitulo.text = m.nombreLugar;
        if (fichaDatos != null)
            fichaDatos.text = "<b>Ubicación:</b> " + m.ubicacion + "\n<b>Año:</b> " + m.anio + "\n<b>Arquitecto:</b> " + m.arquitecto;
        if (fichaDescripcion != null) fichaDescripcion.text = m.descripcion;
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

    // ------------------------------------------------------------------ coleccion
    public void AbrirColeccion()
    {
        int n = 0;
        for (int i = 0; i < hueco.Length; i++)
        {
            bool hay = i < monedas.Length;
            hueco[i].SetActive(hay);
            if (!hay) continue;
            bool c = cogidas[i];
            if (c) n++;
            huecoImagen[i].texture = monedas[i].imagen;
            Recortar(huecoImagen[i], monedas[i].imagen, 1.33f);
            huecoImagen[i].color = c ? Color.white : Color.black;
            huecoNombre[i].text = monedas[i].nombreLugar;
            huecoNombre[i].color = c ? Color.white : new Color(0.6f, 0.6f, 0.6f);
            huecoBloqueado[i].SetActive(!c);
        }
        if (coleccionCuenta != null) coleccionCuenta.text = "Encontradas: " + n + " / " + monedas.Length;
        Cerrar(ficha);
        if (coche != null)
        {
            // en el sitio del menu, detras del coche: el menu se quita mientras tanto
            Cerrar(menu);
            if (flotante == coleccion) flotante = null;
            coleccion.gameObject.SetActive(true);
            PegarAlCoche();
        }
        else
        {
            Cerrar(menu);
            Colocar(coleccion);
        }
    }

    public void CerrarColeccion()
    {
        Cerrar(coleccion);
        if (coche != null) AbrirMenu();    // vuelve el selector de modos
    }

    void Hueco(int i)
    {
        if (i >= monedas.Length || !cogidas[i]) return;
        volverAColeccion = true;
        VerFicha(i);
    }

    public void Hueco0() { Hueco(0); }
    public void Hueco1() { Hueco(1); }
    public void Hueco2() { Hueco(2); }
    public void Hueco3() { Hueco(3); }
    public void Hueco4() { Hueco(4); }
    public void Hueco5() { Hueco(5); }
    public void Hueco6() { Hueco(6); }
    public void Hueco7() { Hueco(7); }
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
    public void Hueco22() { Hueco(22); }
    public void Hueco23() { Hueco(23); }


    // la foto entera dentro de su hueco, sin recortar ni deformar (si no casa, queda fondo arriba y abajo o a los lados)
    void Encajar(RawImage img, Texture t)
    {
        if (img == null || t == null) return;
        img.uvRect = new Rect(0f, 0f, 1f, 1f);
        RectTransform rt = img.GetComponent<RectTransform>();
        RectTransform padre = rt.parent.GetComponent<RectTransform>();
        if (padre == null) return;
        float W = padre.rect.width * (rt.anchorMax.x - rt.anchorMin.x);
        float H = padre.rect.height * (rt.anchorMax.y - rt.anchorMin.y);
        float a = (float)t.width / Mathf.Max(1, t.height);
        float w = W, h = W / a;
        if (h > H) { h = H; w = H * a; }
        rt.sizeDelta = new Vector2(w - W, h - H);
    }

    // la foto llena el hueco sin deformarse (se recorta lo que sobra): miniaturas de la coleccion
    void Recortar(RawImage img, Texture t, float aspectoHueco)
    {
        if (img == null || t == null) return;
        float a = (float)t.width / Mathf.Max(1, t.height);
        if (a > aspectoHueco)
        {
            float w = aspectoHueco / a;
            img.uvRect = new Rect((1f - w) * 0.5f, 0f, w, 1f);
        }
        else
        {
            float h = a / aspectoHueco;
            img.uvRect = new Rect(0f, (1f - h) * 0.5f, 1f, h);
        }
    }
}
