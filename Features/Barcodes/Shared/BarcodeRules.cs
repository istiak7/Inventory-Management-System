namespace Inventory_Management_System.Features.Barcodes.Shared
{
    // The pages of this feature (System Setup -> Menu).
    public static class BarcodePage
    {
        public const string LabelsRoute = "/barcode-labels";
        public const string SettingsRoute = "/barcode-settings";
    }

    public static class BarcodeFormats
    {
        public const string Code128 = "Code128";
        public const string Ean13 = "Ean13";
        public const string UpcA = "UpcA";
        public static readonly string[] All = [Code128, Ean13, UpcA];

        public static bool IsKnown(string? format) => format is not null && All.Contains(format);
    }

    // Rules with no database in them: what a barcode may look like and how a new one is built.
    public static class BarcodeRules
    {
        // Same as the ProductVariants.Barcode column.
        public const int MaxLength = 50;

        public static string Normalize(string? barcode) => barcode?.Trim() ?? string.Empty;

        // Null when the text can be a barcode, otherwise why not. Any printable English
        // character is allowed: that is what Code 128 can print and every scanner can read.
        public static string? Validate(string barcode)
        {
            if (barcode.Length > MaxLength)
                return $"A barcode can have at most {MaxLength} characters.";
            if (barcode.Any(c => c < 0x20 || c > 0x7E))
                return "A barcode may only contain English letters, digits and common symbols.";
            return null;
        }

        // GS1 check digit for a run of digits (12 digits -> EAN-13, 11 digits -> UPC-A).
        public static char CheckDigit(string digits)
        {
            var sum = 0;
            for (var i = 0; i < digits.Length; i++)
            {
                var digit = digits[digits.Length - 1 - i] - '0';
                sum += i % 2 == 0 ? digit * 3 : digit;
            }
            return (char)('0' + (10 - sum % 10) % 10);
        }

        public static bool IsEan13(string code) => IsGs1(code, 13);
        public static bool IsUpcA(string code) => IsGs1(code, 12);

        private static bool IsGs1(string code, int length) =>
            code.Length == length && code.All(char.IsAsciiDigit) && CheckDigit(code[..^1]) == code[^1];

        // A new barcode for a variant. It is built from the variant's id, so two variants never
        // get the same one; "attempt" gives the next candidate when a hand-typed barcode already
        // uses it.
        //   EAN-13 : 2 + attempt (2 digits) + id (9 digits) + check digit. 20-29 is the GS1
        //            range kept for a shop's own use, so it never clashes with a maker's barcode.
        //   UPC-A  : 4 + attempt (1 digit) + id (9 digits) + check digit. 4 is the in-store range.
        //   Code128: prefix + id (8 digits).
        public static string Build(string format, string prefix, int variantId, int attempt)
        {
            switch (format)
            {
                case BarcodeFormats.Ean13:
                {
                    var body = $"2{attempt % 100:00}{variantId % 1_000_000_000:000000000}";
                    return body + CheckDigit(body);
                }
                case BarcodeFormats.UpcA:
                {
                    var body = $"4{attempt % 10:0}{variantId % 1_000_000_000:000000000}";
                    return body + CheckDigit(body);
                }
                default:
                    return attempt == 0
                        ? $"{prefix}{variantId:00000000}"
                        : $"{prefix}{variantId:00000000}{attempt}";
            }
        }

        // The spellings a scanned code is looked up by, lower-cased. A UPC-A barcode is the same
        // as an EAN-13 with a 0 in front, and scanners differ in which of the two they send.
        public static string[] ScanForms(string code)
        {
            var lowered = code.Trim().ToLower();
            if (lowered.Length == 12 && lowered.All(char.IsAsciiDigit))
                return [lowered, "0" + lowered];
            if (lowered.Length == 13 && lowered[0] == '0' && lowered.All(char.IsAsciiDigit))
                return [lowered, lowered[1..]];
            return [lowered];
        }
    }
}
