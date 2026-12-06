using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using MUD.Modules.SelectionBox;

namespace MUD.Modules.SelectionBox.Render.URPFeature.Tests
{
    public sealed class SelectionBoxURPFeaturePixelTests
    {
        [Test]
        public void WorldXZ_SinglePass_Golden_Pixels()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
                Assert.Ignore("URP render pipeline required");
            if (Shader.Find("MUD/SelectionBox/Rect") == null)
                Assert.Ignore("MUD/SelectionBox/Rect shader required");

            var camGO = new GameObject("PixelTestCam");
            var cam = camGO.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 5f;
            cam.transform.position = new Vector3(0f, 10f, 0f);
            cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0); cam.cullingMask = ~0;

            var go = new GameObject("PixelTestBox");
            var r = go.AddComponent<URPSelectionBoxRenderer>();
            r.ConfigureWorld(cam, 0f);
            var style = SelectionBoxStyle.DefaultWorld; style.StrokeWidth = 0.1f;
            r.Apply(new SelectionBoxSnapshot
            {
                Rect = new SelectionBoxRectData { State = SelectionBoxState.Dragging, Space = SelectionBoxSpace.WorldXZ, Rect = new Rect(-1f, -1f, 2f, 2f), PointerId = -1 },
                Style = style, Layering = SelectionBoxLayering.Default,
            });
            SelectionBoxURPFeature.Register(r); // P5 pixel test; not asserting OnEnable timing here

            RenderTexture rt = null; Texture2D tex = null; var prev = RenderTexture.active;
            int nonzero = 0; Color center = default, outside = default;
            try
            {
                const int W = 64, H = 64;
                rt = new RenderTexture(W, H, 24); tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(); RenderTexture.active = prev; cam.targetTexture = null;
                foreach (var p in tex.GetPixels()) if (p.a > 0.01f) nonzero++;
                center = tex.GetPixel(W / 2, H / 2); outside = tex.GetPixel(W - 1, H - 1);
            }
            finally
            {
                RenderTexture.active = prev;
                SelectionBoxURPFeature.Unregister(r);
                if (tex != null) Object.DestroyImmediate(tex);
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
                Object.DestroyImmediate(go); Object.DestroyImmediate(camGO);
            }

            Assert.Greater(nonzero, 0, "selection box should render pixels");
            Assert.Greater(center.a, 0.001f, "center should be filled");
            Assert.Less(outside.a, 0.001f, "corner outside box should be transparent");
        }
    }
}
