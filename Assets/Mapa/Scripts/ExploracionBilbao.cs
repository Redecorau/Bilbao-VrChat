
using UnityEngine;
using UdonSharp;
using TMPro;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class ExploracionBilbao : UdonSharpBehaviour
{
    // -----------------------------------------
    // REFERENCIAS DEL SISTEMA
    // -----------------------------------------

    [Header("Sistema de modos")]
    public Contrarreloj contrarreloj;



    [Header("Coleccionables")]
    public MonedaExploracion[] monedas;

    [Header("Baldosas")]
    public GameObject[] baldosas;

    // Utilizamos un solo texto para mostrar
    // el contador de monedas, lugares y descubrimientos.
    [Header("Texto unico de exploracion")]
    public TextMeshProUGUI contadorMonedas;

    [Header("Musica")]
    public AudioSource musicaExploracion;

    // Tiempo que permanece visible el aviso.
    [Header("Mensaje de descubrimiento")]
    public float duracionMensaje = 3f;

    // -----------------------------------------
    // VARIABLES INTERNAS
    // -----------------------------------------

    private int monedasRecogidas = 0;
    private int baldosasDescubiertas = 0;

    private bool exploracionActiva = false;

    // Control del mensaje de descubrimiento.
    private bool mostrarAviso = false;
    private string nombreDescubierto = "";
    private float tiempoRestanteMensaje = 0f;

    // Velocidad de giro del objeto de exploracion.
    public float velocidad = 80f;

    // -----------------------------------------
    // ACTUALIZACION CONTINUA
    // -----------------------------------------

    private void Update()
    {
        // Mantiene girando el objeto de exploracion.
        transform.Rotate(Vector3.up * velocidad * Time.deltaTime);

        // Cuenta el tiempo que lleva visible el aviso.
        if (mostrarAviso)
        {
            tiempoRestanteMensaje -= Time.deltaTime;

            // Cuando pasan los segundos establecidos,
            // ocultamos solamente el aviso.
            if (tiempoRestanteMensaje <= 0f)
            {
                mostrarAviso = false;
                nombreDescubierto = "";

                ActualizarTexto();
            }
        }
    }

    // -----------------------------------------
    // INICIO DEL SISTEMA
    // -----------------------------------------

    private void Start()
    {
        exploracionActiva = false;

        monedasRecogidas = 0;
        baldosasDescubiertas = 0;

        mostrarAviso = false;
        tiempoRestanteMensaje = 0f;

        // Prepara el texto inicial.
        ActualizarTexto();

        // Oculta las monedas y las baldosas al iniciar.
        DesactivarMonedas();
        DesactivarBaldosas();

        // El texto completo permanece oculto
        // hasta que se active el modo exploracion.
        if (contadorMonedas != null)
        {
            contadorMonedas.gameObject.SetActive(false);
        }

        Debug.Log("Exploracion iniciada");
    }

    // -----------------------------------------
    // ACTIVAR Y DESACTIVAR MODO EXPLORACION
    // -----------------------------------------

    public override void Interact()
    {
        if (contrarreloj == null)
        {
            Debug.LogError("Falta asignar Contrarreloj");
            return;
        }

        // ACTIVAR EXPLORACION
        if (!exploracionActiva)
        {
            monedasRecogidas = 0;
            baldosasDescubiertas = 0;

            mostrarAviso = false;
            nombreDescubierto = "";
            tiempoRestanteMensaje = 0f;

            if (musicaExploracion != null)
                musicaExploracion.Play();

            contrarreloj.ActivarExploracion();

            exploracionActiva = true;

            ActivarMonedas();
            ActivarBaldosas();

            // Mostrar el unico texto de exploracion.
            if (contadorMonedas != null)
                contadorMonedas.gameObject.SetActive(true);

            ActualizarTexto();

            Debug.Log("Modo Exploracion activado");
        }
        // DESACTIVAR EXPLORACION
        else
        {
            if (musicaExploracion != null)
                musicaExploracion.Stop();

            exploracionActiva = false;

            // Ocultar el aviso al salir del modo.
            mostrarAviso = false;
            nombreDescubierto = "";
            tiempoRestanteMensaje = 0f;

            contrarreloj.ActivarContrarreloj();

            DesactivarMonedas();
            DesactivarBaldosas();

            // Ocultar el texto completo.
            if (contadorMonedas != null)
                contadorMonedas.gameObject.SetActive(false);

            Debug.Log("Modo Exploracion desactivado");
        }
    }

    // -----------------------------------------
    // CONSULTAR SI ESTAMOS EXPLORANDO
    // -----------------------------------------

    public bool EstaExplorando()
    {
        return exploracionActiva;
    }

    // -----------------------------------------
    // SUMAR MONEDAS
    // -----------------------------------------

    public void SumarMoneda()
    {
        if (!exploracionActiva)
            return;

        monedasRecogidas++;

        ActualizarTexto();

        Debug.Log("Monedas recogidas: " + monedasRecogidas);
    }

    // -----------------------------------------
    // SUMAR BALDOSAS DESCUBIERTAS
    // -----------------------------------------

    public void SumarBaldosa()
    {
        if (!exploracionActiva)
            return;

        baldosasDescubiertas++;

        ActualizarTexto();

        Debug.Log("Lugares descubiertos: " + baldosasDescubiertas);
    }

    // -----------------------------------------
    // MOSTRAR MENSAJE DE DESCUBRIMIENTO
    // -----------------------------------------

    public void MostrarDescubrimiento(string nombreLugar)
    {
        if (!exploracionActiva)
            return;

        // Guardamos el nombre del lugar recolectado.
        nombreDescubierto = nombreLugar;

        // Activamos el aviso.
        mostrarAviso = true;

        // Reiniciamos el temporizador.
        tiempoRestanteMensaje = duracionMensaje;

        // Actualizamos el texto en pantalla.
        ActualizarTexto();

        Debug.Log("Lugar descubierto: " + nombreLugar);
    }

    // -----------------------------------------
    // ACTUALIZAR TEXTO DE PANTALLA
    // -----------------------------------------

    private void ActualizarTexto()
    {
        if (contadorMonedas == null)
            return;

        // Calculamos cuantas baldosas hay en total.
        int totalBaldosas = baldosas != null ? baldosas.Length : 0;

        // Primera y segunda linea: contadores.
        string texto =
            "Monedas: " + monedasRecogidas + "/200\n" +
            "Lugares descubiertos: " + baldosasDescubiertas + "/" + totalBaldosas;

        // Si hay una baldosa recién descubierta,
        // añadimos el aviso debajo de los contadores.
        if (mostrarAviso)
        {
            texto += "\n\n¡Lugar descubierto!\n" + nombreDescubierto;
        }

        contadorMonedas.text = texto;
    }

    // -----------------------------------------
    // ACTIVAR MONEDAS
    // -----------------------------------------

    private void ActivarMonedas()
    {
        if (monedas == null)
            return;

        for (int i = 0; i < monedas.Length; i++)
        {
            if (monedas[i] != null)
                monedas[i].ActivarMoneda();
        }
    }

    // -----------------------------------------
    // DESACTIVAR MONEDAS
    // -----------------------------------------

    private void DesactivarMonedas()
    {
        if (monedas == null)
            return;

        for (int i = 0; i < monedas.Length; i++)
        {
            if (monedas[i] != null)
                monedas[i].DesactivarMoneda();
        }
    }

    // -----------------------------------------
    // ACTIVAR BALDOSAS
    // -----------------------------------------

    private void ActivarBaldosas()
    {
        if (baldosas == null)
            return;

        for (int i = 0; i < baldosas.Length; i++)
        {
            if (baldosas[i] != null)
                baldosas[i].SetActive(true);
        }
    }

    // -----------------------------------------
    // DESACTIVAR BALDOSAS
    // -----------------------------------------

    private void DesactivarBaldosas()
    {
        if (baldosas == null)
            return;

        for (int i = 0; i < baldosas.Length; i++)
        {
            if (baldosas[i] != null)
                baldosas[i].SetActive(false);
        }
    }
}
