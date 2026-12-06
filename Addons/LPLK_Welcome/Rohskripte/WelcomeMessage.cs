using System.Globalization;
using System.Text;

namespace LPLK_Welcome;

internal static class WelcomeMessage
{
    internal static string Compose(string name, string greeting)
    {
        string safeName = CleanName(name);
        string welcome = safeName.Length == 0 ? "Willkommen!" : $"Willkommen, {safeName}!";
        return greeting.Length == 0 ? welcome : $"{welcome} {greeting}";
    }

    private static string CleanName(string name)
    {
        const int maxRunes = 40;
        var clean = new StringBuilder();
        bool insertSpace = false;
        int runes = 0;
        foreach (Rune rune in name.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune))
            {
                insertSpace = clean.Length != 0;
                continue;
            }

            if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.PrivateUse)
                continue;

            if (insertSpace && runes < maxRunes - 1)
            {
                clean.Append(' ');
                runes++;
            }

            clean.Append(rune.ToString());
            insertSpace = false;
            if (++runes == maxRunes) break;
        }

        return clean.ToString();
    }
}
