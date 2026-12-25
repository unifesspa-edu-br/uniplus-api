namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class BuscaNasConvocacoesDaAnaliseTests
{
    private const string Ppi = "LB_PPI";
    private readonly CenarioDaIndicacao _cenario = new();

    [Theory(DisplayName = "A busca pelo nome ignora acento, maiúscula e ordem das palavras")]
    [InlineData("kevin")]
    [InlineData("  CARVALHO kevin ")]
    [InlineData("andérson carva")]
    public async Task Listar_BuscaPorNome_TrazSoQuemCasa(string busca)
    {
        BancaDaEtapa banca = Analise(TipoDeBanca.AnaliseDocumental);
        ConvocacaoView procurada = Pessoa(PersonasDeTeste.NomeKevinCarvalho);
        Pessoa(PersonasDeTeste.NomeFernandaDrumond);
        _cenario.QueEnviou(Ppi);

        PaginaDeConvocacoesDaAnalise pagina = (await Procurar(banca, busca)).Value!;

        pagina.Itens.Select(static item => item.ConvocacaoId).Should().Equal(procurada.Id);
        pagina.Total.Should().Be(1);
    }

    [Fact(DisplayName = "Na busca por nome o pedido é registrado antes de ler os nomes, e cada inscrição mostrada antes da resposta")]
    public async Task Listar_BuscaPorNome_RegistraAntesDeLer()
    {
        BancaDaEtapa banca = Analise(TipoDeBanca.AnaliseDocumental);
        ConvocacaoView procurada = Pessoa(PersonasDeTeste.NomeKevinCarvalho);
        Pessoa(PersonasDeTeste.NomeFernandaDrumond);

        await Procurar(banca, "kevin");

        Received.InOrder(() =>
        {
            RegistroDoPedido();
            LeituraDeNomes(quantos: 2);
            RegistroDasExibidas(procurada);
            LeituraDeNomes(quantos: 1);
        });
    }

    [Fact(DisplayName = "A busca pelo número não lê o nome de quem a página não mostra")]
    public async Task Listar_BuscaPorNumero_NaoLeNomesDeTodos()
    {
        BancaDaEtapa banca = Analise(TipoDeBanca.AnaliseDocumental);
        ConvocacaoView procurada = _cenario.QueEnviou(Ppi);
        _cenario.QueEnviou(Ppi);

        PaginaDeConvocacoesDaAnalise pagina = (await Procurar(banca, CenarioDaIndicacao.Numero(procurada.InscricaoId))).Value!;

        pagina.Itens.Select(static item => item.ConvocacaoId).Should().Equal(procurada.Id);
        LeituraDeNomes(quantos: 2, vezes: 0);
        RegistroDoPedido(vezes: 0);
    }

    [Fact(DisplayName = "Busca só com espaços não filtra")]
    public async Task Listar_BuscaEmBranco_NaoFiltra()
    {
        BancaDaEtapa banca = Analise(TipoDeBanca.AnaliseDocumental);
        _cenario.QueEnviou(Ppi);
        _cenario.QueEnviou(Ppi);

        (await Procurar(banca, "   ")).Value!.Itens.Should().HaveCount(2);
        RegistroDoPedido(vezes: 0);
    }

    [Fact(DisplayName = "O filtro de deficiência traz só quem informou o tipo, com o pedido registrado antes da leitura")]
    public async Task Listar_FiltroDeDeficiencia_RestringeERegistraAntes()
    {
        BancaDaEtapa banca = Analise(TipoDeBanca.AvaliacaoBiopsicossocial);
        ConvocacaoView visual = QueInformou("VISUAL");
        QueInformou("FISICA");

        PaginaDeConvocacoesDaAnalise pagina = (await Filtrar(banca, "VISUAL")).Value!;

        pagina.Itens.Select(static item => item.ConvocacaoId).Should().Equal(visual.Id);
        Received.InOrder(() =>
        {
            RegistroDoPedido();
            LeituraDeDeficiencias(quantos: 2);
            RegistroDasExibidas(visual);
            LeituraDeDeficiencias(quantos: 1);
        });
    }

    [Fact(DisplayName = "O tipo de deficiência que ninguém informou traz a relação vazia")]
    public async Task Listar_TipoQueNinguemInformou_VemVazia()
    {
        BancaDaEtapa banca = Analise(TipoDeBanca.AvaliacaoBiopsicossocial);
        QueInformou("FISICA");

        (await Filtrar(banca, "OUTRA")).Value!.Itens.Should().BeEmpty();
    }

    [Fact(DisplayName = "Fora da biopsicossocial o filtro de deficiência é recusado junto com as demais recusas")]
    public async Task Listar_DeficienciaForaDaBiopsicossocial_Recusa()
    {
        BancaDaEtapa banca = Analise(TipoDeBanca.AnaliseDocumental);
        _cenario.QueEnviou(Ppi);

        Kernel.Results.Result<PaginaDeConvocacoesDaAnalise> lista = await _cenario.ListarAsync(banca.Id, filtros: new() { Busca = "ab", TipoDeDeficiencia = "VISUAL" });

        lista.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("busca", AvaliacaoDaConvocacaoErrorCodes.TermoDaBuscaInvalido),
            ("tipoDeDeficiencia", IndicacaoDaBancaErrorCodes.FiltroDeDeficienciaNaoSeAplica));
        await _cenario.Convocacoes.DidNotReceiveWithAnyArgs().DasChamadasAsync(default!, default);
    }

    [Fact(DisplayName = "Quando o registro do pedido não é gravado, nenhum nome é lido e nada é entregue")]
    public async Task Listar_PedidoNaoRegistrado_NaoLeNemEntrega()
    {
        BancaDaEtapa banca = Analise(TipoDeBanca.AnaliseDocumental);
        Pessoa(PersonasDeTeste.NomeKevinCarvalho);
        _cenario.Verificador.RegistrarDesfechoAsync(default!, default, default).ReturnsForAnyArgs(Falha());

        Func<Task> procurar = () => Procurar(banca, "kevin");

        await procurar.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        _cenario.Identificacao.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Quando o registro das inscrições mostradas não é gravado, a busca não entrega nada")]
    public async Task Listar_ExibidasNaoRegistradas_NaoEntrega()
    {
        BancaDaEtapa banca = Analise(TipoDeBanca.AnaliseDocumental);
        Pessoa(PersonasDeTeste.NomeKevinCarvalho);
        _cenario.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(Falha());

        Func<Task> procurar = () => Procurar(banca, "kevin");

        await procurar.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }

    [Fact(DisplayName = "A continuação de uma página não vale com outra busca, e não traz o texto procurado")]
    public async Task Listar_ContinuacaoComOutraBusca_Recusa()
    {
        BancaDaEtapa banca = Analise(TipoDeBanca.AvaliacaoBiopsicossocial);
        Pessoa(PersonasDeTeste.NomeKevinCarvalho);
        Pessoa(PersonasDeTeste.NomeKevinCarvalho);
        FiltrosPedidosDasConvocacoes procurado = new() { Busca = "kevin" };
        PaginaDeConvocacoesDaAnalise primeira = (await _cenario.ListarAsync(banca.Id, limite: 1, filtros: procurado)).Value!;

        Func<Task> comOutra = () => _cenario.ListarAsync(banca.Id, limite: 1, primeira.Proximo, filtros: new() { Busca = "carvalho" });
        Func<Task> comDeficiencia = () => _cenario.ListarAsync(banca.Id, limite: 1, primeira.Proximo,
            filtros: procurado with { TipoDeDeficiencia = "VISUAL" });

        primeira.Proximo!.Value.SortKey.Should().NotContainEquivalentOf("kevin");
        await comOutra.Should().ThrowAsync<CursorAnchorMismatchException>();
        await comDeficiencia.Should().ThrowAsync<CursorAnchorMismatchException>();
    }

    private static Task Falha() => Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("broker")));

    private BancaDaEtapa Analise(TipoDeBanca tipo)
    {
        BancaDaEtapa banca = _cenario.Banca("a", tipo, Ppi);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, banca));
        return banca;
    }

    private ConvocacaoView QueInformou(string deficiencia)
    {
        ConvocacaoView convocacao = _cenario.QueEnviou(Ppi);
        _cenario.ComDeficiencia(convocacao, deficiencia);
        return convocacao;
    }

    private ConvocacaoView Pessoa(string nome)
    {
        ConvocacaoView convocacao = _cenario.QueEnviou(Ppi);
        _cenario.ComNome(convocacao, nome);
        return convocacao;
    }

    private Task<Kernel.Results.Result<PaginaDeConvocacoesDaAnalise>> Procurar(BancaDaEtapa banca, string busca) =>
        _cenario.ListarAsync(banca.Id, incluirTotal: true, filtros: new() { Busca = busca });

    private Task<Kernel.Results.Result<PaginaDeConvocacoesDaAnalise>> Filtrar(BancaDaEtapa banca, string deficiencia) =>
        _cenario.ListarAsync(banca.Id, filtros: new() { TipoDeDeficiencia = deficiencia });

    private void RegistroDoPedido(int vezes = 1) => _ = _cenario.Verificador.Received(vezes).RegistrarDesfechoAsync(
        Arg.Any<IReadOnlyCollection<DecisaoDeAcesso>>(), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());

    private void RegistroDasExibidas(ConvocacaoView exibida) => _ = _cenario.Verificador.Received(1).RegistrarParaCadaAsync(
        Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
        Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { exibida.InscricaoId })), true, Arg.Any<CancellationToken>());

    private void LeituraDeNomes(int quantos, int vezes = 1) => _ = _cenario.Identificacao.Received(vezes).LerNomesAsync(
        _cenario.ProcessoId, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == quantos), Arg.Any<CancellationToken>());

    private void LeituraDeDeficiencias(int quantos) => _ = _cenario.Dados.Respostas.Received(1).LerAsync(
        Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == quantos),
        Arg.Is<RespostasPedidas>(pedidas => pedidas.Dados.Contains("TIPO_DEFICIENCIA")), Arg.Any<CancellationToken>());
}
