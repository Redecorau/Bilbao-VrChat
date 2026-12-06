
// Contrarreloj por Bilbao: version VRChat (UdonSharp) de la contrarreloj del proyecto de Unity 6.
// Cada jugador corre la suya (no se sincroniza nada) y solo cuenta mientras conduce el coche.
//
// 'recorrido' es el objeto "Contrarreloj" del mapa; sus hijos son el recorrido, en orden:
//   "PuntoDeSalida"  donde se deja el coche con la tecla T
//   "Salida"         arco de salida: al cruzarlo arranca el cronometro y la musica
//   "Arco 01"...     arcos guia del camino (se ven solo los 'arcosVisibles' siguientes)
//   "Meta"           arco de meta: al cruzarlo se para el cronometro
// Los arcos se pueden mover, girar, duplicar o borrar en el prefab del mapa: el radio del arco es su
// escala y se cruza en el sentido de su eje Z (flecha azul). Al pasar por cada arco suena el "turin".
// El mejor tiempo lo guarda VRChat para cada jugador. Teclas (escritorio): T = coche a la salida.
//
// MODO EXPLORACION:
// Se puede activar desde el objeto PuntoExplorar.
// Al activarlo se ocultan los arcos y se desactiva la contrarreloj.
// El coche sigue funcionando con el mismo ArcadeCarController.

