using System;
using System.Collections.Generic;
using EFT.UI;
using EFT.UI.WeaponModding;
using PhysicallyAccurateRecoil.Client.Config;
using PhysicallyAccurateRecoil.Client.Synthesis;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PhysicallyAccurateRecoil.Client.UI;

/// <summary>
/// Shared zero-allocation 2D vector + label sink implemented by both the native uGUI Preview X-Ray host
/// (<see cref="PreviewXRayUguiHost"/>) and the Live Main-Camera IMGUI renderer so all 3D projection,
/// anchor culling, and tag anti-overlap logic stays unified in one place.
/// </summary>
internal interface IXRayRenderSink
{
    float EstimateTagWidth(string text, float uiScale);
    void DrawRect(Rect r, Color c);
    void DrawBorder(Rect r, Color c);
    void DrawDot(Vector2 center, float radius, Color c);
    void DrawCross(Vector2 c, float arm, float thick, Color col);
    void DrawLine(Vector2 a, Vector2 b, float width, Color color);
    void DrawDashedLine(Vector2 a, Vector2 b, float dashLen, float gapLen, float width, Color color);
    void DrawArrow(Vector2 a, Vector2 b, float width, float headSize, Color color);
    void DrawRing(Vector2 center, float radius, float width, Color color);
    void DrawArc(Vector2 center, float radius, float startDeg, float endDeg, float width, Color color, int segments = 12);
    void DrawTagBox(Rect r, string text, Color col, float uiScale);
    void DrawMicroLabel(Vector2 pos, string text, Color col, float uiScale);
}

/// <summary>
/// Single-draw-call batched uGUI vector primitive renderer.
/// Uses a top-left (0, 1) pivot coordinate convention so top-left screen coordinates (x, y) map directly
/// to local mesh coordinates (x, -y) with zero per-frame allocations and full <see cref="RectMask2D"/> clipping.
/// </summary>
internal sealed class XRayMeshGraphic : MaskableGraphic
{
    private const int MaxQuads = 4096;

    private struct Quad
    {
        public Vector2 V0;
        public Vector2 V1;
        public Vector2 V2;
        public Vector2 V3;
        public Color32 Color;
    }

    private readonly List<Quad> _quads = new(512);

    public override Texture mainTexture => Texture2D.whiteTexture;

    public int QuadCount => _quads.Count;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
        maskable = true;
    }

    public override bool Raycast(Vector2 sp, Camera eventCamera) => false;

    public void ClearGeometry()
    {
        _quads.Clear();
    }

    public void Commit()
    {
        SetVerticesDirty();
    }

    public void AddRect(Rect r, Color color)
    {
        if (r.width <= 0.01f || r.height <= 0.01f || _quads.Count >= MaxQuads)
            return;

        float x0 = r.x;
        float x1 = r.xMax;
        float yTop = -r.y;
        float yBot = -r.yMax;
        _quads.Add(new Quad
        {
            V0 = new Vector2(x0, yBot),
            V1 = new Vector2(x0, yTop),
            V2 = new Vector2(x1, yTop),
            V3 = new Vector2(x1, yBot),
            Color = color,
        });
    }

    public void AddBorder(Rect r, Color color, float thickness = 1f)
    {
        if (r.width <= 0.01f || r.height <= 0.01f)
            return;
        float t = Mathf.Max(1f, thickness);
        AddRect(new Rect(r.x, r.y, r.width, t), color);
        AddRect(new Rect(r.x, r.yMax - t, r.width, t), color);
        float innerH = r.height - t * 2f;
        if (innerH > 0.01f)
        {
            AddRect(new Rect(r.x, r.y + t, t, innerH), color);
            AddRect(new Rect(r.xMax - t, r.y + t, t, innerH), color);
        }
    }

    public void AddDot(Vector2 center, float radius, Color color)
    {
        AddRect(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), color);
    }

    public void AddCross(Vector2 center, float arm, float thick, Color color)
    {
        AddRect(new Rect(center.x - arm, center.y - thick * 0.5f, arm * 2f, thick), color);
        AddRect(new Rect(center.x - thick * 0.5f, center.y - arm, thick, arm * 2f), color);
    }

    public void AddLine(Vector2 a, Vector2 b, float width, Color color)
    {
        if (_quads.Count >= MaxQuads)
            return;

        Vector2 p0 = new(a.x, -a.y);
        Vector2 p1 = new(b.x, -b.y);
        Vector2 d = p1 - p0;
        float len = d.magnitude;
        if (len < 0.5f)
            return;

        Vector2 dir = d / len;
        Vector2 perp = new Vector2(-dir.y, dir.x) * (width * 0.5f);
        _quads.Add(new Quad
        {
            V0 = p0 - perp,
            V1 = p0 + perp,
            V2 = p1 + perp,
            V3 = p1 - perp,
            Color = color,
        });
    }

    public void AddDashedLine(Vector2 a, Vector2 b, float dashLen, float gapLen, float width, Color color)
    {
        Vector2 d = b - a;
        float total = d.magnitude;
        if (total < 1f)
            return;
        Vector2 dir = d / total;
        float step = Mathf.Max(1f, dashLen + gapLen);
        for (float t = 0f; t < total; t += step)
        {
            float end = Mathf.Min(total, t + dashLen);
            AddLine(a + dir * t, a + dir * end, width, color);
        }
    }

    public void AddArrow(Vector2 a, Vector2 b, float width, float headSize, Color color)
    {
        AddLine(a, b, width, color);
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 2f)
            return;
        Vector2 dir = d / len;
        Vector2 perp = new(-dir.y, dir.x);
        Vector2 basePt = b - dir * headSize;
        AddLine(b, basePt + perp * (headSize * 0.55f), width, color);
        AddLine(b, basePt - perp * (headSize * 0.55f), width, color);
    }

    public void AddRing(Vector2 center, float radius, float width, Color color)
    {
        AddArc(center, radius, 0f, 360f, width, color, segments: 18);
    }

    public void AddArc(Vector2 center, float radius, float startDeg, float endDeg, float width, Color color, int segments = 12)
    {
        if (segments <= 0)
            return;
        float step = (endDeg - startDeg) / segments;
        Vector2 prev = center + new Vector2(Mathf.Cos(startDeg * Mathf.Deg2Rad), Mathf.Sin(startDeg * Mathf.Deg2Rad)) * radius;
        for (int i = 1; i <= segments; i++)
        {
            float rad = (startDeg + step * i) * Mathf.Deg2Rad;
            Vector2 cur = center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius;
            AddLine(prev, cur, width, color);
            prev = cur;
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        int count = _quads.Count;
        if (count == 0)
            return;

        Vector4 uv = new(0.5f, 0.5f, 0f, 0f);
        for (int i = 0; i < count; i++)
        {
            Quad q = _quads[i];
            int idx = i * 4;
            vh.AddVert(new Vector3(q.V0.x, q.V0.y, 0f), q.Color, uv);
            vh.AddVert(new Vector3(q.V1.x, q.V1.y, 0f), q.Color, uv);
            vh.AddVert(new Vector3(q.V2.x, q.V2.y, 0f), q.Color, uv);
            vh.AddVert(new Vector3(q.V3.x, q.V3.y, 0f), q.Color, uv);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx + 2, idx + 3, idx);
        }
    }
}

