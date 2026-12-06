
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

    [Header("Posicion frente al jugador")]
    public float distanciaFrente = 2f;
    public float altura = 0f;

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

        transform.position =
            cabeza.position + direccion * distanciaFrente
            + Vector3.up * altura;

        transform.rotation = Quaternion.LookRotation(
            transform.position - cabeza.position
        );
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

        tituloLugar.text = titulo;
        ubicacion.text = lugar;
        anio.text = fecha;
        arquitecto.text = autor;
        descripcion.text = texto;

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
