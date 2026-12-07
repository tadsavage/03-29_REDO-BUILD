using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SaveLoadSystem
{
    public class SaveThumbnailCapture : MonoBehaviour
    {
        private const int THUMB_WIDTH = 960;   // was 320 x 180: the title screen shows it large
        private const int THUMB_HEIGHT = 540;

        public void CaptureThumbnail(string saveFolderPath, string fileName,
                                     Action<Texture2D> onComplete)
        {
            StartCoroutine(CaptureRoutine(saveFolderPath, fileName, onComplete));
        }

        public static Texture2D LoadThumbnailFromDisk(string fullPath)
        {
            if (!File.Exists(fullPath)) return null;

            byte[] pngBytes = File.ReadAllBytes(fullPath);
            Texture2D texture = new Texture2D(THUMB_WIDTH, THUMB_HEIGHT,
                                               TextureFormat.RGB24, false);
            texture.LoadImage(pngBytes);
            return texture;
        }

        private IEnumerator CaptureRoutine(string saveFolderPath,
                                           string fileName,
                                           Action<Texture2D> onComplete)
        {
            yield return new WaitForEndOfFrame();

            // 1. The world as the game camera sees it, WITHOUT the HUD or the save window (overlay UI is not part of a
            //    camera render). The title screen's Load Manifest shows this picture large. Falls back to a screen grab.
            Texture source = null;
            RenderTexture camRT = null;
            Texture2D screenCapture = null;
            var cam = Camera.main;
            if (cam != null && cam.isActiveAndEnabled)
            {
                camRT = RenderTexture.GetTemporary(THUMB_WIDTH * 2, THUMB_HEIGHT * 2, 24, RenderTextureFormat.ARGB32);
                var prevTarget = cam.targetTexture;
                try
                {
                    cam.targetTexture = camRT;
                    cam.Render();
                    source = camRT;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[SaveThumbnailCapture] Camera render failed, using a screen grab: {e.Message}");
                }
                finally
                {
                    cam.targetTexture = prevTarget;
                    cam.ResetAspect();
                }
            }
            if (source == null)
            {
                screenCapture = ScreenCapture.CaptureScreenshotAsTexture();
                source = screenCapture;
            }

            // 2. Downsample via temporary RT
            RenderTexture resizeRT = RenderTexture.GetTemporary(
                THUMB_WIDTH, THUMB_HEIGHT, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(source, resizeRT);
            if (camRT != null) RenderTexture.ReleaseTemporary(camRT);

            // 3. Read back into thumbnail texture
            Texture2D thumbnail = new Texture2D(THUMB_WIDTH, THUMB_HEIGHT,
                                                TextureFormat.RGB24, false);
            RenderTexture previousActive = RenderTexture.active;
            RenderTexture.active = resizeRT;
            thumbnail.ReadPixels(new Rect(0, 0, THUMB_WIDTH, THUMB_HEIGHT), 0, 0);
            thumbnail.Apply();

            // 4. Cleanup
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(resizeRT);
            if (screenCapture != null) Destroy(screenCapture);

            // 5. Write PNG
            byte[] pngBytes = thumbnail.EncodeToPNG();
            string fullPath = Path.Combine(saveFolderPath, fileName);
            File.WriteAllBytes(fullPath, pngBytes);

            onComplete?.Invoke(thumbnail);
        }
    }
}