/// <summary>
/// Minimal left-click target for uGUI X-Ray pills and filter chips so clicks register cleanly
/// without blocking drag rotation outside the small control rects.
/// </summary>
internal sealed class XRayClickTarget : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
{
    public Action? OnLeftClick;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            eventData.Use();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            eventData.Use();
            OnLeftClick?.Invoke();
        }
    }
}

/// <summary>
/// Per-preview native uGUI host attached directly inside EFT's <see cref="CameraImage"/> (Item Inspector)
/// or <see cref="CameraViewporter"/> (Edit Preset / Weapon Modding) with NO nested Canvas component so
/// EFT's native uGUI sibling Z-order, DropdownMenu, CharacteristicsPanel, multi-Inspector window stacking,
/// and Preloader UI hover tooltips occlude it with pixel-exact fidelity.
/// </summary>
internal sealed class PreviewXRayUguiHost : MonoBehaviour, IXRayRenderSink
{
    private const int TagPoolCapacity = 8;
    private const int MicroPoolCapacity = 16;

    private static readonly Dictionary<Transform, PreviewXRayUguiHost> HostsByParent = new(8);
    private static readonly List<Transform> PruneKeysBuf = new(8);

    private sealed class PooledTmpLabel
    {
        public GameObject Go = null!;
        public RectTransform Rt = null!;
        public TextMeshProUGUI Tmp = null!;
        public bool Active;
        public string LastText = string.Empty;
        public Color LastColor = new(-1f, -1f, -1f, -1f);
        public float LastFontSize = -1f;
        public Vector2 LastPos = new(float.NaN, float.NaN);
        public Vector2 LastSize = new(float.NaN, float.NaN);

        public void Apply(Vector2 topLeftPos, Vector2 size, string text, Color color, float fontSize)
        {
            if (!Active)
            {
                Go.SetActive(true);
                Active = true;
            }
            if (float.IsNaN(LastPos.x)
                || Mathf.Abs(topLeftPos.x - LastPos.x) > 0.25f
                || Mathf.Abs(topLeftPos.y - LastPos.y) > 0.25f)
            {
                Rt.anchoredPosition = new Vector2(topLeftPos.x, -topLeftPos.y);
                LastPos = topLeftPos;
            }
            if (float.IsNaN(LastSize.x)
                || Mathf.Abs(size.x - LastSize.x) > 0.5f
                || Mathf.Abs(size.y - LastSize.y) > 0.5f)
            {
                Rt.sizeDelta = size;
                LastSize = size;
            }
            if (!string.Equals(LastText, text, StringComparison.Ordinal))
            {
                Tmp.text = text;
                LastText = text;
            }
            if (Mathf.Abs(fontSize - LastFontSize) > 0.1f)
            {
                Tmp.fontSize = fontSize;
                LastFontSize = fontSize;
            }
            if (!ColorsApproxEqual(LastColor, color))
            {
                Tmp.color = color;
                LastColor = color;
            }
        }

        public void Hide()
        {
            if (Active)
            {
                Go.SetActive(false);
                Active = false;
            }
        }
    }

    private sealed class ControlButton
    {
        public GameObject Go = null!;
        public RectTransform Rt = null!;
        public Image Bg = null!;
        public RectTransform LabelRt = null!;
        public TextMeshProUGUI Label = null!;
        public bool Active = true;
        public Rect LastRect = new(float.NaN, float.NaN, float.NaN, float.NaN);
        public Color LastBgColor = new(-1f, -1f, -1f, -1f);
        public Color LastTextColor = new(-1f, -1f, -1f, -1f);
        public string LastText = string.Empty;
        public float LastFontSize = -1f;
        public float LastLeftPad = float.NaN;

        public void SetActive(bool active)
        {
            if (Active != active)
            {
                Go.SetActive(active);
                Active = active;
            }
        }

        public void Apply(Rect r, Color bgColor, string text, Color textColor, float fontSize, float leftPad = 0f)
        {
            SetActive(true);
            if (float.IsNaN(LastRect.x)
                || Mathf.Abs(r.x - LastRect.x) > 0.25f
                || Mathf.Abs(r.y - LastRect.y) > 0.25f)
            {
                Rt.anchoredPosition = new Vector2(r.x, -r.y);
            }
            if (float.IsNaN(LastRect.width)
                || Mathf.Abs(r.width - LastRect.width) > 0.5f
                || Mathf.Abs(r.height - LastRect.height) > 0.5f)
            {
                Rt.sizeDelta = new Vector2(r.width, r.height);
            }
            LastRect = r;

            if (!ColorsApproxEqual(LastBgColor, bgColor))
            {
                Bg.color = bgColor;
                LastBgColor = bgColor;
            }
            if (!string.Equals(LastText, text, StringComparison.Ordinal))
            {
                Label.text = text;
                LastText = text;
            }
            if (!ColorsApproxEqual(LastTextColor, textColor))
            {
                Label.color = textColor;
                LastTextColor = textColor;
            }
            if (Mathf.Abs(fontSize - LastFontSize) > 0.1f)
            {
                Label.fontSize = fontSize;
                LastFontSize = fontSize;
            }
            if (float.IsNaN(LastLeftPad) || Mathf.Abs(leftPad - LastLeftPad) > 0.25f)
            {
                LabelRt.offsetMin = new Vector2(leftPad, 0f);
                LabelRt.offsetMax = new Vector2(leftPad > 0f ? -2f : 0f, 0f);
                LastLeftPad = leftPad;
            }
        }
    }

    private Transform _hostParent = null!;
    private RectTransform _parentRt = null!;
    private Canvas? _canvas;
    private bool _isRenderTexture;
    private bool _disposed;

    // 3D Graphics subtree (sibling index 0 in CameraViewporter; before Controls in CameraImage)
    private GameObject _graphicsGo = null!;
    private XRayMeshGraphic _meshGraphic = null!;
    private readonly PooledTmpLabel[] _tagPool = new PooledTmpLabel[TagPoolCapacity];
    private readonly PooledTmpLabel[] _microPool = new PooledTmpLabel[MicroPoolCapacity];
    private int _usedTags;
    private int _usedMicros;

