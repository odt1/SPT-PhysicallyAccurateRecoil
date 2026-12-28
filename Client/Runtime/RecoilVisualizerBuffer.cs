using System;
using PhysicallyAccurateRecoil.Client.Config;
using PhysicallyAccurateRecoil.Core;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.Runtime;

internal static partial class RecoilController
{
    public readonly struct BurstSummary
    {
        public readonly string WeaponName;
        public readonly int Shots;
        public readonly double PeakFlipDeg;
        public readonly double PeakYawDeg;
        public readonly double PeakKickBackMm;
        public readonly double PeakPunchDeg;
        public readonly double TotalClimbDeg;
        public readonly double TotalYawDriftDeg;
        public readonly Stance Stance;
        public readonly bool Ads;
        public readonly bool IsLive;

        public BurstSummary(
            string weaponName,
            int shots,
            double peakFlipDeg,
            double peakYawDeg,
            double peakKickBackMm,
            double peakPunchDeg,
            double totalClimbDeg,
            double totalYawDriftDeg,
            Stance stance,
            bool ads,
            bool isLive)
        {
            WeaponName = weaponName;
            Shots = shots;
            PeakFlipDeg = peakFlipDeg;
            PeakYawDeg = peakYawDeg;
            PeakKickBackMm = peakKickBackMm;
            PeakPunchDeg = peakPunchDeg;
            TotalClimbDeg = totalClimbDeg;
            TotalYawDriftDeg = totalYawDriftDeg;
            Stance = stance;
            Ads = ads;
            IsLive = isLive;
        }
    }

    public readonly struct TraceSample
    {
        public readonly float RawPitchDeg;
        public readonly float RawYawDeg;
        public readonly float NetPitchDeg;
        public readonly float NetYawDeg;
        public readonly float CamPitchDeg;
        public readonly float CamYawDeg;

        public TraceSample(float rawPitchDeg, float rawYawDeg, float netPitchDeg, float netYawDeg, float camPitchDeg, float camYawDeg)
        {
            RawPitchDeg = rawPitchDeg;
            RawYawDeg = rawYawDeg;
            NetPitchDeg = netPitchDeg;
            NetYawDeg = netYawDeg;
            CamPitchDeg = camPitchDeg;
            CamYawDeg = camYawDeg;
        }
    }

    public readonly struct ShotSample
    {
        public readonly float RawPitchDeg;
        public readonly float RawYawDeg;
        public readonly float NetPitchDeg;
        public readonly float NetYawDeg;

        public ShotSample(float rawPitchDeg, float rawYawDeg, float netPitchDeg, float netYawDeg)
        {
            RawPitchDeg = rawPitchDeg;
            RawYawDeg = rawYawDeg;
            NetPitchDeg = netPitchDeg;
            NetYawDeg = netYawDeg;
        }
    }

