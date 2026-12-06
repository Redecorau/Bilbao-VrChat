
using UnityEngine;
using UdonSharp;
using TMPro;
using VRC.SDKBase;


[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class ExploracionBilbao : UdonSharpBehaviour
{
    [Header("Sistema de modos")]
    public Contrarreloj contrarreloj;

    [Header("Coleccionables")]
    public MonedaExploracion[] monedas;

    [Header("Baldosas de informacion")]
    public GameObject[] baldosas;

    [Header("Contador")]
    public TextMeshProUGUI contadorMonedas;

    [Header("Musica de exploracion")]
    public AudioSource musicaExploracion;

    private int monedasRecogidas = 0;
    private bool exploracionActiva = false;
    public float velocidad = 80f;

    private void Update()
    {
        transform.Rotate(Vector3.up * velocidad * Time.deltaTime);
    }
    private void Start()
    {
        exploracionActiva = false;
        monedasRecogidas = 0;

        ActualizarContador();
        DesactivarMonedas();
        DesactivarBaldosas();

        if (contadorMonedas != null)
            contadorMonedas.gameObject.SetActive(false);

        Debug.Log("Exploracion iniciada");
    }

    public override void Interact()
    {
        if (contrarreloj == null)
        {
            Debug.LogError("Falta asignar Contrarreloj en ExploracionBilbao");
            return;
        }

        if (!exploracionActiva)
        {
            if (musicaExploracion != null)
                musicaExploracion.Play();

            monedasRecogidas = 0;
            ActualizarContador();

            contrarreloj.ActivarExploracion();
            exploracionActiva = true;

            ActivarMonedas();
            ActivarBaldosas();

            if (contadorMonedas != null)
                contadorMonedas.gameObject.SetActive(true);

            Debug.Log("Modo Exploracion activado");
        }
        else
        {
            if (musicaExploracion != null)
                musicaExploracion.Stop();

            contrarreloj.ActivarContrarreloj();
            exploracionActiva = false;

            DesactivarMonedas();
            DesactivarBaldosas();

            if (contadorMonedas != null)
                contadorMonedas.gameObject.SetActive(false);

            Debug.Log("Modo Exploracion desactivado");
        }
    }

    public bool EstaExplorando()
    {
        return exploracionActiva;
    }

    public void SumarMoneda()
    {
        if (!exploracionActiva)
            return;

        monedasRecogidas++;
        ActualizarContador();

        Debug.Log("Monedas recogidas: " + monedasRecogidas);
    }

    private void ActualizarContador()
    {
        if (contadorMonedas != null)
        {
            contadorMonedas.text = "Monedas: " + monedasRecogidas;
        }
    }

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