    // Interactive Controls subtree (immediately before DropdownMenu in CameraViewporter; after Graphics in CameraImage)
    private GameObject _controlsGo = null!;
    private Image _footerBg = null!;
    private RectTransform _footerBgRt = null!;
    private bool _footerBgActive = true;
    private Rect _lastFooterBgRect = new(float.NaN, float.NaN, float.NaN, float.NaN);
    private XRayMeshGraphic _controlsDecorMesh = null!;
    private ControlButton _pillBtn = null!;
    private ControlButton _minusBtn = null!;
    private ControlButton _plusBtn = null!;
    private readonly ControlButton[] _chipBtns = new ControlButton[Weapon3DPhysicsOverlay.FilterChipCount];
    private PooledTmpLabel _summaryLabel = null!;

    // Cached sibling-order helper (CameraViewporter)
    private Transform? _cachedMenuTransform;
    private int _lastParentChildCount = -1;

    // Discovered EFT TMP font + shared material
    private TMP_FontAsset? _font;
    private Material? _fontMaterial;

    // Bound session
    private Weapon3DPhysicsOverlay.PreviewSession? _session;

    // Idle dirty-gating state (3D Graphics)
    private bool _hasLastRenderState;
    private bool _hasRenderedGeometry;
    private Matrix4x4 _lastWorldToCam;
    private Matrix4x4 _lastProj;
    private Matrix4x4 _lastLocalToWorld;
    private float _lastRenderW = -1f;
    private float _lastRenderH = -1f;
    private float _lastRenderUiScale = -1f;
    private int _lastDataVersion = -1;
    private int _lastSettingsVersion = -1;
    private EftWeaponSynthesizer.RigOverlay3DData? _lastRenderedData;

    // Controls dirty-gating state
    private bool _controlsDirty = true;
    private float _lastCtrlW = -1f;
    private float _lastCtrlH = -1f;
    private float _lastCtrlUiScale = -1f;
    private float _lastCtrlBaseScale = -1f;
    private int _lastCtrlSettingsVersion = -1;
    private int _lastCtrlDataVersion = -1;
    private string _lastCtrlSummary = string.Empty;
    private bool _lastCtrlShowPill;
    private bool _lastCtrlXRayOn;

    public Transform HostParent => _hostParent;
    public bool IsRenderTexture => _isRenderTexture;

    public static PreviewXRayUguiHost? TryGet(Transform? hostParent)
    {
        if (hostParent == null)
            return null;
        if (HostsByParent.TryGetValue(hostParent, out PreviewXRayUguiHost? host))
        {
            if (host != null && !host._disposed && host._graphicsGo != null && host._controlsGo != null)
                return host;
            HostsByParent.Remove(hostParent);
        }
        return null;
    }

    public static PreviewXRayUguiHost? GetOrCreate(Transform hostParent, bool isRenderTexture)
    {
        if (hostParent == null)
            return null;

        PreviewXRayUguiHost? existing = TryGet(hostParent);
        if (existing != null)
        {
            existing._isRenderTexture = isRenderTexture;
            existing.EnsureSiblingOrder();
            return existing;
        }

        if (hostParent is not RectTransform parentRt)
            return null;

        PruneDeadHosts();

        int uiLayer = hostParent.gameObject.layer;

        // 1. PAR_XRayGraphics (NO Canvas component! Stretched full-rect with RectMask2D, zero raycast targets)
        var graphicsGo = new GameObject("PAR_XRayGraphics", typeof(RectTransform), typeof(RectMask2D));
        graphicsGo.layer = uiLayer;
        var graphicsRt = (RectTransform)graphicsGo.transform;
        graphicsRt.SetParent(hostParent, worldPositionStays: false);
        ConfigureFullStretchTopLeft(graphicsRt);

        // 2. PAR_XRayControls (NO Canvas component! Stretched full-rect with RectMask2D, hosts driver MonoBehaviour)
        var controlsGo = new GameObject("PAR_XRayControls", typeof(RectTransform), typeof(RectMask2D));
        controlsGo.layer = uiLayer;
        var controlsRt = (RectTransform)controlsGo.transform;
        controlsRt.SetParent(hostParent, worldPositionStays: false);
        ConfigureFullStretchTopLeft(controlsRt);

        PreviewXRayUguiHost host = controlsGo.AddComponent<PreviewXRayUguiHost>();
        host.Initialize(hostParent, parentRt, graphicsGo, controlsGo, isRenderTexture);
        HostsByParent[hostParent] = host;
        return host;
    }

    public static void HideAllHosts()
    {
        PruneDeadHosts();
        foreach (PreviewXRayUguiHost host in HostsByParent.Values)
        {
            if (host != null && !host._disposed)
                host.Unbind();
        }
    }

    public static void DisposeAllHosts()
    {
        PruneKeysBuf.Clear();
        foreach (Transform k in HostsByParent.Keys)
            PruneKeysBuf.Add(k);

        for (int i = 0; i < PruneKeysBuf.Count; i++)
        {
            if (HostsByParent.TryGetValue(PruneKeysBuf[i], out PreviewXRayUguiHost? host) && host != null)
                host.DisposeHost();
        }
        HostsByParent.Clear();
        PruneKeysBuf.Clear();
    }

    private static void PruneDeadHosts()
    {
        PruneKeysBuf.Clear();
        foreach (KeyValuePair<Transform, PreviewXRayUguiHost> kv in HostsByParent)
        {
            if (kv.Key == null || kv.Value == null || kv.Value._disposed
                || kv.Value._graphicsGo == null || kv.Value._controlsGo == null)
            {
                PruneKeysBuf.Add(kv.Key!);
            }
        }
        for (int i = 0; i < PruneKeysBuf.Count; i++)
            HostsByParent.Remove(PruneKeysBuf[i]);
        PruneKeysBuf.Clear();
    }