    public readonly struct VisualizerTelemetry
    {
        public readonly bool HasTrace;
        public readonly bool IsLiveBurst;
        public readonly int TraceShots;
        public readonly float RawClimbPitchDeg;
        public readonly float RawClimbYawDeg;
        public readonly float RawMuzzlePitchDeg;
        public readonly float RawMuzzleYawDeg;
        public readonly float NetCamPitchDeg;
        public readonly float NetCamYawDeg;
        public readonly float NetMuzzlePitchDeg;
        public readonly float NetMuzzleYawDeg;
        public readonly float HandSplitPitchDeg;
        public readonly float HandSplitYawDeg;
        public readonly float MouseDownTotalDeg;
        public readonly float MouseSideNetRightDeg;
        public readonly float MouseLeftStrokeDeg;
        public readonly float MouseRightStrokeDeg;
        public readonly float MouseDownRateDegPerS;
        public readonly float MouseRightRateDegPerS;
        public readonly float AssistAutoCompPitchDeg;
        public readonly float AssistAutoCompYawDeg;
        public readonly float AssistAutoRecPitchDeg;
        public readonly float AssistAutoRecYawDeg;
        public readonly float CompAwareUnwoundPitchDeg;
        public readonly float CompAwareUnwoundYawDeg;
        public readonly float UncompRemainPitchDeg;
        public readonly float UncompRemainYawDeg;
        public readonly float ActiveReactionGain;
        public readonly float PeakPitchDeg;
        public readonly float PeakYawDeg;

        public VisualizerTelemetry(
            bool hasTrace,
            bool isLiveBurst,
            int traceShots,
            float rawClimbPitchDeg,
            float rawClimbYawDeg,
            float rawMuzzlePitchDeg,
            float rawMuzzleYawDeg,
            float netCamPitchDeg,
            float netCamYawDeg,
            float netMuzzlePitchDeg,
            float netMuzzleYawDeg,
            float handSplitPitchDeg,
            float handSplitYawDeg,
            float mouseDownTotalDeg,
            float mouseSideNetRightDeg,
            float mouseLeftStrokeDeg,
            float mouseRightStrokeDeg,
            float mouseDownRateDegPerS,
            float mouseRightRateDegPerS,
            float assistAutoCompPitchDeg,
            float assistAutoCompYawDeg,
            float assistAutoRecPitchDeg,
            float assistAutoRecYawDeg,
            float compAwareUnwoundPitchDeg,
            float compAwareUnwoundYawDeg,
            float uncompRemainPitchDeg,
            float uncompRemainYawDeg,
            float activeReactionGain,
            float peakPitchDeg,
            float peakYawDeg)
        {
            HasTrace = hasTrace;
            IsLiveBurst = isLiveBurst;
            TraceShots = traceShots;
            RawClimbPitchDeg = rawClimbPitchDeg;
            RawClimbYawDeg = rawClimbYawDeg;
            RawMuzzlePitchDeg = rawMuzzlePitchDeg;
            RawMuzzleYawDeg = rawMuzzleYawDeg;
            NetCamPitchDeg = netCamPitchDeg;
            NetCamYawDeg = netCamYawDeg;
            NetMuzzlePitchDeg = netMuzzlePitchDeg;
            NetMuzzleYawDeg = netMuzzleYawDeg;
            HandSplitPitchDeg = handSplitPitchDeg;
            HandSplitYawDeg = handSplitYawDeg;
            MouseDownTotalDeg = mouseDownTotalDeg;
            MouseSideNetRightDeg = mouseSideNetRightDeg;
            MouseLeftStrokeDeg = mouseLeftStrokeDeg;
            MouseRightStrokeDeg = mouseRightStrokeDeg;
            MouseDownRateDegPerS = mouseDownRateDegPerS;
            MouseRightRateDegPerS = mouseRightRateDegPerS;
            AssistAutoCompPitchDeg = assistAutoCompPitchDeg;
            AssistAutoCompYawDeg = assistAutoCompYawDeg;
            AssistAutoRecPitchDeg = assistAutoRecPitchDeg;
            AssistAutoRecYawDeg = assistAutoRecYawDeg;
            CompAwareUnwoundPitchDeg = compAwareUnwoundPitchDeg;
            CompAwareUnwoundYawDeg = compAwareUnwoundYawDeg;
            UncompRemainPitchDeg = uncompRemainPitchDeg;
            UncompRemainYawDeg = uncompRemainYawDeg;
            ActiveReactionGain = activeReactionGain;
            PeakPitchDeg = peakPitchDeg;
            PeakYawDeg = peakYawDeg;
        }
    }

    // Zero-allocation burst summary telemetry (emits 1 clean [Burst] line after firing settles when VerboseLogging=ON,
    // and keeps the last two bursts readable on the F8 Physics HUD for instant A/B build comparison)
    private static int _burstShots;
    private static double _burstIdleTimer;
    private static double _burstPeakHandP;
    private static double _burstPeakHandYAbs;
    private static double _burstPeakZmm;
    private static double _burstPeakShockDeg;
    private static double _burstTotalCamP;
    private static double _burstTotalCamY;
    private static Stance _burstStance;
    private static bool _burstAds;
    private static double _burstMinStam = 1.0;
    private static double _burstPeakMove;
    private static double _burstPeakMoveFwd;
    private static double _burstPeakMoveStrafe;
    private static double _burstTotalStamDrained;
    private static bool _burstAnyAirborne;
    private static bool _burstAnyBlindfire;
    private static BurstSummary _lastSettledBurst;
    private static BurstSummary _prevSettledBurst;

    // Zero-allocation Recoil & Compensation Visualizer ring buffers (fixed capacity, zero per-frame GC)
    private const int MaxTraceSamples = 240;
    private const int MaxShotSamples = 100;
    private static readonly TraceSample[] _visTrace = new TraceSample[MaxTraceSamples];
    private static readonly ShotSample[] _visShots = new ShotSample[MaxShotSamples];
    private static int _visTraceHead;
    private static int _visTraceCount;
    private static int _visShotHead;
    private static int _visShotCount;
    private static int _visTotalShots;
    private static bool _visHasStartRot;
    private static float _visStartCamYaw;
    private static float _visStartCamPitchDown;
    private static float _visRawTorsoP;
    private static float _visRawTorsoY;
    private static float _visLastRawMuzP;
    private static float _visLastRawMuzY;
    private static float _visLastCamP;
    private static float _visLastCamY;
    private static float _visLastMuzP;
    private static float _visLastMuzY;
    private static float _visMouseDownTotal;
    private static float _visMouseSideNetRight;
    private static float _visMouseLeftStroke;
    private static float _visMouseRightStroke;
    private static float _visMouseDownRate;
    private static float _visMouseRightRate;
    private static float _visAssistCompP;
    private static float _visAssistCompY;
    private static float _visAssistRecP;
    private static float _visAssistRecY;
    private static float _visCompAwareUnwoundP;
    private static float _visCompAwareUnwoundY;
    private static float _visPeakPitch = 4.0f;
    private static float _visPeakYaw = 2.5f;

