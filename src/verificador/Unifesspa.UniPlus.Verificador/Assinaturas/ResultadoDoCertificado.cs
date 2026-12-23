namespace Unifesspa.UniPlus.Verificador.Assinaturas;

/// <summary>O certificado aceito, ou todas as recusas a ele, na ordem das conferências.</summary>
public sealed record ResultadoDoCertificado
{
    private ResultadoDoCertificado(IReadOnlyList<RecusaDoCertificado> recusas, string? tipoDaExcecao)
    {
        Recusas = recusas;
        TipoDaExcecao = tipoDaExcecao;
    }

    public static ResultadoDoCertificado Aceito { get; } = new([], tipoDaExcecao: null);

    public bool FoiAceito => Recusas.Count == 0;

    public IReadOnlyList<RecusaDoCertificado> Recusas { get; }

    /// <summary>
    /// Só o nome do tipo da exceção que impediu montar o caminho do certificado, para o registro; nunca a mensagem. Nulo em
    /// qualquer outra recusa e no certificado aceito.
    /// </summary>
    public string? TipoDaExcecao { get; }

    /// <exception cref="ArgumentException">Quando não há recusa.</exception>
    public static ResultadoDoCertificado Recusado(
        IReadOnlyCollection<RecusaDoCertificado> recusas, string? tipoDaExcecao = null)
    {
        ArgumentNullException.ThrowIfNull(recusas);
        if (recusas.Count == 0)
        {
            throw new ArgumentException("O certificado recusado tem ao menos uma recusa.", nameof(recusas));
        }

        return new ResultadoDoCertificado([.. recusas], tipoDaExcecao);
    }
}
