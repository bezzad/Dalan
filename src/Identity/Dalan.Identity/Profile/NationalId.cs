namespace Dalan.Identity.Profile;

/// <summary>AUTH-47: the Iranian national id (کد ملی): ten digits, the last one a check digit.</summary>
internal static class NationalId
{
    /// <summary>Ten ASCII digits, or null when the text is not a right national id. Persian and Arabic digits are read too.</summary>
    public static string? Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var digits = new char[10];
        var count = 0;
        foreach (var c in text.Trim())
        {
            var value = c is >= '0' and <= '9' ? c - '0'
                : c is >= '۰' and <= '۹' ? c - '۰'
                : c is >= '٠' and <= '٩' ? c - '٠'
                : -1;
            if (value < 0 || count == 10) return null;
            digits[count++] = (char)('0' + value);
        }

        if (count != 10 || Array.TrueForAll(digits, d => d == digits[0])) return null;
        var sum = 0;
        for (var i = 0; i < 9; i++) sum += (digits[i] - '0') * (10 - i);
        var rest = sum % 11;
        var check = digits[9] - '0';
        return (rest < 2 ? check == rest : check == 11 - rest) ? new string(digits) : null;
    }
}
