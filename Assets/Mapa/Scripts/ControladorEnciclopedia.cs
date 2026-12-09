
using UdonSharp;
using UnityEngine;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class ControladorEnciclopedia : UdonSharpBehaviour
{
    [Header("Modo exploracion")]
    public ExploracionBilbao exploracion;
    public GameObject botonEnciclopedia;

    [Header("Panel de la enciclopedia")]
    public GameObject panelEnciclopedia;

    [Header("Ficha tecnica")]
    public FichaTecnicaBilbao fichaTecnica;

    [Header("Imagenes de lugares")]
    public Sprite imagenGuggenheim;
    public Sprite imagenMoyua;
    public Sprite imagenIberdrola;
    public Sprite imagenSanMames;

    [Header("Tiempo de visualizacion")]
    public float tiempoFicha = 15f;

    [Header("Nombres de los lugares")]
    public string[] nombresLugares = new string[10];

    [Header("Candados de las tarjetas")]
    public GameObject[] candados = new GameObject[10];

    private bool[] lugaresDesbloqueados = new bool[10];

    private void Start()
    {
        for (int i = 0; i < 10; i++)
        {
            lugaresDesbloqueados[i] = false;

            if (candados != null &&
                i < candados.Length &&
                candados[i] != null)
            {
                candados[i].SetActive(true);
            }
        }

        if (panelEnciclopedia != null)
            panelEnciclopedia.SetActive(false);

        if (botonEnciclopedia != null)
            botonEnciclopedia.SetActive(true);

        if (fichaTecnica != null)
            fichaTecnica.OcultarFicha();
    }

    // Mostrar u ocultar el boton segun el modo de juego.
    public void ActualizarModoExploracion(bool activo)
    {
        if (botonEnciclopedia != null)
            botonEnciclopedia.SetActive(true);

        if (!activo)
        {
            if (panelEnciclopedia != null)
                panelEnciclopedia.SetActive(false);

            if (fichaTecnica != null)
                fichaTecnica.OcultarFicha();
        }
    }

    // Abrir o cerrar la enciclopedia.
    public void AlternarEnciclopedia()
    {

        if (panelEnciclopedia == null)
            return;

        panelEnciclopedia.SetActive(!panelEnciclopedia.activeSelf);
    }

    // Desbloquear una tarjeta al recoger su baldosa.

    public void DesbloquearLugar(string nombreLugar)
    {
        Debug.Log("INTENTANDO DESBLOQUEAR: " + nombreLugar);

        if (nombresLugares == null)
        {
            Debug.LogError("ERROR: Nombres Lugares no esta asignado");
            return;
        }

        for (int i = 0; i < nombresLugares.Length && i < 10; i++)
        {
            Debug.Log("Comparando con Element " + i + ": " + nombresLugares[i]);

            if (nombresLugares[i] == nombreLugar)
            {
                lugaresDesbloqueados[i] = true;

                if (candados != null &&
                    i < candados.Length &&
                    candados[i] != null)
                {
                    candados[i].SetActive(false);
                    Debug.Log("EXITO: Candado " + i + " desactivado");
                }
                else
                {
                    Debug.LogError("ERROR: No hay candado asignado en Element " + i);
                }

                return;
            }
        }

        Debug.LogError("ERROR: No se encontro el nombre: " + nombreLugar);
    }


    // GUGGENHEIM
    public void AbrirFichaGuggenheim()
    {
        if (!lugaresDesbloqueados[0])
            return;

        MostrarFicha(
            "Museo Guggenheim Bilbao",
            "Abandoibarra, Bilbao",
            "1997",
            "Frank Gehry",
            "Museo de arte contemporaneo inaugurado en 1997. Su arquitectura destaca por sus formas curvas y su revestimiento de titanio.",
            imagenGuggenheim
        );
    }

    // PLAZA MOYUA
    public void AbrirFichaMoyua()
    {
        if (!lugaresDesbloqueados[1])
            return;

        MostrarFicha(
            "Plaza Moyua",
            "Abando, Bilbao",
            "1940",
            "Diseno urbano de la plaza",
            "Una de las plazas mas emblematicas de Bilbao. Destaca por sus jardines, fuentes y su forma ovalada, rodeada de edificios representativos.",
            imagenMoyua
        );
    }

    // TORRE IBERDROLA
    public void AbrirFichaIberdrola()
    {
        if (!lugaresDesbloqueados[2])
            return;

        MostrarFicha(
            "Torre Iberdrola",
            "Plaza Euskadi, Bilbao",
            "2011",
            "Cesar Pelli",
            "Rascacielos de 165 metros de altura. Es uno de los edificios mas representativos del Bilbao moderno y funciona como sede de Iberdrola.",
            imagenIberdrola
        );
    }

    // ESTADIO SAN MAMES
    public void AbrirFichaSanMames()
    {
        if (!lugaresDesbloqueados[3])
            return;

        MostrarFicha(
            "Estadio San Mames",
            "Rafael Moreno Pitxitxi, Bilbao",
            "2013",
            "Cesar Azcarate - IDOM",
            "Estadio del Athletic Club. Su arquitectura destaca por su fachada iluminada y su diseno moderno, integrado en el entorno urbano.",
            imagenSanMames
        );
    }

    // Metodo compartido para mostrar cualquiera de las cuatro fichas.
    private void MostrarFicha(
        string titulo,
        string lugar,
        string fecha,
        string autor,
        string texto,
        Sprite imagen
    )
    {
        if (fichaTecnica == null)
            return;

        if (exploracion != null && !exploracion.EstaExplorando())
            return;

        if (panelEnciclopedia != null)
            panelEnciclopedia.SetActive(false);

        fichaTecnica.MostrarFicha(
            titulo,
            lugar,
            fecha,
            autor,
            texto,
            imagen
        );

        SendCustomEventDelayedSeconds(
            "CerrarFichaYVolver",
            tiempoFicha
        );
    }

    // Cerrar la ficha y regresar a la enciclopedia.
    public void CerrarFichaYVolver()
    {
        if (fichaTecnica != null)
            fichaTecnica.OcultarFicha();

        if (exploracion == null || exploracion.EstaExplorando())
        {
            if (panelEnciclopedia != null)
                panelEnciclopedia.SetActive(true);
        }
    }
}