    public static BurstSummary CurrentOrLastBurst => _burstShots > 0
        ? new BurstSummary(
            Simulator.Archetype.Name, _burstShots, _burstPeakHandP, _burstPeakHandYAbs,
            _burstPeakZmm, _burstPeakShockDeg, _burstTotalCamP, _burstTotalCamY,
            _burstStance, _burstAds, isLive: true)
        : _lastSettledBurst;

    public static BurstSummary PreviousBurst => _burstShots > 0 ? _lastSettledBurst : _prevSettledBurst;

    public static int VisTraceCount => _visTraceCount;
    public static int VisShotCount => _visShotCount;

    public static TraceSample GetVisTraceAt(int chronologicalIndex)
    {
        if (_visTraceCount <= 0 || chronologicalIndex < 0 || chronologicalIndex >= _visTraceCount)
            return default;
        int start = (_visTraceHead - _visTraceCount + MaxTraceSamples) % MaxTraceSamples;
        return _visTrace[(start + chronologicalIndex) % MaxTraceSamples];
    }

    public static ShotSample GetVisShotAt(int chronologicalIndex)
    {
        if (_visShotCount <= 0 || chronologicalIndex < 0 || chronologicalIndex >= _visShotCount)
            return default;
        int start = (_visShotHead - _visShotCount + MaxShotSamples) % MaxShotSamples;
        return _visShots[(start + chronologicalIndex) % MaxShotSamples];
    }

    public static VisualizerTelemetry GetVisualizerTelemetry()
    {
        return new VisualizerTelemetry(
            hasTrace: _visTraceCount > 0,
            isLiveBurst: _burstShots > 0,
            traceShots: _visTotalShots,
            rawClimbPitchDeg: _visRawTorsoP,
            rawClimbYawDeg: _visRawTorsoY,
            rawMuzzlePitchDeg: _visLastRawMuzP,
            rawMuzzleYawDeg: _visLastRawMuzY,
            netCamPitchDeg: _visLastCamP,
            netCamYawDeg: _visLastCamY,
            netMuzzlePitchDeg: _visLastMuzP,
            netMuzzleYawDeg: _visLastMuzY,
            handSplitPitchDeg: (float)_lastOutput.HandPitchDeg,
            handSplitYawDeg: (float)_lastOutput.HandYawDeg,
            mouseDownTotalDeg: _visMouseDownTotal,
            mouseSideNetRightDeg: _visMouseSideNetRight,
            mouseLeftStrokeDeg: _visMouseLeftStroke,
            mouseRightStrokeDeg: _visMouseRightStroke,
            mouseDownRateDegPerS: _visMouseDownRate,
            mouseRightRateDegPerS: _visMouseRightRate,
            assistAutoCompPitchDeg: _visAssistCompP,
            assistAutoCompYawDeg: _visAssistCompY,
            assistAutoRecPitchDeg: _visAssistRecP,
            assistAutoRecYawDeg: _visAssistRecY,
            compAwareUnwoundPitchDeg: _visCompAwareUnwoundP,
            compAwareUnwoundYawDeg: _visCompAwareUnwoundY,
            uncompRemainPitchDeg: (float)(Simulator.UncompPitchRad * SafeMath.RadToDeg),
            uncompRemainYawDeg: (float)(Simulator.UncompYawRad * SafeMath.RadToDeg),
            activeReactionGain: (float)Simulator.LastActiveGain,
            peakPitchDeg: _visPeakPitch,
            peakYawDeg: _visPeakYaw);
    }

    private static void ResetBurstStats()
    {
        _burstShots = 0;
        _burstIdleTimer = 0.0;
        _burstPeakHandP = 0.0;
        _burstPeakHandYAbs = 0.0;
        _burstPeakZmm = 0.0;
        _burstPeakShockDeg = 0.0;
        _burstTotalCamP = 0.0;
        _burstTotalCamY = 0.0;
        _burstMinStam = 1.0;
        _burstPeakMove = 0.0;
        _burstPeakMoveFwd = 0.0;
        _burstPeakMoveStrafe = 0.0;
        _burstTotalStamDrained = 0.0;
        _burstAnyAirborne = false;
        _burstAnyBlindfire = false;
    }

