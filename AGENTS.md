# AGENTS.md

## Proyecto y estado actual

- Proyecto de mundo VRChat en Unity **2022.3.22f1**, con VRChat Worlds/Base **3.10.6** y VPM Resolver **0.1.29**. No cambies estas versiones ni migres de pipeline sin petición explícita.
- `ProjectSettings/GraphicsSettings.asset` no asigna un render pipeline: este proyecto usa **Built-in Render Pipeline**. No añadas URP/HDRP ni shaders que dependan de ellos.
- `Assets/Scenes/VRCDefaultWorldScene.unity` es la escena inicial de VCC; `Assets/UdonSharp/` y `Assets/SerializedUdonPrograms/` contienen archivos del SDK. El mapa de Bilbao y la lógica propia del coche todavía no se han migrado/creado.
- `ProjectSettings/EditorBuildSettings.asset` tiene `m_Scenes: []`; añade la escena final del mundo antes de construir/subir.
- No hay CI ni tests propios (aunque está instalado Unity Test Framework). El proyecto usa Git local; todavía no asumas que tiene remoto o commits.

## VRChat / Udon

- La interacción del mundo debe implementarse con **Udon/UdonSharp** y APIs/componentes compatibles con el SDK; UdonSharp no admite todo C# ni toda la API de Unity. Comprueba compatibilidad antes de elegir una API.
- Para controles de jugador en mundo, usa los eventos/API de entrada de VRChat; no asumas que `UnityEngine.Input` o el Input System sirven como entrada de gameplay en VRChat.
- Una escena que se vaya a construir/subir como mundo necesita un `VRCSceneDescriptor`. Build y validación desde el panel del SDK de VRChat.
- `Packages/manifest.json`, `Packages/packages-lock.json` y `Packages/vpm-manifest.json` son la referencia de paquetes; evita cambios manuales de versiones que contradigan VCC/VPM. Conserva `Packages/.gitignore`: excluye los paquetes del SDK (no redistribuirlos) y permite versionar el VPM Resolver y los manifiestos.

## Diseño previsto y colaboración

- El objetivo es un coche arcade fácil de conducir, con derrape al mantener Espacio, suspensión por raycasts para carreteras inclinadas, y posibilidad de bajarse/subirse para explorar a pie.
- Mantén física, entrada y representación visual desacopladas: prototipo visual de primitivas reemplazable por un modelo final; contempla conducción en VR sin depender de una cámara de escritorio.
- El mapa lo desarrolla el compañero y el coche el usuario. Al crear contenido, sepáralo en `Assets/Mapa/` y `Assets/Coche/`, con escenas propias; no edites la escena del mapa para trabajar en el coche. Carga el mapa aditivamente para integración/pruebas cuando exista.
- El coche debe usar los mecanismos de VRChat (por ejemplo, `VRC_Station` para sentarse/salir) cuando se implemente en el mundo; no asumir que un controlador de personaje convencional puede sustituir al avatar de VRChat.

## Unity y archivos

- Conserva los archivos `.meta` con sus assets al moverlos o renombrarlos; haz cambios de assets desde Unity cuando sea posible.
- Los `.sln`, `.slnx` y `.csproj` de la raíz son archivos generados por Unity y están ignorados por `.gitignore`; no los edites ni los añadas manualmente.
