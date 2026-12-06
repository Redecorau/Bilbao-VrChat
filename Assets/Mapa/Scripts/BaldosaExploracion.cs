
using UdonSharp;
using UnityEngine;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class BaldosaExploracion : UdonSharpBehaviour
{
    [Header("Referencias")]
    public GameObject coche;
    public FichaTecnicaBilbao ficha;
    public ExploracionBilbao exploracion;

    [Header("Informacion del lugar")]
    public string nombreLugar;
    public string ubicacion;
    public string anio;
    public string arquitecto;

    [TextArea(3, 6)]
    public string descripcion;

    public Sprite imagen;

    [Header("Deteccion")]
    public float distanciaActivacion = 3f;

    private bool fichaMostrada = false;
    public float velocidad = 150f;
    private void Update()
    {
        //Gira que gira wuuuuuuuu
        transform.Rotate(Vector3.right * velocidad * Time.deltaTime);

        if (coche == null || ficha == null || exploracion == null)
            return;

        // Si no estamos en modo exploracion, ocultar la ficha
        if (!exploracion.EstaExplorando())
        {
            if (fichaMostrada)
            {
                ficha.OcultarFicha();
                fichaMostrada = false;
            }

            return;
        }

        // Calcular distancia entre el coche y la baldosa
        float distancia = Vector3.Distance(
            coche.transform.position,
            transform.position
        );

        // Si el coche se acerca, mostrar la ficha
        if (distancia <= distanciaActivacion)
        {
            if (!fichaMostrada)
            {
                fichaMostrada = true;

                ficha.MostrarFicha(
                    nombreLugar,
                    ubicacion,
                    anio,
                    arquitecto,
                    descripcion,
                    imagen
                );

                Debug.Log("Ficha mostrada: " + nombreLugar);
            }
        }
        // Si el coche se aleja, ocultar la ficha
        else
        {
            if (fichaMostrada)
            {
                ficha.OcultarFicha();
                fichaMostrada = false;

                Debug.Log("Ficha ocultada: " + nombreLugar);
            }
        }
    }
}
