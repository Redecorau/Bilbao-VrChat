// Moneda de informacion (version VRChat de BaldosaInformacion del proyecto de Unity 6): moneda azul con la "i" que
// gira y sube y baja; cuando el jugador local pasa a menos de 'distancia' (andando o en el coche) se coge, una vez
// por partida: suena el clink, sube girando, se encoge y se esconde, y PanelesBilbao abre su ficha y la apunta en
// la coleccion. Solo se ven en modo aprendizaje (PanelesBilbao enciende y apaga su raiz).
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class MonedaInformacion : UdonSharpBehaviour
{
    [Header("Ficha")]
    public string nombreLugar;
    public string ubicacion;
    public string anio;
    public string arquitecto;
    [TextArea(3, 6)] public string descripcion;
    public Texture imagen;

    [Header("Moneda")]
    public Transform modelo;
    public AudioSource sonido;
    public PanelesBilbao paneles;
    public float distancia = 3f;
    public float velocidad = 150f;
    public float vaiven = 0.15f;

    private bool cogida;
    private float tCogida = -1f;
    private Vector3 basePos;
    private Vector3 baseEscala;
    private float fase;

    void Start()
    {
        if (modelo == null) modelo = transform;
        basePos = modelo.localPosition;
        baseEscala = modelo.localScale;
        fase = transform.position.x * 0.37f;
    }

    void Update()
    {
        if (tCogida >= 0f)
        {
            tCogida += Time.deltaTime;
            float k = Mathf.Clamp01(tCogida / 0.6f);
            modelo.localPosition = basePos + Vector3.up * (2.5f * k);
            modelo.localRotation = Quaternion.Euler(0f, Time.time * velocidad * 4f, 0f);
            modelo.localScale = baseEscala * (1f - k);
            if (k >= 1f)
            {
                tCogida = -1f;
                modelo.gameObject.SetActive(false);
            }
            return;
        }
        if (cogida) return;

        modelo.localRotation = Quaternion.Euler(0f, Time.time * velocidad, 0f);
        modelo.localPosition = basePos + Vector3.up * (Mathf.Sin(Time.time * 2f + fase) * vaiven);

        VRCPlayerApi yo = Networking.LocalPlayer;
        if (yo == null) return;
        Vector3 p = yo.GetPosition();
        Vector3 c = transform.position;
        float dx = p.x - c.x;
        float dz = p.z - c.z;
        if (dx * dx + dz * dz <= distancia * distancia && Mathf.Abs(p.y - c.y) < 4f) Coger();
    }

    void Coger()
    {
        cogida = true;
        tCogida = 0f;
        if (sonido != null) sonido.Play();
        if (paneles != null) paneles.MonedaCogida(this);
    }

    public bool EstaCogida() { return cogida; }
}
