namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>
/// Cada lista com ordem de negócio volta do banco inteira e na ordem em que a entidade dona a devolve: a navegação é lida pelo
/// campo, e uma lida pela propriedade voltaria vazia, sem erro.
/// </summary>
public sealed class ListasComOrdemRecarregadasDoBancoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "Um processo gravado e recarregado traz todas as listas com ordem, não vazias e na ordem da entidade dona")]
    public async Task Recarregar_ProcessoComTodasAsListas_ListasCompletasNaOrdemDaEntidadeDona()
    {
        ProcessoSeletivo gravado = await GravarProcessoComTodasAsListasAsync();

        await using UniPlusDbContext db = fixture.CreateDbContext();
        ProcessoSeletivo recarregado = (await ProcessoSeletivoRepositoryDeTeste.Criar(db).ObterComConfiguracaoAsync(gravado.Id, CancellationToken.None))!;

        ConferirListasDoProcesso(recarregado, gravado);
        ConferirListasAninhadas(recarregado, gravado);
    }

    private async Task<ProcessoSeletivo> GravarProcessoComTodasAsListasAsync()
    {
        ProcessoSeletivo origem = ExemploDeProcessoSeletivoProcessoRico.ProcessoRico(1, comRegrasDeComprovacao: true);
        Outbox.Cascading.PreenchimentoFederalDeTeste.DeclararConformeDistribuicao(origem);
        SnapshotCanonico congelado = ExemploDeProcessoSeletivo.Canonicalizador.Canonicalizar(ExemploDeProcessoSeletivoEntrada.Entrada(origem));
        EnvelopeReidratado lido = ApoioDoEnvelopeCodec.Reidratado(ExemploDeProcessoSeletivoEntrada.VersaoDeAbertura(origem, congelado.Bytes));
        ProcessoSeletivo candidato = ProcessoDoGrafoLidoDeTeste.Criar(origem, lido.Configuracao);
        Outbox.Cascading.PreenchimentoFederalDeTeste.DeclararConformeDistribuicao(candidato);
        await using UniPlusDbContext db = fixture.CreateDbContext();
        db.Add(candidato);
        await db.SaveChangesAsync();
        return candidato;
    }

    private static void ConferirListasDoProcesso(ProcessoSeletivo recarregado, ProcessoSeletivo gravado)
    {
        ConferirLista(recarregado.CronogramaFases, gravado.CronogramaFases, static f => f.Id, "CronogramaFases");
        ConferirLista(recarregado.Etapas, gravado.Etapas, static e => e.Id, "Etapas");
        ConferirLista(recarregado.Formularios, gravado.Formularios, static f => f.Id, "Formularios");
        ConferirLista(recarregado.Campos, gravado.Campos, static c => c.Id, "Campos");
        ConferirLista(recarregado.TermosExigidos, gravado.TermosExigidos, static t => t.Id, "TermosExigidos");
        ConferirLista(recarregado.GruposColetados, gravado.GruposColetados, static g => g.Id, "GruposColetados");
        ConferirLista(recarregado.OpcoesDeclaradas, gravado.OpcoesDeclaradas, static o => o.Id, "OpcoesDeclaradas");
        ConferirLista(recarregado.RegrasDeComprovacao, gravado.RegrasDeComprovacao, static r => r.Id, "RegrasDeComprovacao");
        ConferirLista(recarregado.CriteriosDesempate, gravado.CriteriosDesempate, static c => c.Id, "CriteriosDesempate");
    }

    private static void ConferirListasAninhadas(ProcessoSeletivo recarregado, ProcessoSeletivo gravado)
    {
        ConferirPorPai(recarregado.Formularios, gravado.Formularios, static f => f.Id, static f => f.Paginas, static p => p.Id, "Páginas dos formulários");
        ConferirPorPai(recarregado.GruposColetados, gravado.GruposColetados, static g => g.Id, static g => g.Subitens, static c => c.Id, "Subitens dos grupos");
        ConferirPorPai(recarregado.RegrasDeComprovacao, gravado.RegrasDeComprovacao, static r => r.Id, static r => r.Itens, static r => r.Id, "Itens das regras de comprovação");
        ConferirPorPai(recarregado.RegrasDerivacao, gravado.RegrasDerivacao, static c => c.Id, static c => c.Regras, static r => r.Id, "Regras de cálculo");
        ConferirLista(recarregado.Preenchimento!.OrdemDeOcupacao, gravado.Preenchimento!.OrdemDeOcupacao, static p => p.Id, "Ordem de ocupação");
        ConferirLista(recarregado.Preenchimento.Linhas, gravado.Preenchimento.Linhas, static l => l.Id, "Linhas do preenchimento");
        ConferirPorPai(recarregado.Preenchimento.Linhas, gravado.Preenchimento.Linhas,
            static l => l.Id, static l => l.Destinos, static d => d.Id, "Destinos do preenchimento");
    }

    private static void ConferirPorPai<TPai, TFilho>(
        IEnumerable<TPai> recarregados, IEnumerable<TPai> gravados, Func<TPai, Guid> idDoPai, Func<TPai, IReadOnlyList<TFilho>> filhos,
        Func<TFilho, Guid> idDoFilho, string nome)
    {
        gravados.Any(pai => filhos(pai).Count > 0).Should().BeTrue($"a pré-condição do teste é que o processo grave a lista {nome}");
        foreach (TPai gravado in gravados)
        {
            TPai recarregado = recarregados.Single(pai => idDoPai(pai) == idDoPai(gravado));
            filhos(recarregado).Select(idDoFilho).Should().Equal(filhos(gravado).Select(idDoFilho), $"a lista {nome} do pai {idDoPai(gravado)} tem de voltar na ordem da entidade dona");
        }
    }

    private static void ConferirLista<T>(IReadOnlyList<T> recarregada, IReadOnlyList<T> gravada, Func<T, Guid> identidade, string nome)
    {
        gravada.Should().NotBeEmpty($"a pré-condição do teste é que o processo grave a lista {nome}");

        recarregada.Select(identidade).Should().Equal(gravada.Select(identidade), $"a lista {nome} tem de voltar na ordem da entidade dona");
    }
}
