// Contrarreloj por Bilbao: version VRChat (UdonSharp) de la contrarreloj del proyecto de Unity 6 (NoloSeNiyo).
// Cada jugador corre la suya (no se sincroniza nada) y solo cuenta mientras conduce el coche.
//
// 'recorrido' es el objeto "Contrarreloj" del mapa; sus hijos son el recorrido, en orden:
//   "PuntoDeSalida"  donde se deja el coche con la tecla T
//   "Salida"         arco de salida; debajo esta el circulo rojo ('circulo'): quedarse 'segundosEnCirculo'
//                    dentro con el coche (da igual si se mueve) arranca el cronometro y la musica
//   "Arco 01"...     arcos guia del camino (se ven solo los 'arcosVisibles' siguientes)
//   "Meta"           arco de meta: al cruzarlo se para el cronometro; el tiempo se ve 'segundosResultado' y se quita
// Los arcos se pueden mover, girar, duplicar o borrar en el prefab del mapa: el radio del arco es su
// escala y se cruza en el sentido de su eje Z (flecha azul). Al pasar por cada arco suena el "turin".
// El mejor tiempo lo guarda VRChat para cada jugador. Teclas (escritorio): T = coche a la salida.
// Modos (los elige el menu, PanelesBilbao): Activar(true) = modo ludico (arcos, circulo y marcador);
// Activar(false) = modo aprendizaje (nada de la contrarreloj).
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

    [Header("Salida: circulo rojo")]
    [Tooltip("Malla plana bajo el arco de salida (la pone Bilbao > Juego > Montar en la escena)")]
    public Renderer circulo;
    public float radioCirculo = 6.8f;
    public float segundosEnCirculo = 5f;
    [Tooltip("Segundos que se ve el tiempo final al llegar; luego se quita")]
    public float segundosResultado = 5f;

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

    private bool activo = true;          // modo ludico
    private float dentro = -1f;          // segundos dentro del circulo (-1 = fuera)
    private float resultadoHasta;        // hasta cuando se ve el tiempo final
    private Material matCirculo;
    private Color colorCirculo;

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
        if (circulo != null)
        {
            matCirculo = circulo.material;
            colorCirculo = matCirculo.color;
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

    // ------------------------------------------------------------------ modos (los llama PanelesBilbao)
    public void Activar(bool si)
    {
        activo = si;
        estado = Esperando;
        tiempo = 0f;
        siguiente = 0;
        record = false;
        hayPosAnterior = false;
        dentro = -1f;
        resultadoHasta = 0f;
        if (musica != null) musica.Stop();
        fundido = -1f;
        MostrarArcos();
    }

    public bool EstaActiva() { return activo; }

    public bool EstaCorriendo() { return estado == Corriendo; }

    // ------------------------------------------------------------------ juego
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

        if (activo && conduciendo && Input.GetKeyDown(KeyCode.T)) CocheALaSalida();

        if (activo && conduciendo && meta != null)
        {
            Vector3 p = coche.body != null ? coche.body.position : coche.transform.position;
            if (estado != Corriendo)
            {
                // para salir hay que estar 'segundosEnCirculo' seguidos dentro del circulo rojo
                if (EnCirculo(p))
                {
                    dentro = dentro < 0f ? 0f : dentro + Time.deltaTime;
                    if (dentro >= segundosEnCirculo)
                    {
                        dentro = -1f;
                        Empezar();
                    }
                }
                else dentro = -1f;
            }
            else if (hayPosAnterior)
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
            posAnterior = p;
            hayPosAnterior = true;
        }
        else dentro = -1f;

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

        // el circulo se ve antes de salir (y despues de llegar) en modo ludico; late mientras se espera dentro
        if (circulo != null)
        {
            bool ver = activo && estado != Corriendo;
            if (circulo.enabled != ver) circulo.enabled = ver;
            if (ver && matCirculo != null)
            {
                Color c = colorCirculo;
                if (dentro >= 0f) c.a = colorCirculo.a * (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 5f)));
                matCirculo.color = c;
            }
        }
    }

    bool EnCirculo(Vector3 p)
    {
        if (circulo == null) return false;
        Vector3 c = circulo.transform.position;
        float dx = p.x - c.x;
        float dz = p.z - c.z;
        return dx * dx + dz * dz <= radioCirculo * radioCirculo && Mathf.Abs(p.y - c.y) < 6f;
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
        resultadoHasta = 0f;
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
    // cuando quedan menos arcos guia que eso, tambien la meta. En modo aprendizaje, ninguno.
    void MostrarArcos()
    {
        bool corriendo = estado == Corriendo;
        if (rendSalida != null) rendSalida.enabled = activo && !corriendo;
        for (int i = 0; i < numArcos; i++)
            if (rendArcos[i] != null)
                rendArcos[i].enabled = activo && corriendo && i >= siguiente && i < siguiente + arcosVisibles;
        if (rendMeta != null) rendMeta.enabled = activo && corriendo && numArcos - siguiente < arcosVisibles;
        if (circulo != null) circulo.enabled = activo && !corriendo;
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
        resultadoHasta = Time.time + segundosResultado;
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
        dentro = -1f;
        resultadoHasta = 0f;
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

    // Fuera de la carrera no se ve nada: solo la cuenta atras dentro del circulo, el cuadro de siempre mientras
    // se corre y el tiempo final unos segundos al llegar.
    public override void PostLateUpdate()
    {
        if (marcador == null) return;
        bool esperandoDentro = estado != Corriendo && dentro >= 0f;
        bool ver = activo && (estado == Corriendo || esperandoDentro || (estado == Terminado && Time.time < resultadoHasta));
        if (marcador.gameObject.activeSelf != ver) marcador.gameObject.SetActive(ver);
        if (!ver) return;

        VRCPlayerApi yo = Networking.LocalPlayer;
        if (yo == null) return;
        VRCPlayerApi.TrackingData cabeza = yo.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        marcador.SetPositionAndRotation(cabeza.position + cabeza.rotation * marcadorDelante, cabeza.rotation);

        if (linea1 == null || linea2 == null || linea3 == null) return;
        if (estado == Corriendo)
        {
            linea1.color = colorNormal;
            linea1.text = "TIEMPO  " + Formato(tiempo);
            linea2.text = mejor > 0f ? "MEJOR  " + Formato(mejor) : "MEJOR  --:--.--";
            linea3.text = "Arcos " + siguiente + "/" + numArcos;
        }
        else if (esperandoDentro)
        {
            int quedan = Mathf.Max(1, Mathf.CeilToInt(segundosEnCirculo - dentro));
            linea1.color = colorMeta;
            linea1.text = "SALIDA EN " + quedan;
            linea2.text = "Sigue dentro del círculo rojo...";
            linea3.text = mejor > 0f ? "MEJOR  " + Formato(mejor) : "";
        }
        else
        {
            linea1.color = colorMeta;
            linea1.text = "META  " + Formato(tiempo);
            linea2.text = record ? "¡NUEVO RECORD!" : (mejor > 0f ? "MEJOR  " + Formato(mejor) : "");
            linea3.text = "Vuelve al círculo rojo para repetir";
        }
    }
}
