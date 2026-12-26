using TorchSharp;
using TorchSharp.Modules;
using static TorchSharp.torch;
using static TorchSharp.torch.nn;

// A small transformer with the structure of language models: for each position it predicts the next character.
sealed class DateModel : Module<Tensor, Tensor>
{
    readonly Embedding chars, positions;
    readonly ModuleList<Block> blocks;
    readonly LayerNorm norm;
    readonly Linear head;

    public DateModel(int dim = 64, int heads = 4, int layers = 2) : base(nameof(DateModel))
    {
        chars = Embedding(Tokens.Count, dim);         // a vector for each character
        positions = Embedding(Tokens.Length, dim);    // a vector for each position
        blocks = ModuleList(Enumerable.Range(0, layers).Select(_ => new Block(dim, heads)).ToArray());
        norm = LayerNorm(dim);
        head = Linear(dim, Tokens.Count);             // a score for each possible next character
        RegisterComponents();
    }

    public override Tensor forward(Tensor x)
    {
        Tensor h = chars.call(x) + positions.call(arange(x.shape[1]));
        foreach (Block block in blocks) h = block.call(h);
        return head.call(norm.call(h));
    }
}

sealed class Block : Module<Tensor, Tensor>
{
    readonly LayerNorm norm1, norm2;
    readonly Linear qkv, proj, up, down;
    readonly int heads;

    public Block(int dim, int heads) : base(nameof(Block))
    {
        this.heads = heads;
        norm1 = LayerNorm(dim);
        qkv = Linear(dim, 3 * dim);
        proj = Linear(dim, dim);
        norm2 = LayerNorm(dim);
        up = Linear(dim, 4 * dim);
        down = Linear(4 * dim, dim);
        RegisterComponents();
    }

    public override Tensor forward(Tensor x)
    {
        long b = x.shape[0], t = x.shape[1], c = x.shape[2];
        // Attention: each position reads the previous ones (causal), split into independent heads.
        Tensor[] qkvs = qkv.call(norm1.call(x)).view(b, t, 3, heads, c / heads).permute(2, 0, 3, 1, 4).unbind(0);
        Tensor y = functional.scaled_dot_product_attention(qkvs[0], qkvs[1], qkvs[2], is_casual: true);
        x = x + proj.call(y.transpose(1, 2).reshape(b, t, c));
        // Then each position on its own, through a layer four times wider.
        return x + down.call(functional.gelu(up.call(norm2.call(x))));
    }
}
