namespace SimpleStretch.UI;

public static class Theme
{
    public static readonly Color Background = Color.FromArgb(0x1A, 0x1C, 0x22);
    public static readonly Color Card = Color.FromArgb(0x23, 0x26, 0x2F);
    public static readonly Color CardHover = Color.FromArgb(0x2C, 0x30, 0x3B);
    public static readonly Color Border = Color.FromArgb(0x35, 0x39, 0x45);

    public static readonly Color Accent = Color.FromArgb(0x00, 0xC8, 0x8C);
    public static readonly Color AccentDim = Color.FromArgb(0x00, 0x8F, 0x64);
    public static readonly Color Danger = Color.FromArgb(0xE5, 0x5B, 0x5B);

    public static readonly Color Text = Color.FromArgb(0xE9, 0xEC, 0xF1);
    public static readonly Color Muted = Color.FromArgb(0x93, 0x9B, 0xA8);

    public static readonly Font H1 = new("Segoe UI Semibold", 15F);
    public static readonly Font H2 = new("Segoe UI Semibold", 10F);
    public static readonly Font Body = new("Segoe UI", 9.5F);
    public static readonly Font Small = new("Segoe UI", 8.5F);
    public static readonly Font Big = new("Segoe UI Semibold", 13F);

    public static Button FlatButton(string text, Color? back = null, Color? fore = null)
    {
        var b = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = back ?? Card,
            ForeColor = fore ?? Text,
            Font = Body,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        b.FlatAppearance.BorderColor = Border;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(b.BackColor, 0.15f);
        b.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(b.BackColor, 0.05f);
        return b;
    }

    public static Label Lbl(string text, Font? font = null, Color? fore = null) => new()
    {
        Text = text,
        AutoSize = true,
        Font = font ?? Body,
        ForeColor = fore ?? Text,
        BackColor = Color.Transparent,
    };

    public static void UseDarkTitleBar(IWin32Window window)
    {
        try
        {
            int on = 1;

            if (NativeDwm.DwmSetWindowAttribute(window.Handle, 20, ref on, sizeof(int)) != 0)
                NativeDwm.DwmSetWindowAttribute(window.Handle, 19, ref on, sizeof(int));
        }
        catch
        {
        }
    }

    private static class NativeDwm
    {
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    }
}
