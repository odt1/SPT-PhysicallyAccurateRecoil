namespace PhysicallyAccurateRecoil.Core;

/// <summary>
/// Single source of truth for posture and support stance modifiers shared by
/// RecoilSimulator and WeaponHandlingModel. Eliminates duplicated Stance switch tables
/// across recoil bracing, gravity offloading, handling sway, and firing stamina load.
/// </summary>
public readonly struct StanceProfile
{
    public readonly double MassMult;
    public readonly double StiffMult;
    public readonly double DampMult;
    public readonly double YieldMult;

    /// <summary>
    /// Gravity load factor for offhand cantilever recoil instability (1.0 standing, 0.45 crouched, 0.0 supported).
    /// </summary>
    public readonly double RecoilGravitySupport;

    /// <summary>
    /// Gravity load factor for ADS hoist effort and top-heavy roll handling (1.0 standing -> 0.25 loaded bipod).
    /// </summary>
    public readonly double HandlingGravitySupport;

    /// <summary>
    /// Swing and roll sway posture multiplier for WeaponHandlingModel.
    /// </summary>
    public readonly double SwingPosture;

    /// <summary>
    /// Roll cant recoil multiplier for offhand top-heavy / rail-clutter twist.
    /// </summary>
    public readonly double RollRecoilPosture;

    /// <summary>
    /// Firing stamina arm load fraction when ADS vs point-firing (hipfire).
    /// </summary>
    public readonly double FiringArmLoadAds;
    public readonly double FiringArmLoadHip;

    /// <summary>
    /// True when the weapon rests on ground, cover, or a bipod (Prone, Mounted, Bipod).
    /// </summary>
    public readonly bool IsSupported;

    public StanceProfile(
        double massMult,
        double stiffMult,
        double dampMult,
        double yieldMult,
        double recoilGravitySupport,
        double handlingGravitySupport,
        double swingPosture,
        double rollRecoilPosture,
        double firingArmLoadAds,
        double firingArmLoadHip,
        bool isSupported)
    {
        MassMult = massMult;
        StiffMult = stiffMult;
        DampMult = dampMult;
        YieldMult = yieldMult;
        RecoilGravitySupport = recoilGravitySupport;
        HandlingGravitySupport = handlingGravitySupport;
        SwingPosture = swingPosture;
        RollRecoilPosture = rollRecoilPosture;
        FiringArmLoadAds = firingArmLoadAds;
        FiringArmLoadHip = firingArmLoadHip;
        IsSupported = isSupported;
    }

    public static readonly StanceProfile Standing = new(
        massMult: 1.00, stiffMult: 1.00, dampMult: 1.00, yieldMult: 1.00,
        recoilGravitySupport: 1.00, handlingGravitySupport: 1.00, swingPosture: 1.00, rollRecoilPosture: 1.00,
        firingArmLoadAds: 1.00, firingArmLoadHip: 0.80, isSupported: false);

    public static readonly StanceProfile Crouched = new(
        massMult: 1.30, stiffMult: 1.32, dampMult: 1.05, yieldMult: 0.74,
        recoilGravitySupport: 0.45, handlingGravitySupport: 0.65, swingPosture: 0.78, rollRecoilPosture: 0.50,
        firingArmLoadAds: 0.68, firingArmLoadHip: 0.56, isSupported: false);

    public static readonly StanceProfile Prone = new(
        massMult: 1.85, stiffMult: 1.90, dampMult: 1.12, yieldMult: 0.42,
        recoilGravitySupport: 0.00, handlingGravitySupport: 0.35, swingPosture: 0.42, rollRecoilPosture: 0.20,
        firingArmLoadAds: 0.25, firingArmLoadHip: 0.25, isSupported: true);

    public static readonly StanceProfile Mounted = new(
        massMult: 2.60, stiffMult: 2.75, dampMult: 1.18, yieldMult: 0.28,
        recoilGravitySupport: 0.00, handlingGravitySupport: 0.35, swingPosture: 0.35, rollRecoilPosture: 0.20,
        firingArmLoadAds: 0.22, firingArmLoadHip: 0.22, isSupported: true);

    public static readonly StanceProfile BipodLoaded = new(
        massMult: 3.40, stiffMult: 3.50, dampMult: 1.22, yieldMult: 0.16,
        recoilGravitySupport: 0.00, handlingGravitySupport: 0.25, swingPosture: 0.25, rollRecoilPosture: 0.20,
        firingArmLoadAds: 0.12, firingArmLoadHip: 0.12, isSupported: true);

    public static readonly StanceProfile BipodUnloaded = new(
        massMult: 2.20, stiffMult: 2.20, dampMult: 0.78, yieldMult: 0.38,
        recoilGravitySupport: 0.00, handlingGravitySupport: 0.35, swingPosture: 0.42, rollRecoilPosture: 0.20,
        firingArmLoadAds: 0.28, firingArmLoadHip: 0.28, isSupported: true);

    public static StanceProfile Get(Stance stance) => stance switch
    {
        Stance.Crouched => Crouched,
        Stance.Prone => Prone,
        Stance.Mounted => Mounted,
        Stance.BipodLoaded => BipodLoaded,
        Stance.BipodUnloaded => BipodUnloaded,
        _ => Standing,
    };
}
