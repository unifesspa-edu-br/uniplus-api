namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record DocumentoDoArquivo
{
    private DocumentoDoArquivo(Guid? apresentacaoId, Guid? apresentacaoDaCorrecaoId)
    {
        ApresentacaoId = apresentacaoId;
        ApresentacaoDaCorrecaoId = apresentacaoDaCorrecaoId;
    }

    public Guid? ApresentacaoId { get; }
    public Guid? ApresentacaoDaCorrecaoId { get; }

    public static DocumentoDoArquivo DoPreenchimento(Guid apresentacaoId) => new(apresentacaoId, null);
    public static DocumentoDoArquivo DaCorrecaoPendente(Guid apresentacaoDaCorrecaoId) => new(null, apresentacaoDaCorrecaoId);
}
