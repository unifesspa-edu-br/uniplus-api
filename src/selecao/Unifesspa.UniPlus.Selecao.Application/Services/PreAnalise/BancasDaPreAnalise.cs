namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As bancas de pré-análise que a etapa de uma banca usa.</summary>
internal static class BancasDaPreAnalise
{
    /// <summary>As pré-análises cujos pedidos e pareceres a banca lê: a dela própria, ou a que o edital liga à etapa dela.</summary>
    internal static HashSet<Guid> QueABancaLe(ConfiguracaoPublicada versao, Guid bancaId) =>
        [bancaId, .. Da(versao, bancaId).Select(static banca => banca.Id)];

    // A etapa da análise aponta, pela chave, a etapa em que a pré-análise é feita.
    internal static BancaDaEtapa[] Da(ConfiguracaoPublicada versao, Guid bancaId)
    {
        if (BancaQueAnalisaCadastros.QueLe(versao, bancaId) is not { } banca ||
            versao.Avaliacao.Etapas.Single(etapa => etapa.Id == banca.EtapaProcessoId).EtapaDePreAnaliseChave is not { } chave)
        {
            return [];
        }

        return [.. versao.Avaliacao.Etapas.Where(etapa => string.Equals(etapa.Chave.Valor, chave, StringComparison.Ordinal))
            .SelectMany(static etapa => etapa.Bancas)
            .Where(static outra => outra.Tipo.Papel == PapelDaBanca.ConfereEPedeReenvio)];
    }
}