    private void Initialize(
        Transform hostParent,
        RectTransform parentRt,
        GameObject graphicsGo,
        GameObject controlsGo,
        bool isRenderTexture)
    {
        _hostParent = hostParent;
        _parentRt = parentRt;
        _canvas = parentRt.GetComponentInParent<Canvas>();
        _graphicsGo = graphicsGo;
        _controlsGo = controlsGo;
        _isRenderTexture = isRenderTexture;

        ResolveEftFont(hostParent, isRenderTexture, out _font, out _fontMaterial);

        int uiLayer = hostParent.gameObject.layer;

        // Build XRayMesh inside PAR_XRayGraphics (single batched draw call for all 3D geometry + tag boxes)
        var meshGo = new GameObject("XRayMesh", typeof(RectTransform), typeof(CanvasRenderer), typeof(XRayMeshGraphic));
        meshGo.layer = uiLayer;
        var meshRt = (RectTransform)meshGo.transform;
        meshRt.SetParent(graphicsGo.transform, worldPositionStays: false);
        ConfigureFullStretchTopLeft(meshRt);
        _meshGraphic = meshGo.GetComponent<XRayMeshGraphic>();
        _meshGraphic.color = Color.white;
        _meshGraphic.raycastTarget = false;
        _meshGraphic.maskable = true;

        // Pooled callout TMP labels (drawn on top of XRayMesh inside PAR_XRayGraphics)
        for (int i = 0; i < TagPoolCapacity; i++)
        {
            _tagPool[i] = CreatePooledLabel(
                graphicsGo.transform, $"Tag_{i}", uiLayer,
                FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextOverflowModes.Overflow);
        }

        // Pooled micro TMP labels (OPT, MAX, LOP, COMPACT, -XX% cut, part weights)
        for (int i = 0; i < MicroPoolCapacity; i++)
        {
            _microPool[i] = CreatePooledLabel(
                graphicsGo.transform, $"Micro_{i}", uiLayer,
                FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextOverflowModes.Overflow);
        }

        // Build PAR_XRayControls children (NO LayoutGroup / ContentSizeFitter!)
        // 1. Footer strip background (blocks accidental clicks/drags onto mod slots behind footer)
        var footerBgGo = new GameObject("FooterBg", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        footerBgGo.layer = uiLayer;
        _footerBgRt = (RectTransform)footerBgGo.transform;
        _footerBgRt.SetParent(controlsGo.transform, worldPositionStays: false);
        ConfigureTopLeftAnchored(_footerBgRt);
        _footerBg = footerBgGo.GetComponent<Image>();
        _footerBg.color = Weapon3DPhysicsOverlay.BgTag;
        _footerBg.raycastTarget = true;
        _footerBg.maskable = true;

        // 2. Top toggle pill + -/+ scale buttons
        _pillBtn = CreateControlButton(controlsGo.transform, "PillBtn", uiLayer, FontStyles.Bold, TextAlignmentOptions.Center, TextOverflowModes.Truncate,
            () => RecoilSettings.Show3DPhysicsXRay.Value = !RecoilSettings.Show3DPhysicsXRay.Value);
        _minusBtn = CreateControlButton(controlsGo.transform, "MinusBtn", uiLayer, FontStyles.Bold, TextAlignmentOptions.Center, TextOverflowModes.Truncate,
            () => RecoilSettings.XRayUiScale.Value = Mathf.Clamp(Mathf.Round((RecoilSettings.XRayUiScale.Value - 0.1f) * 10f) / 10f, 0.6f, 1.8f));
        _plusBtn = CreateControlButton(controlsGo.transform, "PlusBtn", uiLayer, FontStyles.Bold, TextAlignmentOptions.Center, TextOverflowModes.Truncate,
            () => RecoilSettings.XRayUiScale.Value = Mathf.Clamp(Mathf.Round((RecoilSettings.XRayUiScale.Value + 0.1f) * 10f) / 10f, 0.6f, 1.8f));

        // 3. 9 clickable filter chips
        for (int i = 0; i < _chipBtns.Length; i++)
        {
            int chipIdx = i;
            _chipBtns[i] = CreateControlButton(controlsGo.transform, $"Chip_{i}", uiLayer, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, TextOverflowModes.Overflow,
                () => Weapon3DPhysicsOverlay.ToggleFilterChip(chipIdx));
        }

        // 4. Footer summary line
        _summaryLabel = CreatePooledLabel(
            controlsGo.transform, "SummaryLabel", uiLayer,
            FontStyles.Normal, TextAlignmentOptions.MidlineLeft, TextOverflowModes.Ellipsis);

        // 5. Controls border & swatch decorator mesh (single draw call on top of button fills, zero raycast)
        var decorGo = new GameObject("ControlsDecorMesh", typeof(RectTransform), typeof(CanvasRenderer), typeof(XRayMeshGraphic));
        decorGo.layer = uiLayer;
        var decorRt = (RectTransform)decorGo.transform;
        decorRt.SetParent(controlsGo.transform, worldPositionStays: false);
        ConfigureFullStretchTopLeft(decorRt);
        _controlsDecorMesh = decorGo.GetComponent<XRayMeshGraphic>();
        _controlsDecorMesh.color = Color.white;
        _controlsDecorMesh.raycastTarget = false;
        _controlsDecorMesh.maskable = true;

        EnsureSiblingOrder();
        SetRootVisibility(graphicsVisible: false, controlsVisible: false);
    }

    public void Bind(Weapon3DPhysicsOverlay.PreviewSession session)
    {
        if (_disposed)
            return;

        _session = session;
        _hasLastRenderState = false;
        _controlsDirty = true;
        EnsureSiblingOrder();
        SyncStateFromOverlay();
    }

    public void Unbind()
    {
        _session = null;
        _hasLastRenderState = false;
        _controlsDirty = true;
        if (_disposed)
            return;

        ClearRenderedGraphics();
        if (_controlsDecorMesh != null && _controlsDecorMesh.QuadCount > 0)
        {
            _controlsDecorMesh.ClearGeometry();
            _controlsDecorMesh.Commit();
        }
        SetRootVisibility(graphicsVisible: false, controlsVisible: false);
    }

    public void SyncStateFromOverlay()
    {
        if (_disposed || _graphicsGo == null || _controlsGo == null)
            return;

        if (_session == null || !RecoilSettings.Enabled.Value)
        {
            ClearRenderedGraphics();
            SetRootVisibility(graphicsVisible: false, controlsVisible: false);
            return;
        }

        bool xrayOn = RecoilSettings.Show3DPhysicsXRay.Value;
        bool showPill = !_isRenderTexture || RecoilSettings.XRayShowInspectButton.Value;
        bool wantControls = xrayOn || showPill;
        bool wantGraphics = xrayOn;

        _controlsDirty = true;
        _hasLastRenderState = false;

        if (!wantGraphics)
            ClearRenderedGraphics();

        EnsureSiblingOrder();
        SetRootVisibility(graphicsVisible: wantGraphics, controlsVisible: wantControls);
    }

    public void DisposeHost()
    {
        if (_disposed)
            return;
        _disposed = true;
        _session = null;

        if (_hostParent != null)
            HostsByParent.Remove(_hostParent);

        if (_graphicsGo != null)
            Destroy(_graphicsGo);
        if (_controlsGo != null)
            Destroy(_controlsGo);
    }

    private void OnEnable()
    {
        _hasLastRenderState = false;
        _controlsDirty = true;
    }

    private void OnDestroy()
    {
        if (!_disposed)
        {
            _disposed = true;
            if (_hostParent != null)
                HostsByParent.Remove(_hostParent);
            if (_graphicsGo != null)
                Destroy(_graphicsGo);
        }
    }

    private void LateUpdate()
    {
        if (_disposed)
            return;

        if (_session == null || !RecoilSettings.Enabled.Value)
        {
            SetRootVisibility(graphicsVisible: false, controlsVisible: false);
            return;
        }

        if (_session.Preview == null || _session.Weapon == null || _session.Rig == null)
        {
            Unbind();
            return;
        }

        bool xrayOn = RecoilSettings.Show3DPhysicsXRay.Value;
        bool showPill = !_isRenderTexture || RecoilSettings.XRayShowInspectButton.Value;
        if (!xrayOn && !showPill)
        {
            ClearRenderedGraphics();
            SetRootVisibility(graphicsVisible: false, controlsVisible: false);
            return;
        }

        Camera? cam = _session.Preview.WeaponPreviewCamera;
        if (cam == null || !cam.enabled || !cam.gameObject.activeInHierarchy || !_session.Rig.IsValid)
        {
            ClearRenderedGraphics();
            _hasLastRenderState = false;
            if (_graphicsGo.activeSelf)
                _graphicsGo.SetActive(false);
            HideAllControlChildren();
            return;
        }

        Rect rect = _parentRt.rect;
        float rectW = rect.width;
        float rectH = rect.height;
        if (rectW < 120f || rectH < 90f)
        {
            ClearRenderedGraphics();
            _hasLastRenderState = false;
            HideAllControlChildren();
            return;
        }

        if (_font == null)
            TryRefreshFont();

        if (_canvas == null)
            _canvas = _parentRt.GetComponentInParent<Canvas>();
        float canvasScale = (_canvas != null && _canvas.scaleFactor > 0.05f) ? _canvas.scaleFactor : 1f;
        float effectiveRefH = Screen.height / canvasScale;
        float baseScale = Mathf.Clamp(effectiveRefH / 1080f, 0.85f, 1.8f);
        float uiScale = baseScale * Mathf.Clamp(RecoilSettings.XRayUiScale.Value, 0.6f, 1.8f);

        EnsureSiblingOrder();

        if (xrayOn && !_graphicsGo.activeSelf)
            _graphicsGo.SetActive(true);
        else if (!xrayOn && _graphicsGo.activeSelf)
        {
            ClearRenderedGraphics();
            _graphicsGo.SetActive(false);
        }

        bool hasData = xrayOn && Weapon3DPhysicsOverlay.TryEnsurePreviewData(_session);
        EftWeaponSynthesizer.RigOverlay3DData? data = hasData ? _session.Data : null;
        int settingsVersion = Weapon3DPhysicsOverlay.SettingsVersion;
        int dataVersion = _session.DataVersion;
        string summary = hasData ? _session.Labels.SummaryRibbon : string.Empty;

        // 1. Update persistent uGUI controls ONLY when layout / settings / weapon summary changed
        if (_controlsDirty
            || _lastCtrlShowPill != showPill
            || _lastCtrlXRayOn != xrayOn
            || _lastCtrlSettingsVersion != settingsVersion
            || _lastCtrlDataVersion != dataVersion
            || Mathf.Abs(rectW - _lastCtrlW) > 0.5f
            || Mathf.Abs(rectH - _lastCtrlH) > 0.5f
            || Mathf.Abs(uiScale - _lastCtrlUiScale) > 0.005f
            || Mathf.Abs(baseScale - _lastCtrlBaseScale) > 0.005f
            || !string.Equals(_lastCtrlSummary, summary, StringComparison.Ordinal))
        {
            UpdateControls(rectW, rectH, uiScale, baseScale, xrayOn, showPill, summary);
            _controlsDirty = false;
            _lastCtrlShowPill = showPill;
            _lastCtrlXRayOn = xrayOn;
            _lastCtrlSettingsVersion = settingsVersion;
            _lastCtrlDataVersion = dataVersion;
            _lastCtrlW = rectW;
            _lastCtrlH = rectH;
            _lastCtrlUiScale = uiScale;
            _lastCtrlBaseScale = baseScale;
            _lastCtrlSummary = summary;
        }

        // 2. Update 3D X-Ray graphics ONLY when camera/weapon/rect/scale/settings/data moved OR animating
        if (!xrayOn || data == null || data.WeaponRoot == null)
        {
            ClearRenderedGraphics();
            _hasLastRenderState = false;
            return;
        }

        Matrix4x4 w2c = cam.worldToCameraMatrix;
        Matrix4x4 proj = cam.projectionMatrix;
        Matrix4x4 l2w = data.WeaponRoot.localToWorldMatrix;
        bool isAnimating = RecoilSettings.XRayAnimate.Value && RecoilSettings.XRayShowBcg.Value && data.HasBcg;

        if (!isAnimating
            && _hasLastRenderState
            && ReferenceEquals(data, _lastRenderedData)
            && _lastDataVersion == dataVersion
            && _lastSettingsVersion == settingsVersion
            && Mathf.Abs(rectW - _lastRenderW) <= 0.5f
            && Mathf.Abs(rectH - _lastRenderH) <= 0.5f
            && Mathf.Abs(uiScale - _lastRenderUiScale) <= 0.005f
            && MatricesApproxEqual(in w2c, in _lastWorldToCam)
            && MatricesApproxEqual(in proj, in _lastProj)
            && MatricesApproxEqual(in l2w, in _lastLocalToWorld))
        {
            // Zero CPU, zero SetVerticesDirty, zero TMP updates on stationary frames!
            return;
        }

        _meshGraphic.ClearGeometry();
        _usedTags = 0;
        _usedMicros = 0;

        Weapon3DPhysicsOverlay.EmitProjected3DOverlay(
            this,
            cam,
            new Rect(0f, 0f, rectW, rectH),
            _isRenderTexture,
            isLiveMainCam: false,
            data,
            _session.Labels,
            uiScale,
            baseScale);

        for (int i = _usedTags; i < _tagPool.Length; i++)
            _tagPool[i].Hide();
        for (int i = _usedMicros; i < _microPool.Length; i++)
            _microPool[i].Hide();

        _meshGraphic.Commit();

        _lastWorldToCam = w2c;
        _lastProj = proj;
        _lastLocalToWorld = l2w;
        _lastRenderW = rectW;
        _lastRenderH = rectH;
        _lastRenderUiScale = uiScale;
        _lastDataVersion = dataVersion;
        _lastSettingsVersion = settingsVersion;
        _lastRenderedData = data;
        _hasLastRenderState = true;
        _hasRenderedGeometry = true;
    }

    private void UpdateControls(
        float rectW,
        float rectH,
        float uiScale,
        float baseScale,
        bool xrayOn,
        bool showPill,
        string summary)
    {
        _controlsDecorMesh.ClearGeometry();

        // A. Top pill + -/+ scale controls
        if (showPill)
        {
            float topPad = (_isRenderTexture ? 8f : 42f) * baseScale;
            float sidePad = (_isRenderTexture ? 8f : 16f) * baseScale;
            float pillH = 22f * uiScale;
            float scaleBtnW = 20f * uiScale;
            string pillText = Weapon3DPhysicsOverlay.GetPillText(xrayOn);
            float pillFontSize = Mathf.Clamp(11f * uiScale, 8f, 22f);
            float pillW = Mathf.Max(148f * uiScale, (pillText.Length * 7.2f + 18f) * uiScale);

            Rect pillRect, minusRect, plusRect;
            if (_isRenderTexture)
            {
                pillRect = new Rect(sidePad, topPad, pillW, pillH);
                minusRect = new Rect(pillRect.xMax + 4f * uiScale, topPad, scaleBtnW, pillH);
                plusRect = new Rect(minusRect.xMax + 2f * uiScale, topPad, scaleBtnW, pillH);
            }
            else
            {
                plusRect = new Rect(rectW - scaleBtnW - sidePad, topPad, scaleBtnW, pillH);
                minusRect = new Rect(plusRect.x - scaleBtnW - 2f * uiScale, topPad, scaleBtnW, pillH);
                pillRect = xrayOn
                    ? new Rect(minusRect.x - pillW - 4f * uiScale, topPad, pillW, pillH)
                    : new Rect(rectW - pillW - sidePad, topPad, pillW, pillH);
            }

            Color accent = xrayOn ? Weapon3DPhysicsOverlay.ColCom : Weapon3DPhysicsOverlay.BorderSubtle;
            _pillBtn.Apply(pillRect, Weapon3DPhysicsOverlay.BgPill, pillText, xrayOn ? Weapon3DPhysicsOverlay.ColCom : Color.white, pillFontSize);
            _controlsDecorMesh.AddBorder(pillRect, accent);

            if (xrayOn)
            {
                _minusBtn.Apply(minusRect, Weapon3DPhysicsOverlay.BgPill, "-", Color.white, pillFontSize);
                _controlsDecorMesh.AddBorder(minusRect, Weapon3DPhysicsOverlay.BorderSubtle);

                _plusBtn.Apply(plusRect, Weapon3DPhysicsOverlay.BgPill, "+", Color.white, pillFontSize);
                _controlsDecorMesh.AddBorder(plusRect, Weapon3DPhysicsOverlay.BorderSubtle);
            }
            else
            {
                _minusBtn.SetActive(false);
                _plusBtn.SetActive(false);
            }
        }
        else
        {
            _pillBtn.SetActive(false);
            _minusBtn.SetActive(false);
            _plusBtn.SetActive(false);
        }

        // B. Bottom filter chip ribbon + summary line (visible only when X-Ray is ON)
        if (xrayOn)
        {
            Rect localView = new(0f, 0f, rectW, rectH);
            Rect footerRect = Weapon3DPhysicsOverlay.ComputeFooterRect(localView, _isRenderTexture, isLiveMainCam: false, uiScale);

            if (!_footerBgActive)
            {
                _footerBg.gameObject.SetActive(true);
                _footerBgActive = true;
            }
            if (float.IsNaN(_lastFooterBgRect.x)
                || Mathf.Abs(footerRect.x - _lastFooterBgRect.x) > 0.25f
                || Mathf.Abs(footerRect.y - _lastFooterBgRect.y) > 0.25f)
            {
                _footerBgRt.anchoredPosition = new Vector2(footerRect.x, -footerRect.y);
            }
            if (float.IsNaN(_lastFooterBgRect.width)
                || Mathf.Abs(footerRect.width - _lastFooterBgRect.width) > 0.5f
                || Mathf.Abs(footerRect.height - _lastFooterBgRect.height) > 0.5f)
            {
                _footerBgRt.sizeDelta = new Vector2(footerRect.width, footerRect.height);
            }
            _lastFooterBgRect = footerRect;
            _controlsDecorMesh.AddBorder(footerRect, Weapon3DPhysicsOverlay.BorderSubtle);

            float chipFontSize = Mathf.Clamp(10f * uiScale, 8f, 20f);
            float dot = 6.5f * uiScale;
            float leftPad = dot + 7f * uiScale;
            float cx = footerRect.x + 6f * uiScale;
            float cy = footerRect.y + 3f * uiScale;
            float ch = 16f * uiScale;

            for (int i = 0; i < _chipBtns.Length; i++)
            {
                Weapon3DPhysicsOverlay.FooterChipSpec spec = Weapon3DPhysicsOverlay.GetFilterChip(i);
                float cw = Weapon3DPhysicsOverlay.ComputeChipWidthForFont(spec.Label, chipFontSize, uiScale);
                if (cx + cw > footerRect.xMax - 4f * uiScale)
                {
                    _chipBtns[i].SetActive(false);
                    continue;
                }

                bool on = spec.InvertVisual ? !spec.Entry.Value : spec.Entry.Value;
                Rect r = new(cx, cy, cw, ch);
                Color bg = on ? Weapon3DPhysicsOverlay.BgPill : Weapon3DPhysicsOverlay.BgChipOff;
                Color border = on
                    ? new Color(spec.Swatch.r, spec.Swatch.g, spec.Swatch.b, 0.55f)
                    : new Color(0.45f, 0.52f, 0.62f, 0.22f);
                Color swatchCol = on
                    ? spec.Swatch
                    : new Color(spec.Swatch.r, spec.Swatch.g, spec.Swatch.b, 0.25f);
                Color textCol = on
                    ? new Color(0.92f, 0.96f, 1.0f, 0.96f)
                    : new Color(0.62f, 0.68f, 0.76f, 0.48f);

                _chipBtns[i].Apply(r, bg, spec.Label, textCol, chipFontSize, leftPad);
                _controlsDecorMesh.AddBorder(r, border);
                _controlsDecorMesh.AddRect(new Rect(r.x + 4f * uiScale, r.y + (r.height - dot) * 0.5f, dot, dot), swatchCol);

                cx += cw + 4f * uiScale;
            }

            if (!string.IsNullOrEmpty(summary))
            {
                float legendFontSize = Mathf.Clamp(11f * uiScale, 8f, 22f);
                _summaryLabel.Apply(
                    new Vector2(footerRect.x + 8f * uiScale, footerRect.y + 22f * uiScale),
                    new Vector2(Mathf.Max(20f, footerRect.width - 16f * uiScale), 17f * uiScale),
                    summary,
                    new Color(0.90f, 0.94f, 1.0f, 0.96f),
                    legendFontSize);
            }
            else
            {
                _summaryLabel.Hide();
            }
        }
        else
        {
            if (_footerBgActive)
            {
                _footerBg.gameObject.SetActive(false);
                _footerBgActive = false;
            }
            for (int i = 0; i < _chipBtns.Length; i++)
                _chipBtns[i].SetActive(false);
            _summaryLabel.Hide();
        }

        _controlsDecorMesh.Commit();
    }

    private void HideAllControlChildren()
    {
        _pillBtn.SetActive(false);
        _minusBtn.SetActive(false);
        _plusBtn.SetActive(false);
        if (_footerBgActive)
        {
            _footerBg.gameObject.SetActive(false);
            _footerBgActive = false;
        }
        for (int i = 0; i < _chipBtns.Length; i++)
            _chipBtns[i].SetActive(false);
        _summaryLabel.Hide();
        if (_controlsDecorMesh.QuadCount > 0)
        {
            _controlsDecorMesh.ClearGeometry();
            _controlsDecorMesh.Commit();
        }
        _controlsDirty = true;
    }

    private void ClearRenderedGraphics()
    {
        if (!_hasRenderedGeometry)
            return;

        _hasRenderedGeometry = false;
        if (_meshGraphic != null && _meshGraphic.QuadCount > 0)
        {
            _meshGraphic.ClearGeometry();
            _meshGraphic.Commit();
        }
        for (int i = 0; i < _tagPool.Length; i++)
            _tagPool[i].Hide();
        for (int i = 0; i < _microPool.Length; i++)
            _microPool[i].Hide();
    }

    private void SetRootVisibility(bool graphicsVisible, bool controlsVisible)
    {
        if (_graphicsGo != null && _graphicsGo.activeSelf != graphicsVisible)
            _graphicsGo.SetActive(graphicsVisible);
        if (_controlsGo != null && _controlsGo.activeSelf != controlsVisible)
            _controlsGo.SetActive(controlsVisible);
    }

    private void EnsureSiblingOrder()
    {
        if (_hostParent == null || _graphicsGo == null || _controlsGo == null)
            return;

        Transform gfxTf = _graphicsGo.transform;
        Transform ctrlTf = _controlsGo.transform;

        if (!_isRenderTexture)
        {
            // CameraViewporter ("Preview Panel"):
            // - PAR_XRayGraphics at index 0 (strictly BEFORE Slots Container, DropdownMenu, CharacteristicsPanel, Preloader UI tooltips)
            if (gfxTf.GetSiblingIndex() != 0)
                gfxTf.SetSiblingIndex(0);

            // - PAR_XRayControls immediately BEFORE DropdownMenu so chips remain clickable while open DropdownMenu still covers them
            int childCount = _hostParent.childCount;
            if (_cachedMenuTransform == null
                || _cachedMenuTransform.parent != _hostParent
                || childCount != _lastParentChildCount)
            {
                _cachedMenuTransform = FindDropdownMenuChild(_hostParent);
                _lastParentChildCount = childCount;
            }

            if (_cachedMenuTransform != null)
            {
                int ctrlIdx = ctrlTf.GetSiblingIndex();
                int menuIdx = _cachedMenuTransform.GetSiblingIndex();
                int desiredIdx = ctrlIdx < menuIdx ? menuIdx - 1 : menuIdx;
                if (desiredIdx < 1)
                    desiredIdx = 1;
                if (ctrlIdx != desiredIdx)
                    ctrlTf.SetSiblingIndex(desiredIdx);
            }
            else if (childCount > 2)
            {
                int ctrlIdx = ctrlTf.GetSiblingIndex();
                int desiredIdx = childCount - 2;
                if (ctrlIdx != desiredIdx)
                    ctrlTf.SetSiblingIndex(desiredIdx);
            }
        }
        else
        {
            // CameraImage (Item Inspector): PAR_XRayGraphics strictly before PAR_XRayControls
            int gIdx = gfxTf.GetSiblingIndex();
            int cIdx = ctrlTf.GetSiblingIndex();
            if (gIdx > cIdx)
                gfxTf.SetSiblingIndex(cIdx);
        }
    }

    private static Transform? FindDropdownMenuChild(Transform parent)
    {
        int count = parent.childCount;
        Transform? byName = null;
        for (int i = 0; i < count; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.GetComponent<DropDownMenu>() != null)
                return child;
            if (byName == null && child.name.IndexOf("Dropdown", StringComparison.OrdinalIgnoreCase) >= 0)
                byName = child;
        }
        return byName;
    }

