using OpenDreamShared.Dream;
using Robust.Client.Graphics;

namespace OpenDreamClient.Rendering;

// A plane master's color matrix gets the colors of what's drawn on the plane, and its alpha. The plane's render target has
// the colors times their alpha, and the alpha isn't right where something's drawn with BLEND_ADD. So a plane that has a color
// matrix is drawn a second time, for how much its sprites cover.
internal sealed partial class DreamViewOverlay {
    private ShaderInstance _planeCoverageInstance = default!, _planeColorMatrixInstance = default!;

    /// <summary>
    /// What's being drawn onto a plane is how much it covers, instead of its colors
    /// </summary>
    private bool _drawingCoverage;

    private void InitPlaneColors() {
        _planeCoverageInstance = _protoManager.Index<ShaderPrototype>(OdShaderId.PlaneCoverage).InstanceUnique();
        _planeColorMatrixInstance = _protoManager.Index<ShaderPrototype>(OdShaderId.PlaneColorMatrix).InstanceUnique();
    }

    /// <summary>
    /// Starts drawing how much of a plane its sprites cover
    /// </summary>
    /// <returns>The render target to draw it onto, which has it for the rest of the frame</returns>
    public IRenderTexture BeginPlaneCoverage(Vector2i size) {
        var target = _renderTargetPool.Rent(size);

        _renderTargetPool.ReturnAtEndOfFrame(target);
        _drawingCoverage = true;
        return target;
    }

    public void EndPlaneCoverage() {
        _drawingCoverage = false;
    }

    /// <summary>
    /// The shader that applies a plane master's color matrix to its plane. The matrix isn't set yet.
    /// </summary>
    public ShaderInstance GetPlaneColorShader(RendererMetaData master) {
        var shader = _planeColorMatrixInstance.Duplicate();

        shader.SetParameter("coverage", master.PlaneCoverage!);
        shader.SetParameter("multiplies", master.BlendMode == BlendMode.Multiply);
        return shader;
    }

    /// <summary>
    /// Whether something drawn on a plane makes it less transparent. BLEND_MULTIPLY and BLEND_SUBTRACT only change the
    /// colors that are already there.
    /// </summary>
    private static bool CoversPlane(BlendMode blendMode) {
        return blendMode is not (BlendMode.Multiply or BlendMode.Subtract);
    }

    /// <summary>
    /// The color to draw something onto the lighting plane in that covers it completely
    /// </summary>
    private Color LightOrCoverage(Color light) {
        return _drawingCoverage ? Color.White : light;
    }
}
