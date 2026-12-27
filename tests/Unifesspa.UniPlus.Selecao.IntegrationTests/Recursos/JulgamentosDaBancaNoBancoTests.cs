namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>Os julgamentos da banca: aqueles do processo cujo último encaminhamento é dela, decididos ou não.</summary>
[Trait("Category", "Integration")]
public sealed class JulgamentosDaBancaNoBancoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "Entram o pendente e o decidido da banca, e não entram o que aguarda banca, o de outra banca e o de outro processo")]
    public async Task SoOsDaBancaNoProcesso()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await using CenarioDeDesignacaoParaAutorizacao outro = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid banca = cenario.Banca.BancaId;
        JulgamentoDeRecurso pendente = await RecursoEncaminhadoNoBanco.GravarAsync(cenario, banca);
        JulgamentoDeRecurso decidido = await RecursoEncaminhadoNoBanco.GravarAsync(cenario, banca);
        await RecursoEncaminhadoNoBanco.DecidirAsync(cenario.Contexto, decidido);
        await RecursoEncaminhadoNoBanco.GravarAsync(cenario);
        await RecursoEncaminhadoNoBanco.GravarAsync(cenario, (await cenario.BancaDaEtapaAsync()).BancaId);
        await RecursoEncaminhadoNoBanco.GravarAsync(outro, outro.Banca.BancaId);

        PaginaDeJulgamentos pagina = await ListarAsync(cenario.ProcessoId, banca);

        pagina.Itens.Select(static julgamento => julgamento.Id).Should().Equal(pendente.Id, decidido.Id);
        pagina.Itens.Select(static julgamento => julgamento.Decisao is not null).Should().Equal(false, true);
    }

    [Fact(DisplayName = "O recurso encaminhado de novo sai da banca anterior e entra na nova, com os dois encaminhamentos")]
    public async Task EncaminhadoDeNovo_SoNaUltimaBanca()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid anterior = cenario.Banca.BancaId;
        Guid ultima = (await cenario.BancaDaEtapaAsync()).BancaId;
        JulgamentoDeRecurso julgamento = await RecursoEncaminhadoNoBanco.GravarAsync(cenario, anterior, ultima);

        (await ListarAsync(cenario.ProcessoId, anterior)).Itens.Should().BeEmpty();
        JulgamentoDeRecurso lido = (await ListarAsync(cenario.ProcessoId, ultima)).Itens.Should().ContainSingle().Subject;
        lido.Id.Should().Be(julgamento.Id);
        (lido.EncaminhamentoAtual?.BancaId).Should().Be(ultima);
        lido.Encaminhamentos.Should().HaveCount(2);
    }

    [Fact(DisplayName = "A lista se percorre por cursor nos dois sentidos, na ordem do identificador")]
    public async Task Paginacao_NosDoisSentidos()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid banca = cenario.Banca.BancaId;
        JulgamentoDeRecurso[] gravados = await GravarNaOrdemDaListaAsync(cenario, banca, 3);
        (JulgamentoDeRecurso primeiro, JulgamentoDeRecurso segundo, JulgamentoDeRecurso terceiro) = (gravados[0], gravados[1], gravados[2]);

        PaginaDeJulgamentos inicio = await ListarAsync(cenario.ProcessoId, banca, limite: 2);
        PaginaDeJulgamentos fim = await ListarAsync(cenario.ProcessoId, banca, limite: 2, continuacao: inicio.Proximo);
        PaginaDeJulgamentos volta = await ListarAsync(cenario.ProcessoId, banca, limite: 2, continuacao: fim.Anterior, direcao: PaginationDirection.Prev);

        inicio.Itens.Select(static julgamento => julgamento.Id).Should().Equal(primeiro.Id, segundo.Id);
        fim.Itens.Select(static julgamento => julgamento.Id).Should().Equal(terceiro.Id);
        fim.Proximo.Should().BeNull();
        volta.Itens.Select(static julgamento => julgamento.Id).Should().Equal(primeiro.Id, segundo.Id);
    }

    [Fact(DisplayName = "A decisão entre páginas não retira o julgamento da lista de prontos")]
    public async Task DecisaoEntrePaginas_ContinuaProntoNoInstanteDaLista()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid banca = cenario.Banca.BancaId;
        JulgamentoDeRecurso segundo = (await GravarNaOrdemDaListaAsync(cenario, banca, 2))[1];
        PaginaDeJulgamentos primeira = await ListarAsync(cenario.ProcessoId, banca, limite: 1, situacao: SituacaoDoJulgamento.ProntoParaJulgar);
        await RecursoEncaminhadoNoBanco.DecidirAsync(cenario.Contexto, segundo);

        PaginaDeJulgamentos seguinte = await ListarAsync(cenario.ProcessoId, banca, limite: 1,
            continuacao: primeira.Proximo, situacao: SituacaoDoJulgamento.ProntoParaJulgar);

        seguinte.Itens.Should().ContainSingle().Which.Id.Should().Be(segundo.Id);
    }

    [Fact(DisplayName = "A decisão entre páginas não acrescenta o julgamento à lista de decididos")]
    public async Task DecisaoEntrePaginas_NaoApareceComoDecidido()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid banca = cenario.Banca.BancaId;
        JulgamentoDeRecurso[] gravados = await GravarNaOrdemDaListaAsync(cenario, banca, 3);
        (JulgamentoDeRecurso primeiro, JulgamentoDeRecurso segundo, JulgamentoDeRecurso terceiro) = (gravados[0], gravados[1], gravados[2]);
        await RecursoEncaminhadoNoBanco.DecidirAsync(cenario.Contexto, primeiro);
        await RecursoEncaminhadoNoBanco.DecidirAsync(cenario.Contexto, segundo);
        PaginaDeJulgamentos pagina = await ListarAsync(cenario.ProcessoId, banca, limite: 1, situacao: SituacaoDoJulgamento.Decidido);
        await RecursoEncaminhadoNoBanco.DecidirAsync(cenario.Contexto, terceiro);

        PaginaDeJulgamentos seguinte = await ListarAsync(cenario.ProcessoId, banca, limite: 1, continuacao: pagina.Proximo, situacao: SituacaoDoJulgamento.Decidido);
        seguinte.Itens.Should().ContainSingle().Which.Id.Should().Be(segundo.Id);
        seguinte.Proximo.Should().BeNull();
    }

    // A lista ordena pelo identificador, que não segue a ordem de criação quando dois nascem no mesmo milissegundo.
    private static async Task<JulgamentoDeRecurso[]> GravarNaOrdemDaListaAsync(CenarioDeDesignacaoParaAutorizacao cenario, Guid banca, int quantos)
    {
        List<JulgamentoDeRecurso> gravados = [];
        for (int i = 0; i < quantos; i++)
        {
            gravados.Add(await RecursoEncaminhadoNoBanco.GravarAsync(cenario, banca));
        }

        return [.. gravados.OrderBy(static julgamento => julgamento.Id)];
    }

    /// <summary>Lê em um contexto próprio e exige que nada seja decifrado nem fique rastreado.</summary>
    private async Task<PaginaDeJulgamentos> ListarAsync(Guid processoId, Guid bancaId, int limite = 10, (string SortKey, Guid Id)? continuacao = null,
        PaginationDirection direcao = PaginationDirection.Next, SituacaoDoJulgamento? situacao = null)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        PaginaDeJulgamentos pagina = await new JulgamentosDeRecursoRepository(contexto, cifra, Substitute.For<IUniPlusBlindIndexService>())
            .ListarDaBancaAsync(processoId, bancaId, new(situacao, DateTimeOffset.UtcNow),
                new(continuacao?.SortKey, continuacao?.Id, limite, direcao, IncluirTotal: false));

        cifra.ReceivedCalls().Should().BeEmpty();
        contexto.ChangeTracker.Entries().Should().BeEmpty();
        return pagina;
    }
}
