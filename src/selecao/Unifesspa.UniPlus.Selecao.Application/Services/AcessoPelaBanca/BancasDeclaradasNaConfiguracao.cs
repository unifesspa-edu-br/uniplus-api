namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As bancas que a configuração publicada declara, nas fases e nas etapas.</summary>
internal static class BancasDeclaradasNaConfiguracao
{
    internal static IEnumerable<BancaDeclarada> Das(ConfiguracaoPublicada configuracao) =>
        configuracao.Cronograma.CronogramaFases.SelectMany(static fase => fase.Declaracao().Bancas.Declaradas)
            .Concat(configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Declaracao().Bancas.Declaradas));
}
