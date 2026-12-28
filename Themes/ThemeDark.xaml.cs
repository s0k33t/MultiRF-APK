namespace MultiRfApp.Themes;

/// <summary>Diccionario de recursos del tema oscuro RFKnife. Se mergea/quita en runtime
/// (ver App.ApplyTheme) para sobrescribir las claves App* de Colors.xaml.</summary>
public partial class ThemeDark : ResourceDictionary
{
    public ThemeDark() => InitializeComponent();
}