    private static void ClearVisualizerTrace(bool clearMouseRates)
    {
        _visTraceHead = 0;
        _visTraceCount = 0;
        _visShotHead = 0;
        _visShotCount = 0;
        _visTotalShots = 0;
        _visHasStartRot = false;
        _visRawTorsoP = 0f;
        _visRawTorsoY = 0f;
        _visLastRawMuzP = 0f;
        _visLastRawMuzY = 0f;
        _visLastCamP = 0f;
        _visLastCamY = 0f;
        _visLastMuzP = 0f;
        _visLastMuzY = 0f;
        _visMouseDownTotal = 0f;
        _visMouseSideNetRight = 0f;
        _visMouseLeftStroke = 0f;
        _visMouseRightStroke = 0f;
        _visAssistCompP = 0f;
        _visAssistCompY = 0f;
        _visAssistRecP = 0f;
        _visAssistRecY = 0f;
        _visCompAwareUnwoundP = 0f;
        _visCompAwareUnwoundY = 0f;
        _visPeakPitch = 4.0f;
        _visPeakYaw = 2.5f;
        if (clearMouseRates)
        {
            _visMouseDownRate = 0f;
            _visMouseRightRate = 0f;
        }
    }

    private static void StartVisualizerBurst()
    {
        ClearVisualizerTrace(clearMouseRates: false);
        if (_localPlayer != null && _localPlayer.MovementContext != null)
        {
            Vector2 rot = _localPlayer.MovementContext.Rotation;
            _visStartCamYaw = rot.x;
            _visStartCamPitchDown = rot.y;
            _visHasStartRot = true;
        }
        PushVisualizerTrace(0f, 0f, 0f, 0f, 0f, 0f);
    }

    private static void PushVisualizerTrace(float rawP, float rawY, float netP, float netY, float camP, float camY)
    {
        _visTrace[_visTraceHead] = new TraceSample(rawP, rawY, netP, netY, camP, camY);
        _visTraceHead = (_visTraceHead + 1) % MaxTraceSamples;
        if (_visTraceCount < MaxTraceSamples)
            _visTraceCount++;

        float maxP = Math.Max(Math.Abs(rawP), Math.Max(Math.Abs(netP), Math.Abs(camP)));
        float maxY = Math.Max(Math.Abs(rawY), Math.Max(Math.Abs(netY), Math.Abs(camY)));
        if (maxP > _visPeakPitch) _visPeakPitch = maxP;
        if (maxY > _visPeakYaw) _visPeakYaw = maxY;
    }

    private static void PushVisualizerShot(float rawP, float rawY, float netP, float netY)
    {
        _visShots[_visShotHead] = new ShotSample(rawP, rawY, netP, netY);
        _visShotHead = (_visShotHead + 1) % MaxShotSamples;
        if (_visShotCount < MaxShotSamples)
            _visShotCount++;
        _visTotalShots++;
    }

    private static void FlushActiveBurstIfAny(bool emitLog)
    {
        if (_burstShots <= 0)
            return;

        if (_lastSettledBurst.Shots > 0)
            _prevSettledBurst = _lastSettledBurst;

        _lastSettledBurst = new BurstSummary(
            Simulator.Archetype.Name, _burstShots, _burstPeakHandP, _burstPeakHandYAbs,
            _burstPeakZmm, _burstPeakShockDeg, _burstTotalCamP, _burstTotalCamY,
            _burstStance, _burstAds, isLive: false);

        if (emitLog && RecoilSettings.VerboseLogging.Value)
        {
            string opFlags = $"Stam={_burstMinStam * 100:F0}%";
            if (_burstTotalStamDrained > 0.05) opFlags += $" (-{_burstTotalStamDrained:F1})";
            if (_burstPeakMove > 0.05) opFlags += $", Move={_burstPeakMove:F2}(F{_burstPeakMoveFwd:+0.00;-0.00;0} S{_burstPeakMoveStrafe:+0.00;-0.00;0})";
            if (_burstAnyAirborne) opFlags += ", Air";
            if (_burstAnyBlindfire) opFlags += ", Blind";
            Plugin.Log.LogInfo(
                $"[Burst] {Simulator.Archetype.Name} | {_burstShots} rd ({_burstStance}, {(_burstAds ? "ADS" : "Hip")}, {opFlags}) | " +
                $"Peak HandP={_burstPeakHandP:+0.00;-0.00}deg HandY=+-{_burstPeakHandYAbs:0.00}deg HandZ={_burstPeakZmm:F1}mm Shock={_burstPeakShockDeg:+0.00;-0.00}deg | " +
                $"Net CamClimb={_burstTotalCamP:+0.00;-0.00}deg CamYaw={_burstTotalCamY:+0.00;-0.00}deg | EndSplit={_lastOutput.HandPitchDeg:+0.00;-0.00}deg");
        }

        ResetBurstStats();
        BurstVersion++;
    }
}
