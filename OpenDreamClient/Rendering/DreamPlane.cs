using OpenDreamShared.Dream;
using Robust.Client.Graphics;
using Robust.Shared.Utility;

namespace OpenDreamClient.Rendering;

internal sealed class DreamPlane(IRenderTexture mainRenderTarget) : IDisposable {
    public IRenderTexture RenderTarget => _temporaryRenderTarget ?? mainRenderTarget;
    public RendererMetaData? Master;
    public bool Enabled = true;

    public readonly List<RendererMetaData> Sprites = new();

    private IRenderTexture? _temporaryRenderTarget;

    public void Clear() {
        Master = null;
        Sprites.Clear();
        _temporaryRenderTarget = null;
    }

    public void Dispose() {
        mainRenderTarget.Dispose();
        Clear();
    }

    /// <summary>
    /// Sets this plane's main render target<br/>
    /// Persists through calls to <see cref="Clear()"/>
    /// </summary>
    public void SetMainRenderTarget(IRenderTexture renderTarget) {
        mainRenderTarget.Dispose();
        mainRenderTarget = renderTarget;
    }

    /// <summary>
    /// Sets this plane's render target until the next <see cref="Clear()"/>
    /// </summary>
    public void SetTemporaryRenderTarget(IRenderTexture renderTarget) {
        DebugTools.Assert(_temporaryRenderTarget == null, "Temporary render target has already been set");
        _temporaryRenderTarget = renderTarget;
    }

    /// <summary>
    /// Clears this plane's render target, then draws all the plane's icons onto it
    /// </summary>
    /// <param name="skipShadowMasked">Leave out the map sprites line-of-sight shadows can hide (opendream.pixel_shadows)</param>
    public void Draw(DreamViewOverlay overlay, DrawingHandleWorld handle, Box2 worldAABB, bool skipShadowMasked = false) {
        DrawSprites(overlay, handle, worldAABB, mainRenderTarget, skipShadowMasked);

        if (Master != null && Enabled && !Master.ColorMatrixToApply.Equals(ColorMatrix.Identity)) {
            var coverage = overlay.BeginPlaneCoverage(mainRenderTarget.Size);

            DrawSprites(overlay, handle, worldAABB, coverage, skipShadowMasked);
            overlay.EndPlaneCoverage();
            Master.PlaneCoverage = coverage.Texture;
        }

        if (_temporaryRenderTarget != null) {
            // Draw again, but with the color applied
            handle.RenderInRenderTarget(_temporaryRenderTarget, () => {
                if (Master == null || !Enabled)
                    return;

                Master.TextureOverride = mainRenderTarget.Texture;
                var texture = Master.GetTexture(overlay, handle);
                Master.TextureOverride = null;
                Master.PlaneCoverage = null; // It has the matrix now
                if (texture == null)
                    return;

                handle.UseShader(overlay.GetBlendAndColorShader(Master, useOverlayMode: true));
                handle.SetTransform(DreamViewOverlay.CreateRenderTargetFlipMatrix(_temporaryRenderTarget.Size, Master.MainIcon?.TextureRenderOffset ?? Vector2.Zero));
                handle.DrawTextureRect(texture, new Box2(Vector2.Zero, texture.Size), Master.ColorToApply);
            }, new Color());
        }
    }

    /// <summary>
    /// Clears a render target, then draws all the plane's icons onto it
    /// </summary>
    private void DrawSprites(DreamViewOverlay overlay, DrawingHandleWorld handle, Box2 worldAABB, IRenderTexture target, bool skipShadowMasked) {
        handle.RenderInRenderTarget(target, () => {
            if (!Enabled) // Inside the RenderInRenderTarget() to ensure it gets cleared
                return;

            // The render target may have more pixels than the view (see DreamViewOverlay.ViewScale)
            var size = overlay.BeginPlaneDraw(target.Size);
            overlay.BeginGround3D(handle, size, this);

            foreach (var sprite in Sprites) {
                if (skipShadowMasked && sprite.ShadowMasked)
                    continue;

                overlay.DrawFogBehind(handle, size, sprite);

                var positionOffset = -worldAABB.BottomLeft;

                if (sprite.HasRenderSource && overlay.RenderSourceLookup.TryGetValue(sprite.RenderSource!, out var renderSourceTexture)) {
                    sprite.TextureOverride = renderSourceTexture.Texture;
                    sprite.OverrideLayers = overlay.RenderSourceLayers.GetValueOrDefault(sprite.RenderSource!);
                }

                overlay.DrawIcon(handle, size, sprite, positionOffset, project3D: true);
            }

            overlay.EndGround3D(handle, size);
            overlay.EndPlaneDraw(handle);
        }, new Color());
    }

    /// <summary>
    /// Draws what can be clicked on this plane onto the current render target, each sprite in its own color, or puts it on
    /// the click map (DreamViewOverlay.Clicks.cs)
    /// </summary>
    public void DrawClickable(DrawingHandleWorld handle, DreamViewOverlay overlay, Vector2i renderTargetSize, Box2 worldAABB) {
        if (Master?.MouseOpacity == MouseOpacity.Transparent || !Enabled)
            return;

        overlay.BeginMouseMap3D(handle, renderTargetSize, this);

        foreach (var sprite in Sprites) {
            var letsMouseThrough = overlay.FindsHiddenFromMouse && sprite.IsHiddenFromMouse;
            if (!letsMouseThrough && (sprite.MouseOpacity == MouseOpacity.Transparent || sprite.ClickTarget is null or { MouseOpacity: MouseOpacity.Transparent }))
                continue;

            if ((letsMouseThrough ? sprite.OpaqueClickSize : sprite.ClickSize) is not { } textureSize)
                continue;

            // For mouse_opacity = 2, discard transparency but keep the size.
            var texture = letsMouseThrough || sprite.MouseOpacity == MouseOpacity.Opaque ? Texture.White : sprite.DrawnTexture!;

            var posOffset = -worldAABB.BottomLeft + sprite.RenderPosOffset;

            var pos = (sprite.Position + posOffset) * overlay.IconSize + sprite.DrawnOffset;

            overlay.DrawFogBehind(handle, renderTargetSize, sprite);
            overlay.DrawSpriteQuad(handle, texture, textureSize,
                DreamViewOverlay.CalculateDrawingMatrix(sprite.TransformToApply, pos, textureSize, renderTargetSize),
                overlay.GetClickColor(sprite, letsMouseThrough), sprite, renderTargetSize, overlay.GetMouseMapShader(sprite), project3D: true);
        }

        overlay.EndGround3D(handle, renderTargetSize);
        overlay.FlushView3D(handle);
    }
}
