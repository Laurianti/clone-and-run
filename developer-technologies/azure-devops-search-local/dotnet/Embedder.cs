using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

/// <summary>
/// multilingual-e5-small in ONNX Runtime, inside the process: a text in, a vector of 384 numbers out.
/// The model wants a prefix that says what the text is: "query: " for questions, "passage: " for the
/// pieces of the index. Mean pooling over the tokens, then the vector is normalized to length one.
/// </summary>
public sealed class Embedder : IDisposable
{
    public const string ModelName = "multilingual-e5-small";
    public const int Dimensions = 384;
    private const int MaxTokens = 512;

    private readonly InferenceSession _session;
    private readonly XlmRobertaTokenizer _tokenizer;

    public Embedder(string modelsFolder)
    {
        string folder = Path.Combine(modelsFolder, "embedding");
        _session = new InferenceSession(Path.Combine(folder, "model.onnx"));
        _tokenizer = new XlmRobertaTokenizer(Path.Combine(folder, "sentencepiece.bpe.model"));
    }

    public float[] EmbedQuery(string text) => Embed("query: " + text);

    public float[] EmbedPassage(string text) => Embed("passage: " + text);

    private float[] Embed(string text)
    {
        int[] ids = _tokenizer.Encode(text, MaxTokens);
        DenseTensor<long> inputIds = new([1, ids.Length]);
        DenseTensor<long> mask = new([1, ids.Length]);
        for (int i = 0; i < ids.Length; i++)
        {
            inputIds[0, i] = ids[i];
            mask[0, i] = 1;
        }

        List<NamedOnnxValue> inputs =
        [
            NamedOnnxValue.CreateFromTensor("input_ids", inputIds),
            NamedOnnxValue.CreateFromTensor("attention_mask", mask),
        ];
        if (_session.InputMetadata.ContainsKey("token_type_ids"))
        {
            // some exports keep the segment ids of BERT: one segment, all zeros
            inputs.Add(NamedOnnxValue.CreateFromTensor("token_type_ids", new DenseTensor<long>([1, ids.Length])));
        }

        using IDisposableReadOnlyCollection<DisposableNamedOnnxValue> output = _session.Run(inputs);
        Tensor<float> hidden = output[0].AsTensor<float>();   // [1, tokens, 384]
        float[] vector = new float[Dimensions];
        for (int t = 0; t < ids.Length; t++)
        {
            for (int d = 0; d < Dimensions; d++)
            {
                vector[d] += hidden[0, t, d];
            }
        }

        float norm = MathF.Sqrt(vector.Sum(v => v * v));
        for (int d = 0; d < Dimensions; d++)
        {
            vector[d] /= norm;
        }

        return vector;
    }

    public void Dispose() => _session.Dispose();
}
