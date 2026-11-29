using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mokra {
    internal sealed class MokraRoomObservation : IDisposable {
        readonly Camera camera;
        readonly RenderTexture texture;
        float nextFrame;
        bool wasActive;
        public Texture Source => texture;

        public MokraRoomObservation(Camera playerView) {
            camera = new GameObject("Mokra observation camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.CopyFrom(playerView);
            camera.enabled = false;
            camera.rect = new Rect(0,0,1,1);
            camera.depth = -5;
            camera.nearClipPlane = .04f;
            camera.farClipPlane = Mathf.Min(camera.farClipPlane,65);
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.cullingMask &= ~((1 << MokraPanel.Layer) | (1 << MokraPreviewStage.Layer));
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.useOcclusionCulling = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = MokraPanel.Ink;
            int width = Application.isMobilePlatform ? 384 : 640;
            texture = new RenderTexture(width, width * 9 / 20, 16) {
                name = "Mokra public room observation", antiAliasing = 1, useMipMap = false
            };
            texture.Create();
            camera.targetTexture = texture;
        }

        public void Show(Transform target) {
            if (!camera) return;
            camera.enabled = false;
            if (!target) {
                if (wasActive) {
                    var prior = RenderTexture.active;
                    RenderTexture.active = texture;
                    GL.Clear(true,true,MokraPanel.Ink);
                    RenderTexture.active = prior;
                }
                wasActive = false;
                return;
            }
            if (wasActive && Time.unscaledTime < nextFrame) return;
            wasActive = true;
            nextFrame = Time.unscaledTime + .09f;
            var eye = target.position + target.forward * .16f;
            camera.transform.SetPositionAndRotation(eye,target.rotation);
            camera.enabled = true;
        }

        public void Dispose() {
            if (camera) camera.targetTexture = null;
            texture.Release();
            Object.Destroy(texture);
            if (camera) Object.Destroy(camera.gameObject);
        }
    }
}
