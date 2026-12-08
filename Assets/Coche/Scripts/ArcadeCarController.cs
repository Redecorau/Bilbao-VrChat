using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon.Common;
using VRC.Udon.Common.Interfaces;

[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
public class ArcadeCarController : UdonSharpBehaviour
{
    [Header("Vehicle components")]
    public Rigidbody body;
    public VRCObjectSync objectSync;
    public Transform visualRoot;
    public CarSeat driverSeat;

    [Header("Drift effects")]
    public ParticleSystem rearLeftSmoke;
    public ParticleSystem rearRightSmoke;
    public ParticleSystem speedLines;
    public AudioSource windAudio;
    public float smokeActivationSpeed = 3.5f;
    public float speedLinesActivationSpeed = 21f;
    public float windMaxVolume = 0.15f;

    [Header("Input and visual smoothing")]
    public float throttleResponseTime = 0.16f;
    public float steeringResponseTime = 0.10f;
    public float driftTransitionSpeed = 9f;
    public float visualSmoothingSpeed = 12f;

    [Header("Braking and stability")]
    public float serviceBrakeDeceleration = 12f;
    public float rollingResistance = 0.06f;
    public float aerodynamicDrag = 0.0015f;
    public float antiRollStrength = 2600f;

    [Header("Suspension probes and wheel pivots")]
    public Transform probeFrontLeft;
    public Transform probeFrontRight;
    public Transform probeRearLeft;
    public Transform probeRearRight;
    public Transform wheelFrontLeft;
    public Transform wheelFrontRight;
    public Transform wheelRearLeft;
    public Transform wheelRearRight;
    public Transform tireFrontLeft;
    public Transform tireFrontRight;
    public Transform tireRearLeft;
    public Transform tireRearRight;

    [Header("Suspension")]
    public int groundMask = 2048;
    public float wheelRadius = 0.34f;
    public float suspensionRestLength = 0.42f;
    public float suspensionTravel = 0.26f;
    public float springStrength = 24000f;
    public float damperStrength = 2800f;

    [Header("Arcade handling")]
    public float engineForce = 9000f;
    public float maximumSpeed = 30f;
    public float reverseMaximumSpeed = 8f;
    public float normalLateralGrip = 5f;
    public float driftLateralGrip = 0.9f;
    public float maximumYawRate = 1.25f;
    public float steeringResponse = 5f;
    public float driftSteeringMultiplier = 1.35f;
    public float driftYawMultiplier = 0.6f;
    public float driftEntryKick = 0f;
    public float driftSpeedScrub = 0.20f;
    public float downforce = 0.8f;
    public float groundAlignmentStrength = 12f;
    public float maximumWheelSteerAngle = 30f;
    public float bodyLeanAngle = 9f;
    public float resetHeight = -50f;

    [Header("Network state")]
    [UdonSynced] public int syncedDriverPlayerId = -1;
    [UdonSynced] private float syncedSteering;
    [UdonSynced] private float syncedForwardSpeed;
    [UdonSynced] private float syncedBodyRoll;
    [UdonSynced] private float syncedFrontLeftCompression;
    [UdonSynced] private float syncedFrontRightCompression;
    [UdonSynced] private float syncedRearLeftCompression;
    [UdonSynced] private float syncedRearRightCompression;
    [UdonSynced] private bool syncedDrifting;

    private float throttleInput;
    private float steeringInput;
    private float targetThrottleInput;
    private float targetSteeringInput;
    private float driftAmount;
    private float visualSteering;
    private float visualBodyRoll;
    private float visualFrontLeftCompression;
    private float visualFrontRightCompression;
    private float visualRearLeftCompression;
    private float visualRearRightCompression;
    private bool driftInput;
    private int localDriverPlayerId = -1;
    private Vector3 surfaceNormalSum;
    private int groundedWheelCount;
    private Vector3 initialPosition;
    private Quaternion initialRotation;
    private float wheelSpinAngle;
    private float upsideDownTimer;

    private void Start()
    {
        if (body == null)
        {
            body = GetComponent<Rigidbody>();
        }

        if (objectSync == null)
        {
            objectSync = GetComponent<VRCObjectSync>();
        }

        initialPosition = transform.position;
        initialRotation = transform.rotation;

        if (body != null)
        {
            body.centerOfMass = new Vector3(0f, -0.35f, 0f);
            body.maxAngularVelocity = 4.5f;
        }

        // sin conductor la suspension no actua y el coche caia sobre la carroceria con las ruedas hundidas:
        // se deja apoyado sobre las ruedas (compresion de reposo) y aparcado, como al bajarse
        if (syncedDriverPlayerId < 0 && body != null)
        {
            float compresionReposo = Mathf.Clamp(body.mass * 9.81f / (4f * Mathf.Max(1f, springStrength)), 0f, suspensionTravel);
            syncedFrontLeftCompression = compresionReposo;
            syncedFrontRightCompression = compresionReposo;
            syncedRearLeftCompression = compresionReposo;
            syncedRearRightCompression = compresionReposo;
            visualFrontLeftCompression = compresionReposo;
            visualFrontRightCompression = compresionReposo;
            visualRearLeftCompression = compresionReposo;
            visualRearRightCompression = compresionReposo;

            if (Networking.IsOwner(gameObject))
            {
                ApoyarSobreRuedas(compresionReposo);
                ParkVehicle();
                if (objectSync != null)
                {
                    objectSync.TeleportTo(transform);
                }
            }
        }

        UpdateWheelVisuals(0f);
    }

    private void Update()
    {
        float forwardSpeedForVisuals = Networking.IsOwner(gameObject) && body != null
            ? Vector3.Dot(body.velocity, transform.forward)
            : syncedForwardSpeed;

        UpdateWheelVisuals(forwardSpeedForVisuals);

        bool smokeShouldPlay = (syncedDrifting || (Networking.IsOwner(gameObject) && driftInput)) && Mathf.Abs(forwardSpeedForVisuals) > smokeActivationSpeed;
        SetParticlesPlaying(rearLeftSmoke, smokeShouldPlay);
        SetParticlesPlaying(rearRightSmoke, smokeShouldPlay);
        SetParticlesPlaying(speedLines, Mathf.Abs(forwardSpeedForVisuals) > speedLinesActivationSpeed);

        float windRatio = Mathf.Clamp01((Mathf.Abs(forwardSpeedForVisuals) - 6f) / 24f);
        if (windAudio != null)
        {
            windAudio.volume = windMaxVolume * windRatio * windRatio;
            windAudio.pitch = Mathf.Lerp(0.85f, 1.45f, windRatio);
            if (windRatio > 0.05f && !windAudio.isPlaying)
            {
                windAudio.Play();
            }
            else if (windRatio <= 0.05f && windAudio.isPlaying)
            {
                windAudio.Stop();
            }
        }

        if (Networking.IsOwner(gameObject) && body != null && body.position.y < initialPosition.y - Mathf.Abs(resetHeight))
        {
            ResetVehicle();
        }
    }

    private void FixedUpdate()
    {
        if (body == null || body.isKinematic || !Networking.IsOwner(gameObject) || syncedDriverPlayerId < 0)
        {
            return;
        }

        float fixedDelta = Time.fixedDeltaTime;
        throttleInput = Mathf.MoveTowards(throttleInput, targetThrottleInput, fixedDelta / Mathf.Max(0.01f, throttleResponseTime));
        steeringInput = Mathf.MoveTowards(steeringInput, targetSteeringInput, fixedDelta / Mathf.Max(0.01f, steeringResponseTime));
        float previousDriftAmount = driftAmount;
        driftAmount = Mathf.MoveTowards(driftAmount, driftInput ? 1f : 0f, driftTransitionSpeed * fixedDelta);

        float forwardSpeed = Vector3.Dot(body.velocity, transform.forward);
        if (driftAmount > previousDriftAmount + 0.08f && Mathf.Abs(forwardSpeed) > 6f && Mathf.Abs(steeringInput) > 0.2f)
        {
            body.AddTorque(transform.up * (steeringInput * driftEntryKick), ForceMode.VelocityChange);
        }

        surfaceNormalSum = Vector3.zero;
        groundedWheelCount = 0;

        syncedFrontLeftCompression = ApplySuspension(probeFrontLeft, wheelFrontLeft);
        syncedFrontRightCompression = ApplySuspension(probeFrontRight, wheelFrontRight);
        syncedRearLeftCompression = ApplySuspension(probeRearLeft, wheelRearLeft);
        syncedRearRightCompression = ApplySuspension(probeRearRight, wheelRearRight);
        ApplyAntiRoll(probeFrontLeft, probeFrontRight, syncedFrontLeftCompression, syncedFrontRightCompression);
        ApplyAntiRoll(probeRearLeft, probeRearRight, syncedRearLeftCompression, syncedRearRightCompression);

        float lateralSpeed = Vector3.Dot(body.velocity, transform.right);
        bool opposingThrottle = Mathf.Abs(forwardSpeed) > 0.8f && targetThrottleInput * forwardSpeed < 0f;
        float driveThrottle = throttleInput;

        float speedLimit = forwardSpeed < -0.1f ? reverseMaximumSpeed : maximumSpeed;
        float speedRatio = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / Mathf.Max(1f, speedLimit));
        bool overSpeed = Mathf.Abs(forwardSpeed) >= speedLimit && driveThrottle * forwardSpeed > 0f;
        if (opposingThrottle)
        {
            body.AddForce(-transform.forward * Mathf.Sign(forwardSpeed) * serviceBrakeDeceleration, ForceMode.Acceleration);
        }
        else if (!overSpeed)
        {
            float driveForce = engineForce * (1f - 0.55f * speedRatio * speedRatio);
            body.AddForce(transform.forward * (driveThrottle * driveForce), ForceMode.Force);
        }

        body.AddForce(-body.velocity * rollingResistance, ForceMode.Acceleration);
        body.AddForce(-body.velocity * body.velocity.magnitude * aerodynamicDrag, ForceMode.Acceleration);

        float grip = Mathf.Lerp(normalLateralGrip, driftLateralGrip, driftAmount);
        body.AddForce(transform.right * (-lateralSpeed * grip), ForceMode.Acceleration);
        if (driftAmount > 0.1f)
        {
            body.AddForce(-body.velocity * (driftAmount * driftSpeedScrub), ForceMode.Acceleration);
        }

        float steeringMultiplier = Mathf.Lerp(1f, driftSteeringMultiplier, driftAmount);
        float wheelAngleRadians = steeringInput * steeringMultiplier * maximumWheelSteerAngle * Mathf.Deg2Rad;
        float yawFromBicycleModel = Mathf.Abs(forwardSpeed) > 0.15f
            ? (forwardSpeed / 2.1f) * Mathf.Tan(wheelAngleRadians)
            : 0f;

        float totalSpeedRatio = Mathf.Clamp01(body.velocity.magnitude / Mathf.Max(1f, speedLimit));
        float yawLimit = maximumYawRate * Mathf.Lerp(1f, 0.45f, totalSpeedRatio);
        float slipAngle = Mathf.Atan2(Mathf.Abs(lateralSpeed), Mathf.Max(0.1f, Mathf.Abs(forwardSpeed)));
        float slipFactor = 1f - Mathf.Clamp01(slipAngle / 0.9f);
        float driftYaw = driftAmount * slipFactor * steeringInput * maximumYawRate * driftYawMultiplier;
        float desiredYawRate = Mathf.Clamp(yawFromBicycleModel + driftYaw, -yawLimit, yawLimit);
        float currentYawRate = Vector3.Dot(body.angularVelocity, transform.up);
        body.AddTorque(transform.up * ((desiredYawRate - currentYawRate) * steeringResponse), ForceMode.Acceleration);

        body.AddForce(-transform.up * (forwardSpeed * forwardSpeed * downforce), ForceMode.Force);

        if (groundedWheelCount > 0)
        {
            Vector3 averageGroundNormal = (surfaceNormalSum / groundedWheelCount).normalized;
            Vector3 alignTorque = Vector3.Cross(transform.up, averageGroundNormal) * groundAlignmentStrength;
            body.AddTorque(alignTorque, ForceMode.Acceleration);
        }

        float upwardDot = Vector3.Dot(transform.up, Vector3.up);
        if (upwardDot < 0.15f)
        {
            upsideDownTimer += fixedDelta;
            if (upsideDownTimer > 1.2f)
            {
                body.AddForce(Vector3.up * 4f, ForceMode.VelocityChange);
            }
            if (upsideDownTimer > 5f)
            {
                RecoverVehicle();
                upsideDownTimer = 0f;
            }
        }
        else
        {
            upsideDownTimer = 0f;
        }

        syncedSteering = steeringInput;
        syncedForwardSpeed = forwardSpeed;
        syncedBodyRoll = Mathf.Clamp(-steeringInput * bodyLeanAngle - lateralSpeed * 1.1f, -14f, 14f);
        syncedDrifting = driftAmount > 0.55f;
    }

    private float ApplySuspension(Transform probe, Transform wheelPivot)
    {
        if (probe == null || wheelPivot == null || body == null)
        {
            return 0f;
        }

        float compression = 0f;
        Vector3 origin = probe.position;
        Vector3 castDirection = -transform.up;
        float castDistance = suspensionRestLength + suspensionTravel + wheelRadius;
        RaycastHit hit;

        if (Physics.Raycast(origin, castDirection, out hit, castDistance, groundMask, QueryTriggerInteraction.Ignore))
        {
            float suspensionLength = hit.distance - wheelRadius;
            compression = Mathf.Clamp(suspensionRestLength - suspensionLength, 0f, suspensionTravel);

            Vector3 pointVelocity = body.GetPointVelocity(hit.point);
            float velocityAlongNormal = Vector3.Dot(pointVelocity, hit.normal);
            float springForce = Mathf.Max(0f, springStrength * compression - damperStrength * velocityAlongNormal);
            body.AddForceAtPosition(hit.normal * springForce, hit.point, ForceMode.Force);
            surfaceNormalSum += hit.normal;
            groundedWheelCount++;
        }
        else
        {
            compression = -suspensionTravel;
        }

        return compression;
    }

    private void ApplyAntiRoll(Transform leftProbe, Transform rightProbe, float leftCompression, float rightCompression)
    {
        if (leftProbe == null || rightProbe == null || antiRollStrength <= 0f)
        {
            return;
        }

        float groundedLeftCompression = Mathf.Clamp(leftCompression, 0f, suspensionTravel);
        float groundedRightCompression = Mathf.Clamp(rightCompression, 0f, suspensionTravel);
        float antiRollForce = (groundedLeftCompression - groundedRightCompression) * antiRollStrength;
        body.AddForceAtPosition(-transform.up * antiRollForce, leftProbe.position, ForceMode.Force);
        body.AddForceAtPosition(transform.up * antiRollForce, rightProbe.position, ForceMode.Force);
    }

    private void UpdateWheelVisuals(float forwardSpeed)
    {
        float wheelDelta = Time.deltaTime;
        float visualBlend = 1f - Mathf.Exp(-visualSmoothingSpeed * wheelDelta);
        wheelSpinAngle = Mathf.Repeat(wheelSpinAngle + (forwardSpeed / Mathf.Max(0.1f, wheelRadius)) * wheelDelta * Mathf.Rad2Deg, 360f);
        visualSteering = Mathf.Lerp(visualSteering, syncedSteering, visualBlend);
        visualBodyRoll = Mathf.Lerp(visualBodyRoll, syncedBodyRoll, visualBlend);
        visualFrontLeftCompression = Mathf.Lerp(visualFrontLeftCompression, syncedFrontLeftCompression, visualBlend);
        visualFrontRightCompression = Mathf.Lerp(visualFrontRightCompression, syncedFrontRightCompression, visualBlend);
        visualRearLeftCompression = Mathf.Lerp(visualRearLeftCompression, syncedRearLeftCompression, visualBlend);
        visualRearRightCompression = Mathf.Lerp(visualRearRightCompression, syncedRearRightCompression, visualBlend);

        UpdateWheel(wheelFrontLeft, tireFrontLeft, visualFrontLeftCompression, visualSteering, wheelSpinAngle);
        UpdateWheel(wheelFrontRight, tireFrontRight, visualFrontRightCompression, visualSteering, wheelSpinAngle);
        UpdateWheel(wheelRearLeft, tireRearLeft, visualRearLeftCompression, 0f, wheelSpinAngle);
        UpdateWheel(wheelRearRight, tireRearRight, visualRearRightCompression, 0f, wheelSpinAngle);

        if (visualRoot != null)
        {
            visualRoot.localRotation = Quaternion.Euler(0f, 0f, visualBodyRoll);
        }

    }

    private void UpdateWheel(Transform wheelPivot, Transform tire, float compression, float steering, float spin)
    {
        if (wheelPivot == null)
        {
            return;
        }

        Vector3 localPosition = wheelPivot.localPosition;
        Transform probe = GetProbeForWheel(wheelPivot);
        if (probe != null)
        {
            localPosition.y = probe.localPosition.y - suspensionRestLength + compression;
            wheelPivot.localPosition = localPosition;
        }

        wheelPivot.localRotation = Quaternion.Euler(0f, steering * maximumWheelSteerAngle, 0f);
        if (tire != null)
        {
            tire.localRotation = Quaternion.Euler(spin, 0f, 0f);
        }
    }

    private Transform GetProbeForWheel(Transform wheelPivot)
    {
        if (wheelPivot == wheelFrontLeft) return probeFrontLeft;
        if (wheelPivot == wheelFrontRight) return probeFrontRight;
        if (wheelPivot == wheelRearLeft) return probeRearLeft;
        if (wheelPivot == wheelRearRight) return probeRearRight;
        return null;
    }


    private void SetParticlesPlaying(ParticleSystem smoke, bool shouldPlay)
    {
        if (smoke == null)
        {
            return;
        }

        if (shouldPlay && !smoke.isPlaying)
        {
            smoke.Play();
        }
        else if (!shouldPlay && smoke.isPlaying)
        {
            smoke.Stop();
        }
    }

    public bool CanSeatPlayer()
    {
        VRCPlayerApi localPlayer = Networking.LocalPlayer;
        return localPlayer != null &&
               (syncedDriverPlayerId < 0 || syncedDriverPlayerId == localPlayer.playerId);
    }

    public void NotifyStationEntered(int playerId, bool isLocalPlayer)
    {
        if (isLocalPlayer)
        {
            localDriverPlayerId = playerId;
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (localPlayer != null)
            {
                Networking.SetOwner(localPlayer, gameObject);
            }

            if (Networking.IsOwner(gameObject))
            {
                syncedDriverPlayerId = playerId;
                UnparkVehicle();
            }
            SendCustomEventDelayedSeconds(nameof(ConfirmLocalDriverEntered), 0.25f);
            return;
        }

        if (Networking.IsOwner(gameObject))
        {
            syncedDriverPlayerId = playerId;
            UnparkVehicle();
        }
    }

    public void NotifyStationExited(int playerId, bool isLocalPlayer)
    {
        if (isLocalPlayer)
        {
            localDriverPlayerId = -1;
            throttleInput = 0f;
            steeringInput = 0f;
            targetThrottleInput = 0f;
            targetSteeringInput = 0f;
            driftInput = false;
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (localPlayer != null)
            {
                Networking.SetOwner(localPlayer, gameObject);
            }
        }

        if (!Networking.IsOwner(gameObject))
        {
            if (isLocalPlayer)
            {
                SendCustomEventDelayedSeconds(nameof(ConfirmLocalDriverExited), 0.25f);
            }
            return;
        }

        if (syncedDriverPlayerId == playerId)
        {
            syncedDriverPlayerId = -1;
            ParkVehicle();
        }
    }

    public void ConfirmLocalDriverEntered()
    {
        VRCPlayerApi localPlayer = Networking.LocalPlayer;
        if (localPlayer == null || localDriverPlayerId != localPlayer.playerId)
        {
            return;
        }

        Networking.SetOwner(localPlayer, gameObject);
        if (Networking.IsOwner(gameObject))
        {
            syncedDriverPlayerId = localPlayer.playerId;
            UnparkVehicle();
        }
    }

    public void ConfirmLocalDriverExited()
    {
        VRCPlayerApi localPlayer = Networking.LocalPlayer;
        if (localPlayer == null || localDriverPlayerId >= 0)
        {
            return;
        }

        Networking.SetOwner(localPlayer, gameObject);
        if (Networking.IsOwner(gameObject))
        {
            syncedDriverPlayerId = -1;
            ParkVehicle();
        }
    }

    private void ParkVehicle()
    {
        if (body == null || !Networking.IsOwner(gameObject))
        {
            return;
        }

        throttleInput = 0f;
        steeringInput = 0f;
        targetThrottleInput = 0f;
        targetSteeringInput = 0f;
        driftAmount = 0f;
        driftInput = false;
        syncedForwardSpeed = 0f;
        syncedSteering = 0f;
        syncedBodyRoll = 0f;
        syncedDrifting = false;
        body.velocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.useGravity = false;
        if (objectSync != null)
        {
            objectSync.SetGravity(false);
            objectSync.SetKinematic(true);
        }
        body.isKinematic = true;
    }

    private void UnparkVehicle()
    {
        if (body == null || !Networking.IsOwner(gameObject))
        {
            return;
        }

        body.useGravity = true;
        body.isKinematic = false;
        if (objectSync != null)
        {
            objectSync.SetGravity(true);
            objectSync.SetKinematic(false);
        }
        body.WakeUp();
    }

    // pone el pivote a la altura justa para que las ruedas toquen el suelo (capa groundMask) bajo el coche
    private void ApoyarSobreRuedas(float compresion)
    {
        if (probeFrontLeft == null)
        {
            return;
        }

        float alturaSonda = Vector3.Dot(probeFrontLeft.position - transform.position, transform.up);
        float alturaPivote = -alturaSonda + suspensionRestLength - compresion + wheelRadius;
        RaycastHit hit;
        if (Physics.Raycast(transform.position + Vector3.up * 2f, Vector3.down, out hit, 60f, groundMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 sitio = hit.point + Vector3.up * alturaPivote;
            transform.position = sitio;
            body.position = sitio;
            initialPosition = sitio;
        }
    }

    private void RecoverVehicle()
    {
        if (body == null || !Networking.IsOwner(gameObject))
        {
            return;
        }

        Vector3 origin = body.position + Vector3.up * 0.5f;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 40f, groundMask, QueryTriggerInteraction.Ignore))
        {
            body.position = hit.point + Vector3.up * 1.2f;
        }
        else
        {
            body.position = initialPosition + Vector3.up * 1.5f;
        }

        body.rotation = Quaternion.LookRotation(transform.forward.normalized, Vector3.up);
        body.velocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.WakeUp();

        if (objectSync != null)
        {
            objectSync.TeleportTo(transform);
        }
    }

    private void ResetVehicle()
    {
        if (body == null || !Networking.IsOwner(gameObject))
        {
            return;
        }

        Vector3 targetPosition = initialPosition + Vector3.up * 1.5f;
        body.velocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        transform.position = targetPosition;
        transform.rotation = initialRotation;
        if (objectSync != null)
        {
            objectSync.TeleportTo(transform);
        }
    }

    // para en seco (lo llama PanelesBilbao al coger una moneda de informacion); solo el dueno mueve el coche
    public void Frenar()
    {
        if (body == null || body.isKinematic || !Networking.IsOwner(gameObject))
        {
            return;
        }

        body.velocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        throttleInput = 0f;
        targetThrottleInput = 0f;
        driftAmount = 0f;
        driftInput = false;
    }

    public override void InputMoveVertical(float value, UdonInputEventArgs args)
    {
        if (IsLocalDriver())
        {
            targetThrottleInput = Mathf.Clamp(value, -1f, 1f);
        }
    }

    public override void InputMoveHorizontal(float value, UdonInputEventArgs args)
    {
        if (IsLocalDriver())
        {
            targetSteeringInput = Mathf.Clamp(value, -1f, 1f);
        }
    }

    public override void InputJump(bool value, UdonInputEventArgs args)
    {
        if (IsLocalDriver())
        {
            driftInput = value;
        }
    }

    private bool IsLocalDriver()
    {
        VRCPlayerApi localPlayer = Networking.LocalPlayer;
        return localPlayer != null && localPlayer.playerId == syncedDriverPlayerId && Networking.IsOwner(gameObject);
    }

    public override void OnPlayerLeft(VRCPlayerApi player)
    {
        if (!Networking.IsOwner(gameObject) || player == null)
        {
            return;
        }

        if (syncedDriverPlayerId == player.playerId)
        {
            syncedDriverPlayerId = -1;
            localDriverPlayerId = -1;
            ParkVehicle();
        }

    }

    public override void OnOwnershipTransferred(VRCPlayerApi newOwner)
    {
        if (newOwner == null || !newOwner.isLocal)
        {
            return;
        }

        if (localDriverPlayerId >= 0)
        {
            syncedDriverPlayerId = localDriverPlayerId;
            UnparkVehicle();
        }
        else if (syncedDriverPlayerId < 0 && body != null && !body.isKinematic)
        {
            ParkVehicle();
        }
    }
}

