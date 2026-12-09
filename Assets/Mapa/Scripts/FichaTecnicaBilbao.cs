
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class FichaTecnicaBilbao : UdonSharpBehaviour
{
    [Header("Panel principal")]
    public GameObject panelFicha;

    [Header("Elementos visuales")]
    public Image imagenLugar;
    public TextMeshProUGUI tituloLugar;
    public TextMeshProUGUI ubicacion;
    public TextMeshProUGUI anio;
    public TextMeshProUGUI arquitecto;
    public TextMeshProUGUI descripcion;

    [Header("Posicion de la ficha")]
    public float distanciaFrente = 2f;
    public float desplazamientoHorizontal = -0.8f;
    public float desplazamientoVertical = -0.5f;

    private VRCPlayerApi jugadorLocal;

    private void Start()
    {
        jugadorLocal = Networking.LocalPlayer;

        if (panelFicha != null)
        {
            panelFicha.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        if (jugadorLocal == null)
            return;

        VRCPlayerApi.TrackingData cabeza =
            jugadorLocal.GetTrackingData(
                VRCPlayerApi.TrackingDataType.Head
            );

        Vector3 direccion = cabeza.rotation * Vector3.forward;
        Vector3 derecha = cabeza.rotation * Vector3.right;
        Vector3 arriba = cabeza.rotation * Vector3.up;

        transform.position =
            cabeza.position +
            direccion * distanciaFrente +
            derecha * desplazamientoHorizontal +
            arriba * desplazamientoVertical;

        transform.rotation = cabeza.rotation;
    }

    public void MostrarFicha(
        string titulo,
        string lugar,
        string fecha,
        string autor,
        string texto,
        Sprite imagen
    )
    {
        if (panelFicha == null)
            return;

        if (tituloLugar != null)
            tituloLugar.text = titulo;

        if (ubicacion != null)
            ubicacion.text = lugar;

        if (anio != null)
            anio.text = fecha;

        if (arquitecto != null)
            arquitecto.text = autor;

        if (descripcion != null)
            descripcion.text = texto;

        if (imagenLugar != null)
            imagenLugar.sprite = imagen;

        panelFicha.SetActive(true);
    }

    public void OcultarFicha()
    {
        if (panelFicha != null)
        {
            panelFicha.SetActive(false);
        }
    }
}
