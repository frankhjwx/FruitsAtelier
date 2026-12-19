namespace FruitsAtelier.App.Platform;

internal sealed partial class EditorWindow
{
    private bool? titleBarLightTheme;

    private void RefreshTitleBarTheme()
    {
        bool light = view.LightEditorTheme;
        if (titleBarLightTheme == light) return;
        int dark = light ? 0 : 1;
        Native.DwmSetWindowAttribute(hwnd, 20, ref dark, 4);
        titleBarLightTheme = light;
    }
}
