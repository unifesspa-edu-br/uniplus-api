namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A banca que consulta o INEP e o lugar dela na configuração publicada: a fase e, quando a banca é de uma etapa, a etapa.</summary>
/// <param name="BancaId">A identidade permanente da banca.</param>
/// <param name="FaseId">A fase em que a banca atua.</param>
/// <param name="EtapaId">A etapa da banca; nula quando a banca é da própria fase.</param>
internal sealed record BancaDaConsultaDoInepResolvida(Guid BancaId, Guid FaseId, Guid? EtapaId);

/// <summary>
/// Resolve, na configuração publicada, a banca que gera o envio ao INEP e importa o retorno. A fase é a que publica o
/// resultado da homologação com a confirmação do INEP da edição, e a banca é a que a regra de
/// <see cref="BancaDaConsultaDoInep"/> aponta, a mesma que a publicação e a retificação conferem. Nenhuma fase, mais de uma
/// fase ou uma banca que a regra não distingue deixam a consulta sem banca: quem decide recusa o ato.
/// </summary>
internal static class ResolvedorDaBancaDaConsultaDoInep
{
    /// <summary>
    /// A banca da consulta ao INEP da edição, para a etapa da nota. A etapa precisa ser da configuração: a nota é lançada nela,
    /// e a banca vem da fase que homologa.
    /// </summary>
    internal static BancaDaConsultaDoInepResolvida? Resolver(ConfiguracaoPublicada configuracao, Guid etapaDaNotaId, string edicaoCodigo)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        if (!configuracao.Avaliacao.Etapas.Any(etapa => etapa.Id == etapaDaNotaId)
            || !int.TryParse(edicaoCodigo, NumberStyles.None, CultureInfo.InvariantCulture, out int edicao))
        {
            return null;
        }

        EtapasDoProcesso etapas = EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas);
        FaseCronograma[] fases = [.. configuracao.Cronograma.CronogramaFases
            .Where(fase => BancaDaConsultaDoInep.ExigeConsultaAoInepNaEdicao(fase.Declaracao(), edicao))];
        return fases.Length == 1 ? DaFase(configuracao, fases[0], etapas) : null;
    }

    /// <summary>
    /// A banca de cada fase que publica o resultado da homologação com a confirmação do INEP, de qualquer edição. A fase cuja
    /// banca a regra não distingue não entra.
    /// </summary>
    internal static IReadOnlyList<BancaDaConsultaDoInepResolvida> DasFasesQueConsultamOInep(ConfiguracaoPublicada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        EtapasDoProcesso etapas = EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas);
        return [.. configuracao.Cronograma.CronogramaFases
            .Where(fase => BancaDaConsultaDoInep.ExigeConsultaAoInep(fase.Declaracao()))
            .Select(fase => DaFase(configuracao, fase, etapas))
            .OfType<BancaDaConsultaDoInepResolvida>()
            .DistinctBy(static banca => banca.BancaId)];
    }

    private static BancaDaConsultaDoInepResolvida? DaFase(ConfiguracaoPublicada configuracao, FaseCronograma fase, EtapasDoProcesso etapas)
    {
        BancaDaConsultaDoInep.ResultadoDaBanca resultado = BancaDaConsultaDoInep.Resolver(fase.Declaracao(), etapas);
        if (resultado is not { Situacao: BancaDaConsultaDoInep.SituacaoDaBanca.Resolvida, Chave: { } chave })
        {
            return null;
        }

        Guid id = BancasDaFaseEDasEtapas(configuracao, fase).FirstOrDefault(banca => banca.Chave == chave).Id;
        return BancasResolvidasDaConfiguracao.Das(configuracao).GetValueOrDefault(id) is { } publicada
            ? new(publicada.BancaId, publicada.FaseId, publicada.EtapaId)
            : null;
    }

    private static IEnumerable<(ChaveLocal Chave, Guid Id)> BancasDaFaseEDasEtapas(ConfiguracaoPublicada configuracao, FaseCronograma fase) =>
        fase.BancasRequeridas.Select(static banca => (banca.Chave, banca.Id))
            .Concat(configuracao.Avaliacao.Etapas
                .Where(etapa => string.Equals(etapa.FaseCodigo, fase.Codigo, StringComparison.Ordinal))
                .SelectMany(static etapa => etapa.Bancas.Select(static banca => (banca.Chave, banca.Id))));
}
