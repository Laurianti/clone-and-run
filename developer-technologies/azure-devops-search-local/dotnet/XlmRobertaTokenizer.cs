using Microsoft.ML.Tokenizers;

/// <summary>
/// The tokenizer of the XLM-RoBERTa family, used by both models: a SentencePiece model plus the
/// four special tokens of the Hugging Face vocabulary. Every SentencePiece id is shifted by one,
/// because the Hugging Face vocabulary puts &lt;s&gt;, &lt;pad&gt;, &lt;/s&gt; and &lt;unk&gt; first.
/// </summary>
public sealed class XlmRobertaTokenizer
{
    public const int BeginningOfSentence = 0;
    public const int Padding = 1;
    public const int EndOfSentence = 2;
    private const int Shift = 1;

    private readonly SentencePieceTokenizer _model;

    public XlmRobertaTokenizer(string modelFile)
    {
        using FileStream stream = File.OpenRead(modelFile);
        _model = SentencePieceTokenizer.Create(stream, addBeginningOfSentence: false, addEndOfSentence: false);
    }

    /// <summary>Ids of one text: &lt;s&gt; text &lt;/s&gt;, cut to <paramref name="maxTokens"/>.</summary>
    public int[] Encode(string text, int maxTokens)
    {
        List<int> ids = Pieces(text, maxTokens - 2);
        return [BeginningOfSentence, .. ids, EndOfSentence];
    }

    /// <summary>Ids of a pair, as the cross-encoder expects: &lt;s&gt; first &lt;/s&gt;&lt;/s&gt; second &lt;/s&gt;; the second text is the one cut.</summary>
    public int[] EncodePair(string first, string second, int maxTokens)
    {
        List<int> a = Pieces(first, maxTokens / 2);
        List<int> b = Pieces(second, maxTokens - a.Count - 4);
        return [BeginningOfSentence, .. a, EndOfSentence, EndOfSentence, .. b, EndOfSentence];
    }

    private List<int> Pieces(string text, int max)
    {
        IReadOnlyList<int> raw = _model.EncodeToIds(text);
        return raw.Take(Math.Max(max, 0)).Select(id => id + Shift).ToList();
    }
}
