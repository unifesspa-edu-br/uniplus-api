namespace Unifesspa.UniPlus.Verificador.Assinaturas;

using System.Diagnostics.CodeAnalysis;

/// <summary>A assinatura íntegra, ou todos os defeitos encontrados nela, na ordem das conferências.</summary>
public sealed record ResultadoDaAssinaturaDigital
{
    private ResultadoDaAssinaturaDigital(
        AssinaturaDigital? assinatura, IReadOnlyList<DefeitoDaAssinatura> defeitos, string? tipoDaExcecao)
    {
        Assinatura = assinatura;
        Defeitos = defeitos;
        TipoDaExcecao = tipoDaExcecao;
    }

    [MemberNotNullWhen(true, nameof(Assinatura))]
    public bool EstaIntegra => Assinatura is not null;

    public AssinaturaDigital? Assinatura { get; }

    public IReadOnlyList<DefeitoDaAssinatura> Defeitos { get; }

    /// <summary>
    /// Só o nome do tipo da exceção que interrompeu uma conferência, para o registro; nunca a mensagem, que pode trazer
    /// dado do certificado. Nulo quando nenhuma conferência foi interrompida.
    /// </summary>
    public string? TipoDaExcecao { get; }

    public static ResultadoDaAssinaturaDigital Integra(AssinaturaDigital assinatura)
    {
        ArgumentNullException.ThrowIfNull(assinatura);

        return new ResultadoDaAssinaturaDigital(assinatura, [], tipoDaExcecao: null);
    }

    /// <exception cref="ArgumentException">Quando não há defeito.</exception>
    public static ResultadoDaAssinaturaDigital NaoIntegra(
        IReadOnlyCollection<DefeitoDaAssinatura> defeitos, string? tipoDaExcecao = null)
    {
        ArgumentNullException.ThrowIfNull(defeitos);
        if (defeitos.Count == 0)
        {
            throw new ArgumentException("A assinatura que não é íntegra tem ao menos um defeito.", nameof(defeitos));
        }

        return new ResultadoDaAssinaturaDigital(assinatura: null, [.. defeitos], tipoDaExcecao);
    }
}
