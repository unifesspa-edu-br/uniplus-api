namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record BancaDaConsultaDoInepResolvida(Guid BancaId, Guid FaseId, Guid? EtapaId);

internal static class ResolvedorDaBancaDaConsultaDoInep
{
    internal static BancaDaConsultaDoInepResolvida? Resolver(ConfiguracaoPublicada configuracao, Guid etapaDaNotaId)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        EtapaProcesso? etapa = configuracao.Avaliacao.Etapas.FirstOrDefault(etapa => etapa.Id == etapaDaNotaId);
        FaseCronograma? fase = configuracao.Cronograma.CronogramaFases.FirstOrDefault(fase =>
            string.Equals(fase.Codigo, etapa?.FaseCodigo, StringComparison.Ordinal));
        if (etapa is null || fase is null || !etapa.Declaracao().NotaVemDoEnem) return null;
        BancaDaConsultaDoInep.ResultadoDaBanca resultado = BancaDaConsultaDoInep.Resolver(etapa.Declaracao(), fase.Declaracao());
        if (resultado is not { Situacao: BancaDaConsultaDoInep.SituacaoDaBanca.Resolvida, Chave: { } chave }) return null;
        Guid id = resultado.NaEtapa ? etapa.Bancas.First(banca => banca.Chave == chave).Id
            : fase.BancasRequeridas.First(banca => banca.Chave == chave).Id;
        return BancasResolvidasDaConfiguracao.Das(configuracao).GetValueOrDefault(id) is { } banca
            ? new(banca.BancaId, banca.FaseId, banca.EtapaId) : null;
    }

    internal static IReadOnlyList<BancaDaConsultaDoInepResolvida> DasFasesQueConsultamOInep(ConfiguracaoPublicada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        return [.. configuracao.Avaliacao.Etapas.Select(etapa => Resolver(configuracao, etapa.Id))
            .OfType<BancaDaConsultaDoInepResolvida>().DistinctBy(static banca => banca.BancaId)];
    }
}
