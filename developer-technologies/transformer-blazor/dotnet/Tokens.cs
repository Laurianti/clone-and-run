// Characters become numbers. The model receives 29 of them: the date aligned to the right in the first
// 28 positions, with zeros before it, then the separator. After that it writes the answer.
static class Tokens
{
    public const int Pad = 0, Separator = 1, Input = 28;
    const string Chars = " ,./-°0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZì";

    public static bool Known(char c) => Chars.Contains(c);

    public static long Of(char c) => Chars.IndexOf(c) + 3;

    public static char Char(long token) => Chars[(int)token - 3];

    public static List<long> Prompt(string input) =>
        [.. Enumerable.Repeat((long)Pad, Input - input.Length), .. input.Select(Of), Separator];
}
