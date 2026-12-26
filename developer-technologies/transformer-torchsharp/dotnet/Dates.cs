using System.Globalization;

// Dates written in free form, each with the same date as yyyy-MM-dd.
static class Dates
{
    public static readonly DateOnly First = new(1950, 1, 1);
    public const int Count = 36525; // from 1 January 1950 to 31 December 2049

    static readonly string[] ItMonths = ["gennaio", "febbraio", "marzo", "aprile", "maggio", "giugno",
        "luglio", "agosto", "settembre", "ottobre", "novembre", "dicembre"];
    static readonly string[] EnMonths = ["January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December"];
    static readonly string[] ItDays = ["domenica", "lunedì", "martedì", "mercoledì", "giovedì", "venerdì", "sabato"];
    static readonly string[] EnDays = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];

    public static DateOnly Day(int index) => First.AddDays(index);

    public static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // One of 13 forms, chosen at random. With two digits, 50-99 is 1950-1999 and 00-49 is 2000-2049.
    public static string Write(DateOnly d, Random r)
    {
        string dd = r.Next(2) == 0 ? $"{d.Day}" : $"{d.Day:00}";
        string mm = r.Next(2) == 0 ? $"{d.Month}" : $"{d.Month:00}";
        string it = ItMonths[d.Month - 1], en = EnMonths[d.Month - 1];
        if (r.Next(3) == 0) it = char.ToUpperInvariant(it[0]) + it[1..];
        string itDay = d.Day == 1 && r.Next(2) == 0 ? "1°" : $"{d.Day}";
        return r.Next(13) switch
        {
            0 => $"{dd}/{mm}/{d.Year}",
            1 => $"{dd}/{mm}/{d.Year % 100:00}",
            2 => $"{dd}-{mm}-{d.Year}",
            3 => $"{dd}.{mm}.{d.Year}",
            4 => $"{itDay} {it} {d.Year}",
            5 => $"{itDay} {it[..3]} {d.Year}",
            6 => $"{itDay} {it[..3]}. {d.Year}",
            7 => $"{ItDays[(int)d.DayOfWeek]} {itDay} {it} {d.Year}",
            8 => $"{d.Day} {en} {d.Year}",
            9 => $"{en} {d.Day}, {d.Year}",
            10 => $"{en[..3]} {d.Day}, {d.Year}",
            11 => $"{EnDays[(int)d.DayOfWeek]}, {d.Day} {en} {d.Year}",
            _ => Iso(d),
        };
    }
}

// Characters become numbers. A sequence has the date aligned to the right in the first 28 positions,
// with zeros before it, then the separator, the 10 characters of the answer and the end: 40 positions.
static class Tokens
{
    public const int Pad = 0, Separator = 1, End = 2, Input = 28, Length = 40;
    const string Chars = " ,./-°0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZì";

    public static int Count => Chars.Length + 3;

    public static bool Known(char c) => Chars.Contains(c);

    public static long Of(char c) => Chars.IndexOf(c) is int i and >= 0
        ? i + 3 : throw new ArgumentException($"Character not in the vocabulary: '{c}'");

    public static char Char(long token) => Chars[(int)token - 3];

    // What the model receives: the date aligned to the right, then the separator.
    public static List<long> Prompt(string input) =>
        [.. Enumerable.Repeat((long)Pad, Input - input.Length), .. input.Select(Of), Separator];

    public static long[] Encode(string input, string answer) => [.. Prompt(input), .. answer.Select(Of), End];
}
