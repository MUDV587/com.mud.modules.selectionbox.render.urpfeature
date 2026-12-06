using UnityEngine;

namespace MUD.Modules.SelectionBox.Render.URPFeature
{
    /// <summary>Feeds a snapshot to <see cref="SelectionBoxURPFeature"/>. Rendering happens in a URP pass; no GameObjects are spawned.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("MUD/SelectionBox/URP Feature Selection Box Renderer")]
    public sealed class URPSelectionBoxRenderer : MonoBehaviour, ISelectionBoxRenderer, ISelectionBoxURPProvider, IWorldRectCapable, IScreenOverlayCapable, IStyleCapable, IDashAnimatedCapable, ISpriteLayeredCapable
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private float worldY = 0f;

        private const SelectionBoxFeature Features =
            SelectionBoxFeature.Screen | SelectionBoxFeature.WorldXZ |
            SelectionBoxFeature.Fill | SelectionBoxFeature.Stroke |
            SelectionBoxFeature.CornerRadius | SelectionBoxFeature.DashedStroke |
            SelectionBoxFeature.AnimatedDash | SelectionBoxFeature.ScreenPixelStroke |
            SelectionBoxFeature.WorldUnitStroke | SelectionBoxFeature.Layering;

        private SelectionBoxSnapshot _snapshot;
        private bool _visible;
        private Camera _cachedMainCamera;

        public bool IsSupported => true;
        public bool IsVisible => _visible;
        public bool Supports(SelectionBoxFeature feature) => (Features & feature) == feature;

        public SelectionBoxSnapshot Snapshot => _snapshot;
        public Camera TargetCamera => targetCamera != null ? targetCamera : (_cachedMainCamera != null ? _cachedMainCamera : (_cachedMainCamera = Camera.main));
        public float WorldY => worldY;

        private void OnEnable() => SelectionBoxURPFeature.Register(this);
        private void OnDisable() => SelectionBoxURPFeature.Unregister(this);

        public void ConfigureWorld(Camera worldCamera, float worldY = 0f) { targetCamera = worldCamera; _cachedMainCamera = null; this.worldY = worldY; }
        public void ConfigureScreenOverlay(Canvas canvas)
        {
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay && canvas.worldCamera != null)
            { targetCamera = canvas.worldCamera; _cachedMainCamera = null; }
        }

        public void SetStyle(SelectionBoxStyle style) { _snapshot.Style = style; }
        public void SetDashAnimation(bool enabled, float speed, float direction, DashTimeSource timeSource)
        {
            var s = _snapshot.Style;
            s.DashAnimated = enabled; s.DashSpeed = speed;
            s.DashDirection = direction == 0f ? 1f : direction; s.DashTimeSource = timeSource;
            _snapshot.Style = s;
        }
        public void SetLayering(SelectionBoxLayering layering) => _snapshot.Layering = layering;
        public void SetVisible(bool visible) => _visible = visible;
        public void Apply(in SelectionBoxSnapshot snapshot) { _snapshot = snapshot; _visible = snapshot.IsVisible; }
        public void Dispose() { if (this != null) Destroy(gameObject); }
    }
}
