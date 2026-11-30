using System;
using System.IO;
using QiQiGame.Whitebox;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace QiQiGame.WhiteboxEditor
{
    public static class FreePlacementRender
    {
        private const string MenuPath = "QiQiGame/首关/导出常态与网格白模图";
        private const string Level = "L1_ZiTengXiDie_FreePlacement";

        [MenuItem(MenuPath, true)]
        private static bool Available() => EditorApplication.isPlaying &&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == Level;

        [MenuItem(MenuPath)]
        private static void ExportCurrentView()
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../docs/level/level_one_demo/whitebox"));
            ExportPair(UnityEngine.Object.FindObjectOfType<FreePlacementPreview>(), Camera.main, folder);
            Debug.Log("自由放置白模图已导出到 " + folder);
        }

        public static void ExportPair(FreePlacementPreview preview, Camera camera, string folder)
        {
            if (!preview || !camera) throw new InvalidOperationException("需要自由放置场景及其主相机。");
            bool originalGrid = preview.GridVisible;
            bool allowAsync = ShaderUtil.allowAsyncCompilation;
            float originalAspect = camera.aspect;
            var originalActive = RenderTexture.active;
            var originalTarget = camera.targetTexture;
            const int width = 1600, height = 900;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                camera.targetTexture = target;
                camera.aspect = (float)width / height;
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                if (!RenderPipeline.SupportsRenderRequest(camera, request))
                    throw new InvalidOperationException("当前渲染管线无法导出主相机。");
                byte[] Capture(bool withGrid)
                {
                    preview.SetGridVisible(withGrid);
                    RenderPipeline.SubmitRenderRequest(camera, request);
                    RenderPipeline.SubmitRenderRequest(camera, request);
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    pixels.Apply();
                    return pixels.EncodeToPNG();
                }

                // Warm the shared materials before recording the pair in the same frame.
                RenderPipeline.SubmitRenderRequest(camera, request);
                byte[] normal = Capture(false);
                byte[] grid = Capture(true);
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, "free-placement-normal.png"), normal);
                File.WriteAllBytes(Path.Combine(folder, "free-placement-grid.png"), grid);
            }
            finally
            {
                preview.SetGridVisible(originalGrid);
                camera.targetTexture = originalTarget;
                camera.aspect = originalAspect;
                ShaderUtil.allowAsyncCompilation = allowAsync;
                RenderTexture.active = originalActive;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(pixels);
            }
        }
    }
}
