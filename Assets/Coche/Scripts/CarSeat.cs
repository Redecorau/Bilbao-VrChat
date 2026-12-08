using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon.Common;

public class CarSeat : UdonSharpBehaviour
{
    public ArcadeCarController controller;
    public VRC.SDK3.Components.VRCStation station;

    [Header("Exit behavior")]
    public float entryExitGracePeriod = 0.3f;

    [Header("Avatar fit")]
    [Tooltip("Altura de ojos deseada, en metros, sobre el origen del coche.")]
    public float targetEyeHeightAboveCar = 1.15f;

    [Tooltip("Altura local del asiento (Seats/Central) respecto al origen del coche.")]
    public float seatRootHeight = 0.02f;

    [Tooltip("Altura de ojos (en metros) a la que se escala al jugador mientras conduce.")]
    public float seatedEyeHeight = 1.6f;

    private const float MinValidEyeHeight = 0.2f;
    private const float MaxValidEyeHeight = 5f;

    private int occupantPlayerId = -1;
    private bool exitRequested;
    private float enteredAtTime = -1f;
    private Vector3 originalEnterLocalPosition;
    private bool enterPositionAdjusted;

    private float savedEyeHeight;
    private bool eyeHeightAdjusted;
    private bool savedManualScalingAllowed;
    private bool scalingModeSaved;

    public override void Interact()
    {
        VRCPlayerApi localPlayer = Networking.LocalPlayer;
        if (localPlayer == null || controller == null || station == null)
        {
            return;
        }

        bool alreadyOccupyingThisSeat = occupantPlayerId == localPlayer.playerId ||
            controller.syncedDriverPlayerId == localPlayer.playerId;
        if (alreadyOccupyingThisSeat || !controller.CanSeatPlayer())
        {
            return;
        }

        ApplyEnterPointForAvatar(localPlayer);

        Networking.SetOwner(localPlayer, controller.gameObject);
        localPlayer.UseAttachedStation();
    }

    private void ApplyEnterPointForAvatar(VRCPlayerApi player)
    {
        if (station == null || station.stationEnterPlayerLocation == null)
        {
            return;
        }

        if (!enterPositionAdjusted)
        {
            originalEnterLocalPosition = station.stationEnterPlayerLocation.localPosition;
            enterPositionAdjusted = true;
        }

        float enterY = targetEyeHeightAboveCar - seatRootHeight - seatedEyeHeight;

        station.stationEnterPlayerLocation.localPosition = new Vector3(
            originalEnterLocalPosition.x,
            enterY,
            originalEnterLocalPosition.z);

        if (!eyeHeightAdjusted)
        {
            float currentEyeHeight = player.GetAvatarEyeHeightAsMeters();
            if (currentEyeHeight >= MinValidEyeHeight && currentEyeHeight <= MaxValidEyeHeight)
            {
                savedEyeHeight = currentEyeHeight;
            }
            else
            {
                savedEyeHeight = seatedEyeHeight;
            }

            savedManualScalingAllowed = player.GetManualAvatarScalingAllowed();
            scalingModeSaved = true;
            eyeHeightAdjusted = true;
        }

        player.SetManualAvatarScalingAllowed(false);
        player.SetAvatarEyeHeightByMeters(seatedEyeHeight);
    }

    private void RestoreAvatarFit(VRCPlayerApi player)
    {
        if (player == null || !player.isLocal || !eyeHeightAdjusted)
        {
            return;
        }

        player.SetAvatarEyeHeightByMeters(savedEyeHeight);

        if (scalingModeSaved)
        {
            player.SetManualAvatarScalingAllowed(savedManualScalingAllowed);
            scalingModeSaved = false;
        }

        eyeHeightAdjusted = false;
    }

    public override void OnStationEntered(VRCPlayerApi player)
    {
        if (player == null)
        {
            return;
        }

        occupantPlayerId = player.playerId;
        exitRequested = false;
        if (player.isLocal)
        {
            enteredAtTime = Time.time;
        }

        if (controller != null)
        {
            controller.NotifyStationEntered(player.playerId, player.isLocal);
        }
    }

    public override void OnStationExited(VRCPlayerApi player)
    {
        if (player == null)
        {
            return;
        }

        if (occupantPlayerId == player.playerId)
        {
            occupantPlayerId = -1;
        }

        if (player.isLocal && enterPositionAdjusted && station != null && station.stationEnterPlayerLocation != null)
        {
            station.stationEnterPlayerLocation.localPosition = originalEnterLocalPosition;
            enterPositionAdjusted = false;
        }

        RestoreAvatarFit(player);

        if (player.isLocal)
        {
            enteredAtTime = -1f;
        }
        exitRequested = false;

        if (controller != null)
        {
            controller.NotifyStationExited(player.playerId, player.isLocal);
        }
    }

    // bajarse con clic derecho (Drop; en gafas, el boton de agarre): el clic izquierdo (Use) es para subirse y pulsar carteles
    public override void InputDrop(bool value, UdonInputEventArgs args)
    {
        if (value)
        {
            ExitLocalPlayer();
        }
    }

    public void ExitLocalPlayer()
    {
        VRCPlayerApi localPlayer = Networking.LocalPlayer;
        if (localPlayer == null || station == null || exitRequested)
        {
            return;
        }

        bool isLocalOccupant = occupantPlayerId == localPlayer.playerId ||
            (controller != null && controller.syncedDriverPlayerId == localPlayer.playerId);
        if (!isLocalOccupant)
        {
            return;
        }

        if (enteredAtTime >= 0f && Time.time - enteredAtTime < entryExitGracePeriod)
        {
            return;
        }

        exitRequested = true;
        station.ExitStation(localPlayer);
    }

    public override void OnPlayerRespawn(VRCPlayerApi player)
    {
        RestoreAvatarFit(player);
    }

    private void OnDisable()
    {
        RestoreAvatarFit(Networking.LocalPlayer);
    }
}
