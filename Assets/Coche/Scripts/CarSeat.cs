using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon.Common;

public class CarSeat : UdonSharpBehaviour
{
    public ArcadeCarController controller;
    public VRC.SDK3.Components.VRCStation station;
    public bool isDriverSeat;

    [Header("Exit behavior")]
    public float entryExitGracePeriod = 0.3f;

    private int occupantPlayerId = -1;
    private bool exitRequested;
    private float enteredAtTime = -1f;

    public override void Interact()
    {
        VRCPlayerApi localPlayer = Networking.LocalPlayer;
        if (localPlayer == null || controller == null || station == null)
        {
            return;
        }

        bool alreadyOccupyingThisSeat = occupantPlayerId == localPlayer.playerId ||
            (isDriverSeat
                ? controller.syncedDriverPlayerId == localPlayer.playerId
                : controller.syncedPassengerPlayerId == localPlayer.playerId);
        if (alreadyOccupyingThisSeat || !controller.CanSeatPlayer(isDriverSeat))
        {
            return;
        }

        if (isDriverSeat)
        {
            Networking.SetOwner(localPlayer, controller.gameObject);
        }

        localPlayer.UseAttachedStation();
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
            controller.NotifyStationEntered(isDriverSeat, player.playerId, player.isLocal);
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

        if (player.isLocal)
        {
            enteredAtTime = -1f;
        }
        exitRequested = false;

        if (controller != null)
        {
            controller.NotifyStationExited(isDriverSeat, player.playerId, player.isLocal);
        }
    }

    public override void InputUse(bool value, UdonInputEventArgs args)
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

        bool isLocalOccupant = occupantPlayerId == localPlayer.playerId;
        if (!isLocalOccupant && controller != null)
        {
            isLocalOccupant = isDriverSeat
                ? controller.syncedDriverPlayerId == localPlayer.playerId
                : controller.syncedPassengerPlayerId == localPlayer.playerId;
        }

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
}
