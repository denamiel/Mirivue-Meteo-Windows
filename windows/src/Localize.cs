using System;
using System.Globalization;
namespace MeteoWindows;
public static class L
{
    static readonly string SystemLanguage = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
    public static bool French {get;private set;} = SystemLanguage=="fr";
    public static CultureInfo Culture => CultureInfo.GetCultureInfo(French?"fr-FR":"en-GB");
    public static string Pick(string? preferred,string system) =>
        preferred=="fr"?"fr":preferred=="en"?"en":system.StartsWith("fr",StringComparison.OrdinalIgnoreCase)?"fr":"en";
    public static void Apply(string? preferred) {
        French=Pick(preferred,SystemLanguage)=="fr";
        CultureInfo.DefaultThreadCurrentCulture=Culture;
        CultureInfo.DefaultThreadCurrentUICulture=Culture;
        CultureInfo.CurrentCulture=Culture;
        CultureInfo.CurrentUICulture=Culture;
    }
    public static string T(string fr,string en)=>French?fr:en;
}