using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDK3.Persistence;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class Contrarreloj : UdonSharpBehaviour
{
    [Header("Recorrido y coche")]
    public Transform recorrido;
    public ArcadeCarController coche;
    public int arcosVisibles = 2;
    [Tooltip("Altura del pivote del coche (centro del chasis) sobre el asfalto al dejarlo en la salida")]
    public float alturaCoche = 0.85f;

    [Header("Musica y sonido")]
    public AudioSource musica;
    public float volumenMusica = 0.7f;
    public float fundidoAlLlegar = 4f;
    public AudioSource sfx;
    public AudioClip sonidoArco;
    public float volumenSonido = 0.8f;

    [Header("Marcador (sigue a la cabeza)")]
    public Transform marcador;
    public Text linea1;
    public Text linea2;
    public Text linea3;
    public Vector3 marcadorDelante = new Vector3(0f, 0.3f, 1.1f);

    // estados
    private int Esperando = 0;
    private int Corriendo = 1;
    private int Terminado = 2;
    private string claveMejor = "Contrarreloj.Mejor";

    private Transform puntoSalida;
    private Transform salida;
    private Transform meta;
    private Transform[] arcos;
    private Renderer[] rendArcos;
    private Renderer rendSalida;
    private Renderer rendMeta;
    private int numArcos;

    private int estado;
    private int siguiente;
    private float t0;
    private float tiempo;
    private float mejor;
    private bool record;
    private Vector3 posAnterior;
    private bool hayPosAnterior;
    private float fundido = -1f;
    private bool conduciendo;
    private Color colorNormal;
    private Color colorMeta;

    // Modo de juego
    // false = Contrarreloj
    // true = Exploracion
    private bool modoExploracion = false;

    void Start()
    {
        colorNormal = Color.white;
        colorMeta = new Color(1f, 0.88f, 0.2f);
        LeerRecorrido();
        if (musica != null)
        {
            musica.playOnAwake = false;
            musica.loop = true;
        }
        estado = Esperando;
        MostrarArcos();
        if (marcador != null) marcador.gameObject.SetActive(false);
    }

    void LeerRecorrido()
    {
        numArcos = 0;
        if (recorrido == null) return;
        int n = recorrido.childCount;
        arcos = new Transform[n];
        rendArcos = new Renderer[n];
        for (int i = 0; i < n; i++)
        {
            Transform t = recorrido.GetChild(i);
            string nombre = t.name;
            if (nombre == "PuntoDeSalida") puntoSalida = t;
            else if (nombre == "Salida") { salida = t; rendSalida = t.GetComponent<Renderer>(); }
            else if (nombre == "Meta") { meta = t; rendMeta = t.GetComponent<Renderer>(); }
            else
            {
                Renderer r = t.GetComponent<Renderer>();
                if (r != null)
                {
                    arcos[numArcos] = t;
                    rendArcos[numArcos] = r;
                    numArcos++;
                }
            }
        }
    }

    public override void OnPlayerRestored(VRCPlayerApi player)
    {
        if (player == null || !player.isLocal) return;
        float m;
        if (PlayerData.TryGetFloat(player, claveMejor, out m)) mejor = m;
    }

    // -------------------------------------------------------------
    // CAMBIO DE MODOS
    // -------------------------------------------------------------

    // Activar modo Exploracion desde PuntoExplorar.
    public void ActivarExploracion()
    {
        modoExploracion = true;

        estado = Esperando;
        tiempo = 0f;
        siguiente = 0;
        record = false;
        hayPosAnterior = false;

        if (musica != null)
            musica.Stop();

        fundido = -1f;

        if (marcador != null)
            marcador.gameObject.SetActive(false);

        MostrarArcos();
    }

    // Activar modo Contrarreloj.
    public void ActivarContrarreloj()
    {
        modoExploracion = false;

        estado = Esperando;
        tiempo = 0f;
        siguiente = 0;
        record = false;
        hayPosAnterior = false;

        if (musica != null)
            musica.Stop();

        fundido = -1f;

        MostrarArcos();
    }

    // Consultar si el jugador esta en Exploracion.
    public bool EstaEnExploracion()
    {
        return modoExploracion;
    }

    void Update()
    {
        VRCPlayerApi yo = Networking.LocalPlayer;
        if (yo == null || coche == null) return;

        bool ahora = coche.syncedDriverPlayerId == yo.playerId;
        if (ahora != conduciendo)
        {
            conduciendo = ahora;
            hayPosAnterior = false;
        }

        if (!modoExploracion && conduciendo && Input.GetKeyDown(KeyCode.T))
            CocheALaSalida();

        if (!modoExploracion && conduciendo && salida != null && meta != null)
        {
            Vector3 p = coche.body != null ? coche.body.position : coche.transform.position;
            if (hayPosAnterior)
            {
                // la salida solo cuenta cuando se ve (antes de empezar o despues de llegar)
                if (estado != Corriendo)
                {
                    if (Cruza(salida, posAnterior, p)) Empezar();
                }
                else
                {
                    for (int j = siguiente; j < numArcos; j++)
                    {
                        if (Cruza(arcos[j], posAnterior, p))
                        {
                            MarcarPasados(j);
                            break;
                        }
                    }
                    if (Cruza(meta, posAnterior, p)) Llegar();
                }
            }
            posAnterior = p;
            hayPosAnterior = true;
        }

        if (estado == Corriendo) tiempo = Time.time - t0;

        if (fundido >= 0f && musica != null)
        {
            fundido += Time.deltaTime;
            musica.volume = volumenMusica * Mathf.Clamp01(1f - fundido / Mathf.Max(0.01f, fundidoAlLlegar));
            if (fundido >= fundidoAlLlegar)
            {
                musica.Stop();
                fundido = -1f;
            }
        }
    }

    // El coche pasa por el arco: cruza su plano (de -Z a +Z) por dentro de la boca del arco.
    bool Cruza(Transform arco, Vector3 a, Vector3 b)
    {
        if (arco == null) return false;
        Vector3 f = arco.forward;
        float s0 = Vector3.Dot(a - arco.position, f);
        float s1 = Vector3.Dot(b - arco.position, f);
        if (!(s0 < 0f && s1 >= 0f)) return false;
        Vector3 punto = Vector3.Lerp(a, b, s0 / (s0 - s1));
        Vector3 local = arco.InverseTransformPoint(punto);     // en radios del arco
        return Mathf.Abs(local.x) <= 1.15f && local.y > -0.6f && local.y < 1.3f;
    }

    void Empezar()
    {
        estado = Corriendo;
        t0 = Time.time;
        tiempo = 0f;
        record = false;
        siguiente = 0;
        fundido = -1f;
        if (musica != null && musica.clip != null)
        {
            musica.Stop();
            musica.time = 0f;
            musica.volume = volumenMusica;
            musica.Play();
        }
        Turin();
        MostrarArcos();
    }

    void MarcarPasados(int j)
    {
        siguiente = j + 1;
        Turin();
        MostrarArcos();
    }

    void Turin()
    {
        if (sfx != null && sonidoArco != null) sfx.PlayOneShot(sonidoArco, volumenSonido);
    }

    // Antes de empezar (y al llegar): solo la salida. Corriendo: los 'arcosVisibles' siguientes;
    // cuando quedan menos arcos guia que eso, tambien la meta.
    void MostrarArcos()
    {
        bool corriendo = estado == Corriendo;

        // En Exploracion se ocultan todos los arcos.
        if (modoExploracion)
        {
            if (rendSalida != null) rendSalida.enabled = false;

            for (int i = 0; i < numArcos; i++)
                if (rendArcos[i] != null)
                    rendArcos[i].enabled = false;

            if (rendMeta != null) rendMeta.enabled = false;

            return;
        }

        if (rendSalida != null) rendSalida.enabled = !corriendo;

        for (int i = 0; i < numArcos; i++)
            if (rendArcos[i] != null)
                rendArcos[i].enabled = corriendo && i >= siguiente && i < siguiente + arcosVisibles;

        if (rendMeta != null)
            rendMeta.enabled = corriendo && numArcos - siguiente < arcosVisibles;
    }

    void Llegar()
    {
        estado = Terminado;
        tiempo = Time.time - t0;
        MarcarPasados(numArcos - 1);     // suena el turin y vuelve a verse solo la salida
        if (mejor <= 0f || tiempo < mejor)
        {
            record = mejor > 0f;
            mejor = tiempo;
            PlayerData.SetFloat(claveMejor, mejor);
        }
        fundido = 0f;
    }

    // Tecla T: el coche vuelve a la salida (solo lo puede mover quien lo conduce).
    void CocheALaSalida()
    {
        if (coche == null || puntoSalida == null) return;
        if (!Networking.IsOwner(coche.gameObject)) return;

        Vector3 p = puntoSalida.position;
        RaycastHit hit;
        if (Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out hit, 80f, 1 << 11, QueryTriggerInteraction.Ignore))
            p = hit.point;
        p += Vector3.up * alturaCoche;
        Quaternion r = Quaternion.Euler(0f, puntoSalida.eulerAngles.y, 0f);

        Rigidbody rb = coche.body;
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = p;
            rb.rotation = r;
        }
        coche.transform.SetPositionAndRotation(p, r);
        VRCObjectSync sync = coche.objectSync;
        if (sync != null) sync.FlagDiscontinuity();

        hayPosAnterior = false;
        estado = Esperando;
        tiempo = 0f;
        siguiente = 0;
        record = false;
        if (musica != null) musica.Stop();
        fundido = -1f;
        MostrarArcos();
    }

    // ------------------------------------------------------------------ marcador
    string Formato(float s)
    {
        int cent = Mathf.FloorToInt(s * 100f);
        return (cent / 6000).ToString("00") + ":" + ((cent / 100) % 60).ToString("00") + "." + (cent % 100).ToString("00");
    }

    public override void PostLateUpdate()
    {
        if (marcador == null) return;

        bool ver = !modoExploracion && (conduciendo || estado == Corriendo);

        if (marcador.gameObject.activeSelf != ver)
            marcador.gameObject.SetActive(ver);

        if (!ver) return;

        VRCPlayerApi yo = Networking.LocalPlayer;
        if (yo == null) return;
        VRCPlayerApi.TrackingData cabeza = yo.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        marcador.SetPositionAndRotation(cabeza.position + cabeza.rotation * marcadorDelante, cabeza.rotation);

        if (linea1 == null || linea2 == null || linea3 == null) return;
        if (estado == Terminado)
        {
            linea1.color = colorMeta;
            linea1.text = "META  " + Formato(tiempo);
            linea2.text = record ? "¡NUEVO RECORD!" : (mejor > 0f ? "MEJOR  " + Formato(mejor) : "");
            linea3.text = "T: volver a la salida";
        }
        else
        {
            linea1.color = colorNormal;
            linea1.text = "TIEMPO  " + Formato(tiempo);
            linea2.text = mejor > 0f ? "MEJOR  " + Formato(mejor) : "MEJOR  --:--.--";
            linea3.text = estado == Esperando ? "Cruza el arco de SALIDA" : "Arcos " + siguiente + "/" + numArcos;
        }
    }
}
