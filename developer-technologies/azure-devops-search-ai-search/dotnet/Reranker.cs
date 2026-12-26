using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

/// <summary>
/// mmarco-mMiniLMv2 in ONNX Runtime: a cross-encoder that reads the question and a passage together and
/// says from 0 to 1 how well the passage answers. Slower than comparing vectors, so it runs only on the
/// candidates of the hybrid search; it is what the semantic ranker does in Azure AI Search.
/// </summary>
public sealed class Reranker : IDisposable
{
    private const int MaxTokens = 512;

    private readonly InferenceSession _session;
    private readonly XlmRobertaTokenizer _tokenizer;

    public Reranker(string modelsFolder)
    {
        string folder = Path.Combine(modelsFolder, "reranker");
        _session = new InferenceSession(Path.Combine(folder, "model.onnx"));
        _tokenizer = new XlmRobertaTokenizer(Path.Combine(folder, "sentencepiece.bpe.model"));
    }

    public float Score(string question, string passage)
    {
        int[] ids = _tokenizer.EncodePair(question, passage, MaxTokens);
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
        float logit = output[0].AsTensor<float>()[0, 0];
        return 1 / (1 + MathF.Exp(-logit));
    }

    public void Dispose() => _session.Dispose();
}
