using AngelSix.ThemeEngine;
using AngelSix.Themes.Default;

using Avalonia.Media;

namespace UI_Lab.Themes;

[Theme(FallbackHue = "Neutral")]
public partial class BrandTheme : DefaultTheme
{
    [AccentHue, ColorRamp(HueAware = true)]
    public virtual Color AccentBrand => Color.Parse("#D70040");

    [AccentHue, ColorRamp(HueAware = true)]
    public override Color AccentPrimary => Color.Parse("#D70040");
}
