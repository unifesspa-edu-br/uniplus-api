namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using BancaResolvida = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;

/// <summary>
/// As bancas da configuração publicada com o lugar (fase ou etapa), o tipo e as modalidades que cada uma atende, achadas
/// pelo identificador da banca.
/// </summary>
internal static class BancasResolvidasDaConfiguracao
{
    internal static IReadOnlyDictionary<Guid, BancaResolvida> Das(ConfiguracaoPublicada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        IReadOnlyList<FaseCronograma> fases = configuracao.Cronograma.CronogramaFases;
        return DasFases(fases, configuracao.Cronograma.ConferenciasDasBancas)
            .Concat(DasEtapas(fases, configuracao.Avaliacao))
            .DistinctBy(banca => banca.BancaId)
            .ToDictionary(banca => banca.BancaId);
    }

    private static IEnumerable<BancaResolvida> DasFases(IReadOnlyList<FaseCronograma> fases, ConferenciasDasBancasPorChave conferencias) =>
        fases.SelectMany(fase => fase.BancasRequeridas.Select(banca =>
            new BancaResolvida(banca.Id, fase.Id, null, banca.Tipo.Codigo, FiltroDa(conferencias, banca.Chave))));

    private static IEnumerable<BancaResolvida> DasEtapas(IReadOnlyList<FaseCronograma> fases, AvaliacaoDeclarada avaliacao) =>
        avaliacao.Etapas.SelectMany(etapa => fases.Where(fase => string.Equals(fase.Codigo, etapa.FaseCodigo, StringComparison.Ordinal))
            .SelectMany(fase => etapa.Bancas.Select(banca =>
                new BancaResolvida(banca.Id, fase.Id, etapa.Id, banca.Tipo.Codigo, FiltroDa(avaliacao.ConferenciasDasBancas, banca.Chave)))));

    private static FiltroDeModalidades FiltroDa(ConferenciasDasBancasPorChave conferencias, ChaveLocal chave) =>
        conferencias.Buscar(chave)?.Filtro ?? FiltroDeModalidades.Ausente;
}
