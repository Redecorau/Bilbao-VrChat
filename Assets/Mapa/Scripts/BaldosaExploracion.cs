
using UdonSharp;
using UnityEngine;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class BaldosaExploracion : UdonSharpBehaviour
{
    [Header("Referencias")]
    public GameObject coche;
    public ExploracionBilbao exploracion;
    public ControladorEnciclopedia controladorEnciclopedia;

    [Header("Informacion del lugar")]
    public string nombreLugar;

    [Header("Deteccion")]
    public float distanciaActivacion = 3f;

    [Header("Rotacion")]
    public float velocidadRotacion = 80f;

    [Header("Sonido de recoleccion")]
    public AudioSource audioRecoleccion;
    public AudioClip sonidoRecoleccion;

    private bool descubierta = false;

    private void Update()
    {
        // La baldosa gira constantemente.
        transform.Rotate(
            Vector3.up * velocidadRotacion * Time.deltaTime
        );

        if (coche == null || exploracion == null)
            return;

        if (!exploracion.EstaExplorando())
            return;

        if (descubierta)
            return;

        float distancia = Vector3.Distance(
            coche.transform.position,
            transform.position
        );

        if (distancia <= distanciaActivacion)
        {
            descubierta = true;

            // Sumar al contador de baldosas.
            exploracion.SumarBaldosa();

            // Mostrar mensaje de descubrimiento.
            exploracion.MostrarDescubrimiento(nombreLugar);

            // Desbloquear la tarjeta de la enciclopedia.
            if (controladorEnciclopedia != null)
            {
                controladorEnciclopedia.DesbloquearLugar(nombreLugar);
            }

            // Reproducir sonido.
            if (audioRecoleccion != null && sonidoRecoleccion != null)
            {
                audioRecoleccion.PlayOneShot(sonidoRecoleccion);
            }

            Debug.Log("¡Lugar descubierto: " + nombreLugar + "!");

            // Desaparecer baldosa.
            gameObject.SetActive(false);
        }
    }
}