    private PooledTmpLabel CreatePooledLabel(
        Transform parent,
        string name,
        int uiLayer,
        FontStyles fontStyle,
        TextAlignmentOptions alignment,
        TextOverflowModes overflowMode)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.layer = uiLayer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, worldPositionStays: false);
        ConfigureTopLeftAnchored(rt);

        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        ApplyFont(tmp);
        tmp.raycastTarget = false;
        tmp.maskable = true;
        tmp.enableWordWrapping = false;
        tmp.overflowMode = overflowMode;
        tmp.richText = false;
        tmp.margin = Vector4.zero;
        tmp.fontStyle = fontStyle;
        tmp.alignment = alignment;
        tmp.text = string.Empty;

        go.SetActive(false);
        return new PooledTmpLabel
        {
            Go = go,
            Rt = rt,
            Tmp = tmp,
            Active = false,
        };
    }

    private ControlButton CreateControlButton(
        Transform parent,
        string name,
        int uiLayer,
        FontStyles fontStyle,
        TextAlignmentOptions alignment,
        TextOverflowModes overflowMode,
        Action onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(XRayClickTarget));
        go.layer = uiLayer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, worldPositionStays: false);
        ConfigureTopLeftAnchored(rt);

        Image bg = go.GetComponent<Image>();
        bg.color = Weapon3DPhysicsOverlay.BgPill;
        bg.raycastTarget = true;
        bg.maskable = true;

        XRayClickTarget click = go.GetComponent<XRayClickTarget>();
        click.OnLeftClick = onClick;

        var labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        labelGo.layer = uiLayer;
        var labelRt = (RectTransform)labelGo.transform;
        labelRt.SetParent(rt, worldPositionStays: false);
        labelRt.anchorMin = Vector2.zero;
        labelRt.anchorMax = Vector2.one;
        labelRt.pivot = new Vector2(0.5f, 0.5f);
        labelRt.offsetMin = Vector2.zero;
        labelRt.offsetMax = Vector2.zero;
        labelRt.localScale = Vector3.one;
        labelRt.localRotation = Quaternion.identity;

        TextMeshProUGUI tmp = labelGo.GetComponent<TextMeshProUGUI>();
        ApplyFont(tmp);
        tmp.raycastTarget = false;
        tmp.maskable = true;
        tmp.enableWordWrapping = false;
        tmp.overflowMode = overflowMode;
        tmp.richText = false;
        tmp.margin = Vector4.zero;
        tmp.fontStyle = fontStyle;
        tmp.alignment = alignment;
        tmp.text = string.Empty;

        go.SetActive(false);
        return new ControlButton
        {
            Go = go,
            Rt = rt,
            Bg = bg,
            LabelRt = labelRt,
            Label = tmp,
            Active = false,
        };
    }

    private void ApplyFont(TextMeshProUGUI tmp)
    {
        if (_font != null)
        {
            tmp.font = _font;
            if (_fontMaterial != null)
                tmp.fontSharedMaterial = _fontMaterial;
        }
    }

    private void TryRefreshFont()
    {
        ResolveEftFont(_hostParent, _isRenderTexture, out _font, out _fontMaterial);
        if (_font == null)
            return;

        for (int i = 0; i < _tagPool.Length; i++)
            ApplyFont(_tagPool[i].Tmp);
        for (int i = 0; i < _microPool.Length; i++)
            ApplyFont(_microPool[i].Tmp);
        ApplyFont(_pillBtn.Label);
        ApplyFont(_minusBtn.Label);
        ApplyFont(_plusBtn.Label);
        for (int i = 0; i < _chipBtns.Length; i++)
            ApplyFont(_chipBtns[i].Label);
        ApplyFont(_summaryLabel.Tmp);
    }

    private static void ResolveEftFont(
        Transform hostParent,
        bool isRenderTexture,
        out TMP_FontAsset? font,
        out Material? sharedMat)
    {
        font = null;
        sharedMat = null;

        Transform? searchRoot = null;
        if (isRenderTexture)
        {
            ItemSpecificationPanel? specPanel = hostParent.GetComponentInParent<ItemSpecificationPanel>();
            searchRoot = specPanel != null ? specPanel.transform : hostParent.parent;
        }
        else
        {
            searchRoot = hostParent.parent != null ? hostParent.parent : hostParent;
        }

        if (searchRoot != null)
        {
            TextMeshProUGUI[] existing = searchRoot.GetComponentsInChildren<TextMeshProUGUI>(includeInactive: true);
            TextMeshProUGUI? bestCleanBender = null;
            TextMeshProUGUI? bestAnyBender = null;
            TextMeshProUGUI? bestFallback = null;

            for (int i = 0; i < existing.Length; i++)
            {
                TextMeshProUGUI t = existing[i];
                if (t == null || t.font == null)
                    continue;

                bool isBender = t.font.name.IndexOf("Bender", StringComparison.OrdinalIgnoreCase) >= 0;
                if (isBender)
                {
                    if (bestCleanBender == null && ReferenceEquals(t.fontSharedMaterial, t.font.material))
                    {
                        bestCleanBender = t;
                        break;
                    }
                    bestAnyBender ??= t;
                }
                else
                {
                    bestFallback ??= t;
                }
            }

            TextMeshProUGUI? chosen = bestCleanBender ?? bestAnyBender ?? bestFallback;
            if (chosen != null)
            {
                font = chosen.font;
                sharedMat = chosen.fontSharedMaterial != null ? chosen.fontSharedMaterial : chosen.font.material;
                return;
            }
        }

        font = TMP_Settings.defaultFontAsset;
        sharedMat = font != null ? font.material : null;
    }

    private static void ConfigureFullStretchTopLeft(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0f, 1f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
    }

    private static void ConfigureTopLeftAnchored(RectTransform rt)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
    }

    private static bool ColorsApproxEqual(Color a, Color b)
    {
        const float eps = 0.002f;
        return Mathf.Abs(a.r - b.r) <= eps
            && Mathf.Abs(a.g - b.g) <= eps
            && Mathf.Abs(a.b - b.b) <= eps
            && Mathf.Abs(a.a - b.a) <= eps;
    }

    private static bool MatricesApproxEqual(in Matrix4x4 a, in Matrix4x4 b)
    {
        const float eps = 1e-5f;
        return Mathf.Abs(a.m00 - b.m00) <= eps && Mathf.Abs(a.m01 - b.m01) <= eps && Mathf.Abs(a.m02 - b.m02) <= eps && Mathf.Abs(a.m03 - b.m03) <= eps
            && Mathf.Abs(a.m10 - b.m10) <= eps && Mathf.Abs(a.m11 - b.m11) <= eps && Mathf.Abs(a.m12 - b.m12) <= eps && Mathf.Abs(a.m13 - b.m13) <= eps
            && Mathf.Abs(a.m20 - b.m20) <= eps && Mathf.Abs(a.m21 - b.m21) <= eps && Mathf.Abs(a.m22 - b.m22) <= eps && Mathf.Abs(a.m23 - b.m23) <= eps
            && Mathf.Abs(a.m30 - b.m30) <= eps && Mathf.Abs(a.m31 - b.m31) <= eps && Mathf.Abs(a.m32 - b.m32) <= eps && Mathf.Abs(a.m33 - b.m33) <= eps;
    }

    // =========================================================================
    // IXRayRenderSink implementation (zero-alloc batched uGUI output)
    // =========================================================================

    float IXRayRenderSink.EstimateTagWidth(string text, float uiScale)
    {
        float fontSize = Mathf.Clamp(10.5f * uiScale, 8f, 22f);
        return text.Length * (fontSize * 0.62f) + 12f * uiScale;
    }

    void IXRayRenderSink.DrawRect(Rect r, Color c) => _meshGraphic.AddRect(r, c);
    void IXRayRenderSink.DrawBorder(Rect r, Color c) => _meshGraphic.AddBorder(r, c);
    void IXRayRenderSink.DrawDot(Vector2 center, float radius, Color c) => _meshGraphic.AddDot(center, radius, c);
    void IXRayRenderSink.DrawCross(Vector2 c, float arm, float thick, Color col) => _meshGraphic.AddCross(c, arm, thick, col);
    void IXRayRenderSink.DrawLine(Vector2 a, Vector2 b, float width, Color color) => _meshGraphic.AddLine(a, b, width, color);
    void IXRayRenderSink.DrawDashedLine(Vector2 a, Vector2 b, float dashLen, float gapLen, float width, Color color) => _meshGraphic.AddDashedLine(a, b, dashLen, gapLen, width, color);
    void IXRayRenderSink.DrawArrow(Vector2 a, Vector2 b, float width, float headSize, Color color) => _meshGraphic.AddArrow(a, b, width, headSize, color);
    void IXRayRenderSink.DrawRing(Vector2 center, float radius, float width, Color color) => _meshGraphic.AddRing(center, radius, width, color);
    void IXRayRenderSink.DrawArc(Vector2 center, float radius, float startDeg, float endDeg, float width, Color color, int segments) => _meshGraphic.AddArc(center, radius, startDeg, endDeg, width, color, segments);

    void IXRayRenderSink.DrawTagBox(Rect r, string text, Color col, float uiScale)
    {
        _meshGraphic.AddRect(r, Weapon3DPhysicsOverlay.BgTag);
        _meshGraphic.AddBorder(r, new Color(col.r, col.g, col.b, 0.52f));
        if (_usedTags >= _tagPool.Length)
            return;

        float fontSize = Mathf.Clamp(10.5f * uiScale, 8f, 22f);
        _tagPool[_usedTags++].Apply(
            new Vector2(r.x + 4f * uiScale, r.y),
            new Vector2(Mathf.Max(20f, r.width - 6f * uiScale), r.height),
            text,
            col,
            fontSize);
    }

    void IXRayRenderSink.DrawMicroLabel(Vector2 pos, string text, Color col, float uiScale)
    {
        if (_usedMicros >= _microPool.Length)
            return;

        float fontSize = Mathf.Clamp(9.5f * uiScale, 7f, 18f);
        float w = text.Length * (fontSize * 0.62f) + 12f * uiScale;
        _microPool[_usedMicros++].Apply(pos, new Vector2(w, 14f * uiScale), text, col, fontSize);
    }
}
