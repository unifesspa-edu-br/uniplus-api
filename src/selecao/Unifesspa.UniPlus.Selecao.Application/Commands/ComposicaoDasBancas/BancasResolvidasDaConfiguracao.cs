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
internal sealed class BancasResolvidasDaConfiguracao
{
    private readonly Dictionary<Guid, BancaResolvida> _bancas;

    private BancasResolvidasDaConfiguracao(Dictionary<Guid, BancaResolvida> bancas) => _bancas = bancas;

    internal static BancasResolvidasDaConfiguracao Das(ConfiguracaoPublicada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        IReadOnlyList<FaseCronograma> fases = configuracao.Cronograma.CronogramaFases;
        return new(DasFases(fases, configuracao.Cronograma.ConferenciasDasBancas)
            .Concat(DasEtapas(fases, configuracao.Avaliacao))
            .DistinctBy(banca => banca.BancaId)
            .ToDictionary(banca => banca.BancaId));
    }

    /// <summary>A banca e as regras dela, ou nulo quando a configuração não tem a banca.</summary>
    internal BancaResolvida? Buscar(Guid bancaId) => _bancas.GetValueOrDefault(bancaId);

    /// <summary>A banca, quando a configuração declara quem a compõe.</summary>
    internal BancaResolvida? ComComposicaoDeclarada(Guid bancaId) =>
        Buscar(bancaId) is { Composicao: not null } banca ? banca : null;

    /// <summary>A banca, quando ela está na fase e na etapa dadas; a banca da fase não tem etapa.</summary>
    internal BancaResolvida? NoLugar(Guid bancaId, Guid faseId, Guid? etapaId) =>
        Buscar(bancaId) is { } banca && banca.FaseId == faseId && banca.EtapaId == etapaId ? banca : null;

    /// <summary>As outras bancas que fazem a mesma análise que a informada; vazio quando a configuração não tem a banca.</summary>
    internal IReadOnlyList<Guid> ParalelasA(Guid bancaId) => Buscar(bancaId) is { } banca
        ? [.. _bancas.Values.Where(outra => AtuacaoEmBancaParalela.EhParalela(banca, outra)).Select(static outra => outra.BancaId)]
        : [];

    /// <summary>A atuação lida com a banca resolvida, ou nulo quando a banca dela não é da configuração.</summary>
    internal Atuacao? AtuacaoNaBanca(AtuacaoDaPessoaEmBanca lida)
    {
        ArgumentNullException.ThrowIfNull(lida);

        return Buscar(lida.BancaId) is { } banca ? new(banca, lida.Inicio, lida.Fim) : null;
    }

    private static IEnumerable<BancaResolvida> DasFases(IReadOnlyList<FaseCronograma> fases, ConferenciasDasBancasPorChave conferencias) =>
        fases.SelectMany(fase => fase.BancasRequeridas.Select(banca =>
            new BancaResolvida(banca.Id, fase.Id, null, banca.Tipo.Codigo, conferencias.FiltroDaBanca(banca.Chave),
                ComposicaoDeclarada.De(banca.Tipo.Papel, banca.RegraDeDeliberacao))
            { Chave = banca.Chave, Categorias = banca.ChaveDosCandidatosAtendidos() }));

    private static IEnumerable<BancaResolvida> DasEtapas(IReadOnlyList<FaseCronograma> fases, AvaliacaoDeclarada avaliacao) =>
        avaliacao.Etapas.SelectMany(etapa => fases.Where(fase => string.Equals(fase.Codigo, etapa.FaseCodigo, StringComparison.Ordinal))
            .SelectMany(fase => etapa.Bancas.Select(banca =>
                new BancaResolvida(banca.Id, fase.Id, etapa.Id, banca.Tipo.Codigo, avaliacao.ConferenciasDasBancas.FiltroDaBanca(banca.Chave),
                    ComposicaoDeclarada.De(banca.Tipo.Papel, banca.RegraDeDeliberacao))
                { Chave = banca.Chave })));
}
