namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Atuacao = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.Atuacao;
using BancaResolvida = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;

/// <summary>
/// As bancas da configuração publicada com o lugar (fase ou etapa), o tipo e as modalidades que cada uma atende, achadas
/// pelo identificador da banca, com a composição que cada uma declara.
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
            new BancaResolvida(banca.Id, fase.Id, null, banca.Tipo.Codigo, FiltroDa(conferencias, banca.Chave),
                ComposicaoDeclarada.De(banca.Tipo.Papel, banca.RegraDeDeliberacao))));

    private static IEnumerable<BancaResolvida> DasEtapas(IReadOnlyList<FaseCronograma> fases, AvaliacaoDeclarada avaliacao) =>
        avaliacao.Etapas.SelectMany(etapa => fases.Where(fase => string.Equals(fase.Codigo, etapa.FaseCodigo, StringComparison.Ordinal))
            .SelectMany(fase => etapa.Bancas.Select(banca =>
                new BancaResolvida(banca.Id, fase.Id, etapa.Id, banca.Tipo.Codigo, FiltroDa(avaliacao.ConferenciasDasBancas, banca.Chave),
                    ComposicaoDeclarada.De(banca.Tipo.Papel, banca.RegraDeDeliberacao)))));

    /// <summary>As atuações lidas que são de bancas da configuração publicada, cada uma com a banca resolvida.</summary>
    internal static List<Atuacao> AtuacoesDas(IReadOnlyList<AtuacaoDaPessoaEmBanca> lidas, IReadOnlyDictionary<Guid, BancaResolvida> bancas) =>
        [.. lidas.Where(atuacao => bancas.ContainsKey(atuacao.BancaId))
            .Select(atuacao => new Atuacao(bancas[atuacao.BancaId], atuacao.Inicio, atuacao.Fim))];

    private static FiltroDeModalidades FiltroDa(ConferenciasDasBancasPorChave conferencias, ChaveLocal chave) =>
        conferencias.Buscar(chave)?.Filtro ?? FiltroDeModalidades.Ausente;
}
