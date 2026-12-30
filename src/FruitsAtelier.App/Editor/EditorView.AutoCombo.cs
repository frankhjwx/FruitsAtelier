using System.Globalization;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    internal bool ComboDialogVisible { get; private set; }
    private bool comboFlyout, comboEnabled, comboNext, comboMeasure;
    private Rect comboFlyoutBounds;
    private readonly string[] comboInputs = ["1", "", ""];
    private int comboField = -1;
    private string otherComboInterval = "1";
    private enum ComboScope { New, Preserve, Restore }
    private ComboScope comboScope;
    private (AutoComboState State, int Added, int Removed)? comboPlan;
    private HashSet<Guid> comboSelection = [];

    private void DrawComboFlyout(ICanvas c)
    {
        var button = assistButtons[0];
        float y = Math.Clamp(button.Y, plot.Y, Math.Max(plot.Y, assistPalette.Bottom - 34));
        comboFlyoutBounds = new(button.X - 166, y, 166, 34);
        var area = new Rect(comboFlyoutBounds.X, y, 166 + button.Width, Math.Max(34, button.Height));
        comboFlyout = draftTrack == Guid.Empty && draftBanana == Guid.Empty &&
            (button.Contains(mouseX, mouseY) && assistPalette.Contains(mouseX, mouseY) || comboFlyout && area.Contains(mouseX, mouseY));
        if (!comboFlyout) return;
        c.Fill(comboFlyoutBounds, Surface, 4);
        Button(c, comboFlyoutBounds, L.Get("nc.configure"), OpenComboDialog);
    }

    internal void OpenComboDialog()
    {
        if (LibraryVisible || IsTestplaying || !PrepareFileOperation(preserveMultiview: true)) return;
        menu = -1; contextItems.Clear(); languageMenuOpen = false;
        var state = Document.AutoCombo;
        comboEnabled = state?.Enabled == true;
        comboNext = state?.JoinNext == true;
        comboMeasure = state is null || state.Beats == 0;
        comboInputs[0] = (comboMeasure ? state?.Measures ?? 1 : state!.Beats).ToString(CultureInfo.InvariantCulture);
        otherComboInterval = "1";
        comboInputs[1] = $"{LibrarySettings.ManualComboColour:X6}";
        comboInputs[2] = $"{LibrarySettings.AutoComboColour:X6}";
        comboSelection = FlagTargets().Except(Document.BananaShowers.Select(b => b.Id)).ToHashSet();
        comboScope = ComboScope.New;
        comboField = -1;
        ComboDialogVisible = true;
        hits.Clear(); fields.Clear();
    }

    private void CloseComboDialog()
    {
        if (!ComboDialogVisible) return;
        ComboDialogVisible = comboFlyout = false;
        comboField = -1;
        comboSelection.Clear(); comboPlan = null;
        hits.Clear(); fields.Clear(); textEditor.Field = "";
    }

    private static bool ComboColourValue(string value, out uint colour)
    {
        colour = 0;
        return value.Length == 6 && uint.TryParse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out colour);
    }

    private void SetComboUnit(bool measures)
    {
        if (comboMeasure == measures) return;
        (comboInputs[0], otherComboInterval) = (otherComboInterval, comboInputs[0]);
        comboMeasure = measures;
    }

    private bool ComboInterval(out double beats, out int measures)
    {
        beats = 0; measures = 1;
        if (comboMeasure)
            return int.TryParse(comboInputs[0], NumberStyles.None, CultureInfo.InvariantCulture, out measures) && measures > 0;
        return double.TryParse(comboInputs[0], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out beats)
            && beats is >= .0625 and <= 64;
    }

    private void ComboPointerDown(float x, float y, int button)
    {
        mouseX = x; mouseY = y;
        comboField = -1;
        var rule = (comboEnabled, comboScope, comboNext, comboMeasure, comboInputs[0]);
        if (button == 0) for (int i = hits.Count - 1; i >= 0; i--)
            if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); break; }
        if (ComboDialogVisible && rule != (comboEnabled, comboScope, comboNext, comboMeasure, comboInputs[0])) UpdateComboPlan();
    }

    private void UpdateComboPlan()
    {
        comboPlan = comboEnabled && comboScope != ComboScope.New && ComboInterval(out var beats, out int measures) && conversion is { Success: true }
            ? AutoComboResolver.PlanSelection(Document, comboSelection, comboScope == ComboScope.Preserve, beats, comboNext, conversion, measures)
            : null;
    }

    private void ApplyComboDialog()
    {
        if (!ComboInterval(out double beats, out int measures) || !ComboColourValue(comboInputs[1], out uint manual)
            || !ComboColourValue(comboInputs[2], out uint automatic)) return;
        var old = Document.AutoCombo;
        if ((old?.Enabled ?? false) != comboEnabled || (old?.Beats ?? 0) != beats || (old?.Measures ?? 1) != measures
            || (old?.JoinNext ?? false) != comboNext || comboEnabled && comboScope != ComboScope.New)
        {
            if (!Edit(L.Get("nc.configure"), () =>
            {
                if (comboPlan is { } plan) Document.AutoCombo = plan.State;
                else
                {
                    var state = Document.AutoCombo ??= new();
                    state.Enabled = comboEnabled; state.Beats = beats; state.Measures = measures; state.JoinNext = comboNext;
                }
            })) return;
        }
        if (manual != LibrarySettings.ManualComboColour || automatic != LibrarySettings.AutoComboColour)
        {
            LibrarySettings.ManualComboColour = manual;
            LibrarySettings.AutoComboColour = automatic;
            RequestViewPreference?.Invoke();
        }
        CloseComboDialog();
    }

    private void ComboKey(int key, bool ctrl, bool shift)
    {
        if (key == 27) { CloseComboDialog(); return; }
        if (key == 13) { ApplyComboDialog(); return; }
        if (comboField >= 0 && InputKey("nc:" + comboField, ref comboInputs[comboField], key, ctrl, shift,
            comboField == 0 ? 16 : 6, RequestPasteField) && comboField == 0) UpdateComboPlan();
    }

    private void InsertComboText(string text)
    {
        if (comboField < 0) return;
        string filtered = comboField == 0 ? new(text.Where(ch => char.IsAsciiDigit(ch) || ch == '.').ToArray())
            : new string(text.Where(char.IsAsciiHexDigit).ToArray()).ToUpperInvariant();
        if (filtered.Length > 0)
            comboInputs[comboField] = InsertInput("nc:" + comboField, comboInputs[comboField], filtered, comboField == 0 ? 16 : 6);
        if (comboField == 0) UpdateComboPlan();
    }

    internal Rect ComboDialogBounds => new((width - Math.Min(648, width - 24)) / 2,
        (height - Math.Min(498, height - 24)) / 2, Math.Min(648, width - 24), Math.Min(498, height - 24));

    private void DrawComboDialog(ICanvas c)
    {
        hits.Clear(); fields.Clear();
        var r = ComboDialogBounds;
        c.Fill(new(0, 0, width, height), Background, opacity: .7f);
        c.Fill(r, Panel, 8); c.Stroke(r, Grid, radius: 8);
        float x = r.X + 22, w = r.Width - 44;
        float row = (r.Height - 98) / 9;
        float Y(int i) => r.Y + 49 + row * i + (row - 30) / 2;
        c.Text(L.Get("nc.title"), x, r.Y + 13, 17, Foreground, w, true);
        c.Line(x, r.Y + 44, x + w, r.Y + 44, Grid);
        ToggleSwitch(c, new(x - 9, Y(0), w + 18, 30), L.Get("nc.enable"), comboEnabled, () => comboEnabled = !comboEnabled);
        float label = w * .29f;
        void Label(string key, int i) => c.Text(L.Get(key), x, Y(i) + 6, 12, Muted, label - 5);
        void Option(Rect bounds, string key, bool selected, Action action, bool enabled = true)
        {
            c.Fill(bounds, Surface, 4);
            string text = L.Get(key);
            float font = Math.Min(12, 12 * (bounds.Width - 14) / Math.Max(1, c.MeasureText(text, 12, true)));
            Button(c, bounds, text, action, selected, enabled, font, textPadding: 7);
        }
        void Field(int index, Rect bounds, bool valid)
        {
            string name = "nc:" + index;
            c.Fill(bounds, Background, 4);
            c.Stroke(bounds, !valid ? Error : comboField == index ? Accent : Grid, radius: 4);
            DrawInputText(c, new(bounds.X + 8, bounds.Y + 6, bounds.Width - 16, 18),
                comboInputs[index], 13, comboField == index, name);
            hits.Add(new(bounds, () =>
            {
                comboField = index;
                textEditor.SelectAll(name, comboInputs[index]);
            }, true));
        }
        float space = w - label;
        float half = (space - 6) / 2;
        Label("nc.unit", 1);
        Option(new(x + label, Y(1), half, 30), "nc.measure", comboMeasure, () => SetComboUnit(true));
        Option(new(x + label + half + 6, Y(1), half, 30), "nc.beat", !comboMeasure, () => SetComboUnit(false));
        Label("nc.interval", 2);
        ReadOnlySpan<double> choices = comboMeasure ? [1, 2, 3, 4, 8] : [.5, 1, 2, 3, 4];
        float preset = (space - 90) / choices.Length;
        bool intervalValid = ComboInterval(out double beats, out int measures);
        bool valid = intervalValid;
        for (int i = 0; i < choices.Length; i++)
        {
            double choice = choices[i];
            string text = comboMeasure ? $"{choice:0}" : choice == .5 ? "1/2" : $"{choice:0}/1";
            var box = new Rect(x + label + i * preset, Y(2), preset - 5, 30);
            c.Fill(box, Surface, 4);
            Button(c, box, text, () => comboInputs[0] = choice.ToString(CultureInfo.InvariantCulture),
                valid && choice == (comboMeasure ? measures : beats), fontSize: 12, textPadding: 7);
        }
        Field(0, new(x + w - 88, Y(2), 88, 30), valid);
        Label("nc.crossing", 3);
        Option(new(x + label, Y(3), half, 30), "nc.previous", !comboNext, () => comboNext = false);
        Option(new(x + label + half + 6, Y(3), half, 30), "nc.next", comboNext, () => comboNext = true);
        Label("nc.scope", 4);
        float third = (space - 12) / 3;
        bool selection = comboEnabled && comboSelection.Count > 0 && conversion is { Success: true };
        Option(new(x + label, Y(4), third, 30), "nc.new", !comboEnabled || comboScope == ComboScope.New, () => comboScope = ComboScope.New);
        Option(new(x + label + third + 6, Y(4), third, 30), "nc.preserve", selection && comboScope == ComboScope.Preserve,
            () => comboScope = ComboScope.Preserve, selection);
        Option(new(x + label + 2 * third + 12, Y(4), third, 30), "nc.restore", selection && comboScope == ComboScope.Restore,
            () => comboScope = ComboScope.Restore, selection);
        string hint = !comboEnabled || comboScope == ComboScope.New ? "nc.hint" : comboScope == ComboScope.Preserve ? "nc.keepHint" : "nc.restoreHint";
        c.Text(L.Get(hint), x, Y(5) + 4, 12, Muted, w);
        if (comboPlan is { } plan)
            c.Text($"{L.Get("tools.newComboAbbreviation")}  +{plan.Added}  −{plan.Removed}", x + w - 135, r.Y + 16, 13, Accent, 135, true);
        c.Line(x, Y(6) - 8, x + w, Y(6) - 8, Grid);
        c.Text(L.Get("nc.colours"), x, Y(6) + 5, 14, Foreground, w, true);
        ReadOnlySpan<uint> palette = [0xF2C66D, 0x69DDB5, 0x76C7FF, 0xB09CFF, 0xFA9ED6, 0xFF807E, 0xFFFFFF];
        for (int i = 1; i <= 2; i++)
        {
            int field = i;
            float y = Y(i + 6);
            bool colourValid = ComboColourValue(comboInputs[i], out uint colour);
            valid &= colourValid;
            Label(i == 1 ? "nc.manual" : "nc.auto", i + 6);
            c.Text(L.Get("tools.newComboAbbreviation"), x + label, y + 4, 15, colourValid ? colour : Muted, 34, true);
            float step = Math.Clamp((space - 218) / palette.Length, 0, 28);
            for (int j = 0; step >= 10 && j < palette.Length; j++)
            {
                uint swatch = palette[j];
                float centre = x + label + 32 + (j + .5f) * step;
                float radius = Math.Min(9, step * .34f);
                c.Circle(centre, y + 15, radius, swatch);
                if (colourValid && colour == swatch) c.Circle(centre, y + 15, radius + 3, Foreground, false, 1.3f);
                hits.Add(new(new(centre - step / 2, y, step, 30), () => comboInputs[field] = $"{swatch:X6}", true));
            }
            Field(i, new(x + w - 177, y, 84, 30), colourValid);
            Option(new(x + w - 87, y, 87, 30), "ds.reset", false, () => comboInputs[field] =
                (field == 1 ? LibrarySettings.DefaultManualComboColour : LibrarySettings.DefaultAutoComboColour).ToString("X6"));
        }
        c.Line(x, r.Bottom - 49, x + w, r.Bottom - 49, Grid);
        if (!valid) c.Text(L.Get(intervalValid ? "song.invalidHex" : comboMeasure ? "nc.invalidMeasure" : "nc.invalid"), x, r.Bottom - 32, 12, Error, w - 209);
        Button(c, new(x + w - 200, r.Bottom - 40, 94, 30), L.Get("mac.cancel"), CloseComboDialog);
        Button(c, new(x + w - 100, r.Bottom - 40, 100, 30), L.Get("library.apply"), ApplyComboDialog, active: true, enabled: valid);
    }
}
