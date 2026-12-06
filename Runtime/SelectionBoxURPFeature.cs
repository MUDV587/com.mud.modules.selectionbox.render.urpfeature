using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MUD.Modules.SelectionBox.Render.URPFeature
{
    public interface ISelectionBoxURPProvider
    {
        bool IsVisible { get; }
        SelectionBoxSnapshot Snapshot { get; }
        Camera TargetCamera { get; }
        float WorldY { get; }
    }

    /// <summary>URP renderer feature drawing selection rects in one command buffer. Single-pass shader, one draw per box.</summary>
    public sealed class SelectionBoxURPFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public class Settings
        {
            public RenderPassEvent passEvent = RenderPassEvent.AfterRenderingTransparents;
            [Tooltip("Optional material. Only its shader is used; properties are set per draw.")]
            public Material material;
            [Tooltip("World-space Y of the XZ ground plane / screen distance for Screen rects.")]
            public float worldY = 0f;
            public float screenDistance = 10f;
        }

        public Settings settings = new Settings();
        private SelectionBoxURPPass _pass;
        private static readonly List<ISelectionBoxURPProvider> Providers = new List<ISelectionBoxURPProvider>(4);

        public static void Register(ISelectionBoxURPProvider provider)
        {
            if (provider != null && !Providers.Contains(provider)) Providers.Add(provider);
        }

        public static void Unregister(ISelectionBoxURPProvider provider) => Providers.Remove(provider);

        public override void Create()
        {
            _pass = new SelectionBoxURPPass(settings) { renderPassEvent = settings.passEvent };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
if (_pass == null || Providers.Count == 0) return;
            _pass.Setup(Providers);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing) => _pass?.Dispose();

        private sealed class SelectionBoxURPPass : ScriptableRenderPass
        {
            private readonly Settings _settings;
            private readonly List<ISelectionBoxURPProvider> _providers = new List<ISelectionBoxURPProvider>(4);
            private readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
            private Mesh _mesh;
            private Material _material;
            private CommandBuffer _cmd;

            public SelectionBoxURPPass(Settings settings) => _settings = settings;

            public void Setup(List<ISelectionBoxURPProvider> providers)
            {
                _providers.Clear();
                _providers.AddRange(providers);
            }

            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
if (_providers.Count == 0) return;
                EnsureResources();
                if (_material == null || _mesh == null) return;

                var cam = renderingData.cameraData.camera;
                _cmd ??= new CommandBuffer { name = "SelectionBoxURP" };
                _cmd.Clear();

                for (int i = 0; i < _providers.Count; i++)
                {
                    var p = _providers[i];
                    if (p == null || !p.IsVisible) continue;
                    var snap = p.Snapshot;
                    if (!snap.IsVisible) continue;
                    if (p.TargetCamera != null && p.TargetCamera != cam) continue;
                    DrawSnapshot(_cmd, cam, snap, p.WorldY);
                }

context.ExecuteCommandBuffer(_cmd);
            }

            private void DrawSnapshot(CommandBuffer cmd, Camera cam, SelectionBoxSnapshot snap, float worldY)
            {
                var rect = snap.Rect.Rect;
                float w = Mathf.Max(SelectionBoxRenderMath.MinSize, rect.width);
                float h = Mathf.Max(SelectionBoxRenderMath.MinSize, rect.height);

                Matrix4x4 matrix;
                Vector3 worldCenter;
                float ppu;

                if (snap.Rect.Space == SelectionBoxSpace.WorldXZ)
                {
                    float y = worldY + snap.Layering.Outline.ZOffset;
                    worldCenter = new Vector3(rect.center.x, y, rect.center.y);
                    // quad (local XY) rotated +90° about X to lie flat on world XZ
                    matrix = Matrix4x4.TRS(worldCenter, Quaternion.Euler(90f, 0f, 0f), new Vector3(w, h, 1f));
                    ppu = cam != null ? SelectionBoxRenderMath.PixelsPerUnitOnXZ(cam, worldCenter) : 1f;
                }
                else
                {
                    float dist = _settings.screenDistance;
                    var bl = cam.ScreenToWorldPoint(new Vector3(rect.xMin, rect.yMin, dist));
                    var tl = cam.ScreenToWorldPoint(new Vector3(rect.xMin, rect.yMax, dist));
                    var tr = cam.ScreenToWorldPoint(new Vector3(rect.xMax, rect.yMax, dist));
                    var br = cam.ScreenToWorldPoint(new Vector3(rect.xMax, rect.yMin, dist));
                    worldCenter = (bl + tr) * 0.5f;
                    var right = br - bl; var up = tl - bl;
                    float width = Mathf.Max(SelectionBoxRenderMath.MinSize, right.magnitude);
                    float height = Mathf.Max(SelectionBoxRenderMath.MinSize, up.magnitude);
                    var rot = Quaternion.LookRotation(cam.transform.forward, up.sqrMagnitude > 1e-6f ? up.normalized : cam.transform.up);
                    matrix = Matrix4x4.TRS(worldCenter, rot, new Vector3(width, height, 1f));
                    w = width; h = height;
                    ppu = SelectionBoxRenderMath.PixelsPerUnitFacingCamera(cam, worldCenter, dist);
                }

                var resolved = SelectionBoxMaterial.Resolve(snap.Style, new Vector2(w, h), ppu);
                _mpb.Clear();
                SelectionBoxMaterial.Apply(_mpb, resolved, 2f); // single pass

                cmd.DrawMesh(_mesh, matrix, _material, 0, 0, _mpb);
            }

            private void EnsureResources()
            {
                if (_mesh == null)
                {
                    _mesh = new Mesh { name = "SelectionBoxURP", hideFlags = HideFlags.HideAndDontSave };
                    _mesh.SetVertices(new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(0.5f, -0.5f, 0) });
                    _mesh.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
                    _mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
                    _mesh.RecalculateBounds();
                }
                if (_material == null)
                {
                    var shader = _settings.material != null ? _settings.material.shader : Shader.Find(SelectionBoxMaterial.ShaderName);
                    if (shader != null)
                        _material = new Material(shader) { name = "SelectionBoxURP", hideFlags = HideFlags.HideAndDontSave };
                }
            }

            public void Dispose()
            {
                if (_mesh != null) Object.DestroyImmediate(_mesh);
                if (_material != null) Object.DestroyImmediate(_material);
                _cmd?.Dispose();
                _cmd = null;
            }
        }
    }
}



