using System;

namespace PhysicallyAccurateRecoil.Core;

/// <summary>
/// Debounces single-frame stair/curb micro-hops out of <see cref="PhysicsOperatorState.IsAirborne"/>
/// while immediately flagging true jumps and falls via vertical velocity. Zero heap allocations.
/// </summary>
public struct AirborneDebouncer
{
    public const double DefaultOffGroundDelayS = 0.16;
    public const double DefaultVerticalSpeedThresholdMps = 1.25;

    public double OffGroundTimerS { get; private set; }
    public bool IsAirborne { get; private set; }

    public void Reset()
    {
        OffGroundTimerS = 0.0;
        IsAirborne = false;
    }

    public bool Update(bool isGrounded, bool isMounted, double verticalSpeedMps, double dtSeconds)
    {
        if (isGrounded || isMounted)
        {
            OffGroundTimerS = 0.0;
            IsAirborne = false;
            return false;
        }

        double dt = SafeMath.FiniteClamp(dtSeconds, 0.0, 0.10, 0.0);
        OffGroundTimerS += dt;
        double absVy = SafeMath.IsFinite(verticalSpeedMps) ? Math.Abs(verticalSpeedMps) : 0.0;
        IsAirborne = OffGroundTimerS >= DefaultOffGroundDelayS || absVy > DefaultVerticalSpeedThresholdMps;
        return IsAirborne;
    }
}

/// <summary>
/// Exact 2D orthogonal frame rotation between leaned weapon axes and world-horizon camera axes,
/// plus pure-math camera-up roll extraction around the aim-forward axis.
/// Sign convention: positive <c>leanRollRad</c> is clockwise looking forward (leaning RIGHT, camera-up tilted toward world-right).
/// </summary>
public static class LeanFrameRotation
{
    public const double RollDeadzoneRad = 0.0175;   // ~1.0 deg (ignores walking head-bob)
    public const double MaxLeanRollRad = 0.45;      // ~25.8 deg
    public const double MaxProneRollRad = 1.22;     // ~70.0 deg (prone Alt+Q/E side roll)
    public const double RotationEpsilonRad = 0.015; // ~0.86 deg bypass threshold

    public static void WeaponToWorld(
        double weaponUpDeg,
        double weaponRightDeg,
        double leanRollRad,
        out double worldUpDeg,
        out double worldRightDeg)
    {
        if (!SafeMath.IsFinite(leanRollRad) || Math.Abs(leanRollRad) <= RotationEpsilonRad)
        {
            worldUpDeg = weaponUpDeg;
            worldRightDeg = weaponRightDeg;
            return;
        }

        double c = Math.Cos(leanRollRad);
        double s = Math.Sin(leanRollRad);
        worldUpDeg = weaponUpDeg * c - weaponRightDeg * s;
        worldRightDeg = weaponUpDeg * s + weaponRightDeg * c;
    }

    public static void WorldToWeapon(
        double worldUpDeg,
        double worldRightDeg,
        double leanRollRad,
        out double weaponUpDeg,
        out double weaponRightDeg)
    {
        if (!SafeMath.IsFinite(leanRollRad) || Math.Abs(leanRollRad) <= RotationEpsilonRad)
        {
            weaponUpDeg = worldUpDeg;
            weaponRightDeg = worldRightDeg;
            return;
        }

        double c = Math.Cos(leanRollRad);
        double s = Math.Sin(leanRollRad);
        weaponUpDeg = worldUpDeg * c + worldRightDeg * s;
        weaponRightDeg = -worldUpDeg * s + worldRightDeg * c;
    }

    /// <summary>
    /// Computes the true camera roll angle around the forward vector in Unity's left-handed frame
    /// (<c>Cross(Up, Forward) = Right</c>). Pitch rotations (including cheek-shock pitch recoil) leave
    /// <c>camUp</c> strictly in the <c>(refUp, camFwd)</c> plane, so roll extraction has zero pitch-recoil feedback.
    /// Returns <c>false</c> near the vertical gimbal pole (<c>|camFwdY| &gt;= 0.94</c>) or on degenerate inputs.
    /// </summary>
    public static bool TryComputeCameraRollRad(
        double camUpX, double camUpY, double camUpZ,
        double camFwdX, double camFwdY, double camFwdZ,
        out double rollRad,
        double maxRollRad = MaxLeanRollRad)
    {
        rollRad = 0.0;

        double fMagSq = camFwdX * camFwdX + camFwdY * camFwdY + camFwdZ * camFwdZ;
        double uMagSq = camUpX * camUpX + camUpY * camUpY + camUpZ * camUpZ;
        if (!SafeMath.IsFinite(fMagSq) || !SafeMath.IsFinite(uMagSq) || fMagSq < 1e-6 || uMagSq < 1e-6)
            return false;

        double invF = 1.0 / Math.Sqrt(fMagSq);
        double fx = camFwdX * invF;
        double fy = camFwdY * invF;
        double fz = camFwdZ * invF;

        // Avoid vertical gimbal pole (+/- 70 deg pitch)
        if (Math.Abs(fy) >= 0.94)
            return false;

        // Project world up (0, 1, 0) onto the plane perpendicular to camFwd
        double rux = -fy * fx;
        double ruy = 1.0 - fy * fy;
        double ruz = -fy * fz;
        double ruMagSq = rux * rux + ruy * ruy + ruz * ruz;
        if (ruMagSq < 1e-6)
            return false;
        double invRu = 1.0 / Math.Sqrt(ruMagSq);
        rux *= invRu;
        ruy *= invRu;
        ruz *= invRu;

        // Unity left-handed right = Cross(refUp, camFwd)
        double rrx = ruy * fz - ruz * fy;
        double rry = ruz * fx - rux * fz;
        double rrz = rux * fy - ruy * fx;
        double rrMagSq = rrx * rrx + rry * rry + rrz * rrz;
        if (rrMagSq < 1e-6)
            return false;
        double invRr = 1.0 / Math.Sqrt(rrMagSq);
        rrx *= invRr;
        rry *= invRr;
        rrz *= invRr;

        double invU = 1.0 / Math.Sqrt(uMagSq);
        double ux = camUpX * invU;
        double uy = camUpY * invU;
        double uz = camUpZ * invU;

        double cosR = ux * rux + uy * ruy + uz * ruz;
        double sinR = ux * rrx + uy * rry + uz * rrz;
        double raw = Math.Atan2(sinR, cosR);
        if (!SafeMath.IsFinite(raw))
            return false;

        double safeMaxRoll = SafeMath.FiniteClamp(maxRollRad, RollDeadzoneRad, Math.PI, MaxLeanRollRad);
        rollRad = Math.Abs(raw) < RollDeadzoneRad
            ? 0.0
            : SafeMath.Clamp(raw, -safeMaxRoll, safeMaxRoll);
        return true;
    }
}
