
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class MonedaExploracion : UdonSharpBehaviour
{
    [Header("Configuracion")]
    public GameObject coche;
    public float distanciaRecogida = 2f;

    [Header("Sistema de exploracion")]
    public ExploracionBilbao exploracion;

    [Header("Sonido compartido")]
    public AudioSource audioMonedas;
    public AudioClip sonidoRecoger;

    private bool recogida = false;
    public float velocidad = 150f;
    public void ActivarMoneda()
    {
        recogida = false;
        gameObject.SetActive(true);
    }

    public void DesactivarMoneda()
    {
        gameObject.SetActive(false);
    }

    private void Update()
    {

        transform.Rotate(Vector3.right * velocidad * Time.deltaTime);

        if (recogida || !gameObject.activeSelf || coche == null)
            return;

        float distancia = Vector3.Distance(
            transform.position,
            coche.transform.position
        );

        if (distancia <= distanciaRecogida)
        {
            recogida = true;

            if (exploracion != null)
                exploracion.SumarMoneda();

            if (audioMonedas != null && sonidoRecoger != null)
                audioMonedas.PlayOneShot(sonidoRecoger);

            gameObject.SetActive(false);

            Debug.Log("¡Moneda recogida!");
        }
    }
}
