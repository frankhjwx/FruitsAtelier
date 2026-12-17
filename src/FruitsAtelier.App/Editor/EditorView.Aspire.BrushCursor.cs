using FruitsAtelier.App.Rendering;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private bool brushCursorVisible;
    public bool UsesCanvasCursor => TestplayUsesCursor || brushCursorVisible;

    private void DrawShapeCursor(ICanvas c)
    {
        if (shapeOperation == default && aspireBrush != AspireBrush.Draw) return;
        if (!DockContentInputAvailable || !AspireActive && SelectedShape() is null || notesLocked
            || !plot.Contains(mouseX, mouseY) || editField >= 0 || menu >= 0 || contextItems.Count > 0
            || drag is not (DragKind.None or DragKind.Aspire) || PointerOverCanvasBackgroundDim) return;
        foreach (var hit in hits) if (hit.Bounds.Contains(mouseX, mouseY)) return;
        DrawBrushIcon(c, mouseX, mouseY, shapeOperation.Sign < 0, 1);
        brushCursorVisible = true;
    }

    private void DrawBrushIcon(ICanvas c, float x, float y, bool erase, float scale)
    {
        uint ink = erase ? Gold : Accent;
        void Line(float ax, float ay, float bx, float by, uint colour, float stroke) =>
            c.Line(x + ax * scale, y + ay * scale, x + bx * scale, y + by * scale, colour, stroke * scale);
        if (erase)
        {
            Line(3, -3, 15, -15, Background, 12);
            Line(3, -3, 15, -15, Foreground, 9);
            Line(8, -8, 15, -15, ink, 9);
            Line(0, 1, 11, 1, Background, 3);
            Line(0, 1, 11, 1, ink, 1.5f);
        }
        else
        {
            Line(5, -5, 17, -17, Background, 8);
            Line(5, -5, 17, -17, Foreground, 5);
            Line(7, -7, 10, -10, ink, 5);
            c.Circle(x + 4 * scale, y - 4 * scale, 5 * scale, Background);
            c.Circle(x + 4 * scale, y - 4 * scale, 3.5f * scale, ink);
            Line(0, 0, 4, -4, ink, 3);
        }
        if (scale < 1) return;
        c.Circle(x + 17, y - 2, 6, Background);
        Line(14, -2, 20, -2, ink, 2);
        if (!erase) Line(17, -5, 17, 1, ink, 2);
    }
}
