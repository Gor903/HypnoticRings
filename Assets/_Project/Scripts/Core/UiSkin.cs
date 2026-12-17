namespace HR.Core
{
    public enum PressKind
    {
        Sink = 0,

        Flash = 1,

        Ripple = 2,
    }

    public enum KnobShape
    {
        Square = 0,
        Round = 1,
    }

    public readonly struct UiSkin
    {
        public readonly double CornerRadius;

        public readonly double OutlineWidth;

        public readonly PressKind Press;
        public readonly KnobShape Knob;

        public readonly double Chamfer;

        public readonly double HardShadow;

        public UiSkin(double cornerRadius, double outlineWidth, PressKind press, KnobShape knob,
                      double chamfer = 0.0, double hardShadow = 0.0)
        {
            CornerRadius = cornerRadius;
            OutlineWidth = outlineWidth;
            Press = press;
            Knob = knob;
            Chamfer = chamfer;
            HardShadow = hardShadow;
        }

        public static UiSkin Default => new UiSkin(0.10, 3.0, PressKind.Sink, KnobShape.Square);

        public static UiSkin For(Theme theme) =>
            ThemeCatalog.TryGet(theme, out var definition) ? definition.Skin : Default;
    }
}
