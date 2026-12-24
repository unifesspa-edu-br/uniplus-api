namespace Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using System.Diagnostics;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

/// <summary>O resultado de uma votação que terminou com um sentido apurado.</summary>
/// <param name="Apuracao">O sentido apurado e os votos que contaram.</param>
/// <param name="Forma">Como os votos chegaram ao sentido.</param>
public sealed record ResultadoDaVotacao(ApuracaoDaVotacao Apuracao, FormaDoResultado Forma)
{
    /// <summary>O resultado da contagem que encerra a votação; nulo quando ela não chega a um sentido e se vota de novo.</summary>
    internal static ResultadoDaVotacao? De(ResultadoDaContagem contagem, IReadOnlyCollection<SentidoDoMotivo> votos) => contagem switch
    {
        SentidoApurado apurado => new(ApuracaoDaVotacao.De(apurado, votos), FormaDe(apurado, votos)),
        ExigeNovaVotacao => null,
        _ => throw new UnreachableException($"A contagem não encerra a votação: {contagem.GetType().Name}."),
    };

    public override string ToString() => nameof(ResultadoDaVotacao);

    private static FormaDoResultado FormaDe(SentidoApurado apurado, IReadOnlyCollection<SentidoDoMotivo> votos)
    {
        if (votos.Distinct().Count() == 1) { return FormaDoResultado.Unanimidade; }
        if (apurado.PelaRegraSemUnanimidade) { return FormaDoResultado.RegraSemUnanimidade; }
        return apurado.PorDesempate ? FormaDoResultado.VotoDeDesempate : FormaDoResultado.Maioria;
    }
}

/// <summary>O que o encerramento da votação guarda cifrado.</summary>
/// <param name="VotacaoId">O registro a que o conteúdo pertence.</param>
/// <param name="Resultado">O resultado; nulo quando a votação terminou sem chegar a um sentido.</param>
public sealed record ConteudoDaVotacao(Guid VotacaoId, ResultadoDaVotacao? Resultado)
{
    public override string ToString() => nameof(ConteudoDaVotacao);
}
