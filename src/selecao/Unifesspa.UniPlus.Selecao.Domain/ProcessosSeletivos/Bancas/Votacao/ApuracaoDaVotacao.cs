namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O resultado da contagem de uma votação encerrada.</summary>
/// <param name="Sentido">O sentido apurado.</param>
/// <param name="Favoraveis">Os votos favoráveis que contaram.</param>
/// <param name="Desfavoraveis">Os votos desfavoráveis que contaram.</param>
public sealed record ApuracaoDaVotacao(SentidoDoMotivo Sentido, int Favoraveis, int Desfavoraveis)
{
    internal static ApuracaoDaVotacao De(SentidoApurado apurado, IReadOnlyCollection<SentidoDoMotivo> votos)
    {
        int favoraveis = votos.Count(static voto => voto == SentidoDoMotivo.Favoravel);
        return new(apurado.Sentido, favoraveis, votos.Count - favoraveis);
    }

    public override string ToString() => nameof(ApuracaoDaVotacao);
}
