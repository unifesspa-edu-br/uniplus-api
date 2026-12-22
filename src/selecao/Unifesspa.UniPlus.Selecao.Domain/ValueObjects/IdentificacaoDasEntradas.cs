namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que um cálculo da classificação leu: a versão publicada, a etapa que dá a nota e o resumo dos dados das inscrições.</summary>
public sealed record IdentificacaoDasEntradas
{
    private const int DigitosDoSha256 = 64;

    /// <param name="versaoConfiguracaoId">A versão publicada do processo.</param>
    /// <param name="etapaId">A etapa do ENEM nessa versão.</param>
    /// <param name="resumo">O SHA-256 das entradas, com 64 dígitos hexadecimais em minúsculas.</param>
    /// <exception cref="ArgumentException">Falta um identificador ou o resumo não é um SHA-256 em hexadecimal minúsculo.</exception>
    public IdentificacaoDasEntradas(Guid versaoConfiguracaoId, Guid etapaId, string resumo)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(versaoConfiguracaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(etapaId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(resumo);
        if (resumo.Length != DigitosDoSha256 || !resumo.All(char.IsAsciiHexDigitLower))
            throw new ArgumentException("O resumo das entradas deve ser um SHA-256 em hexadecimal minúsculo.", nameof(resumo));
        (VersaoConfiguracaoId, EtapaId, Resumo) = (versaoConfiguracaoId, etapaId, resumo);
    }

    public Guid VersaoConfiguracaoId { get; }
    public Guid EtapaId { get; }
    public string Resumo { get; }
}
