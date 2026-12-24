namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ConsultaDaApuracao;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.Extensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Pagination;

public sealed class IdentificadoresDaApuracaoTests
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();
    private readonly IInscricaoRepository _inscricoes = Substitute.For<IInscricaoRepository>();
    private readonly IApuracaoDaHomologacao _apuracao = Substitute.For<IApuracaoDaHomologacao>();
    private readonly TimeProvider _relogio = Substitute.For<TimeProvider>();
    private readonly BancaRequerida _bancaDeclarada = ConfiguracaoComConsultaAoInepDeTeste.BancaDeHomologacao("homologacao");
    private Guid BancaId => _bancaDeclarada.Id;
    private readonly Guid _primeira = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private readonly Guid _segunda = Guid.Parse("00000000-0000-0000-0000-000000000002");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Consultar_EstadoDaPublicacao_InformaNasDuasRespostas(bool publicado)
    {
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(Pessoa());
        if (publicado) _cenario.Publicar(CenarioDosProdutosPrevistos.Materia, _cenario.ItensDoCronograma.Keys.First());
        Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> completa = await servico.ConsultarAsync(query, CancellationToken.None);
        Result<ResultadoDaApuracaoPaginada<IdentificadorDaInscricaoDto>> enxuta = await servico.ListarIdentificadoresAsync(Identificadores(query), CancellationToken.None);
        completa.Value!.ResultadoPublicado.Should().Be(publicado);
        enxuta.Value!.ResultadoPublicado.Should().Be(publicado);
    }

    [Fact]
    public async Task Listar_MesmoFiltro_RetornaMesmosIdentificadoresETotal()
    {
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(Pessoa());
        query = query with { Pedido = query.Pedido with { Filtro = query.Pedido.Filtro with { Sugestao = SugestaoNaApuracao.Deferir } } };
        Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> completa = await servico.ConsultarAsync(query, CancellationToken.None);
        Result<ResultadoDaApuracaoPaginada<IdentificadorDaInscricaoDto>> enxuta = await servico.ListarIdentificadoresAsync(Identificadores(query), CancellationToken.None);
        enxuta.Value!.Itens.Select(static item => item.InscricaoId).Should().Equal(completa.Value!.Itens.Select(static item => item.InscricaoId));
        enxuta.Value.Total.Should().Be(completa.Value.Total).And.Be(1);
    }

    [Fact]
    public async Task Listar_FiltroDeDeferimento_ExcluiNaoDeferidaERecusada()
    {
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(Pessoa());
        Guid recusada = Guid.Parse("00000000-0000-0000-0000-000000000003");
        PrepararInscricaoRecusada(recusada);
        Result<ResultadoDaApuracaoPaginada<IdentificadorDaInscricaoDto>> resultado = await servico.ListarIdentificadoresAsync(
            Identificadores(query with { Pedido = query.Pedido with { Filtro = query.Pedido.Filtro with { Sugestao = SugestaoNaApuracao.Deferir } } }), CancellationToken.None);
        resultado.Value!.Itens.Select(static item => item.InscricaoId).Should().Equal(_primeira);
        resultado.Value.Total.Should().Be(1);
    }

    private void PrepararInscricaoRecusada(Guid recusada)
    {
        ResumoDaInscricaoDoProcesso[] resumos = [Resumo(_primeira, "A"), Resumo(_segunda, "B"), Resumo(recusada, "C")];
        _inscricoes.ListarEnviadasDoProcessoAsync(_cenario.ProcessoId, null, null, 100, PaginationDirection.Next, new(false, false), CancellationToken.None)
            .Returns(((IReadOnlyList<ResumoDaInscricaoDoProcesso>)resumos, null, null));
        _apuracao.Configure().ApurarComRecusasPorInscricaoAsync(default!, default, default, default, default).ReturnsForAnyArgs(chamada =>
            Result<ApuracaoParcialDaHomologacao>.Success(new(new(chamada.ArgAt<OcorrenciaDoItemDoEdital>(0), 1,
                [new(_primeira, SugestaoDaHomologacao.Deferir, [], null), new(_segunda, SugestaoDaHomologacao.NaoDeferir, [], null)], []),
                [new(recusada, new DomainError("erro", "interno"))])));
    }

    [Fact]
    public async Task Listar_CursorInvalido_RecusaAntesDeRegistrarAcesso()
    {
        DecisoesDeAcessoDeTeste pessoa = Pessoa();
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(pessoa);
        query = query with { Pedido = query.Pedido with { Pagina = new(_primeira, "outra-forma", 1, PaginationDirection.Next) } };
        Func<Task> consultar = async () => await servico.ListarIdentificadoresAsync(Identificadores(query), CancellationToken.None);
        await consultar.Should().ThrowAsync<CursorAnchorMismatchException>();
        await pessoa.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Fact]
    public async Task Listar_PaginaDeUmaInscricao_RegistraSomenteEssaInscricao()
    {
        DecisoesDeAcessoDeTeste pessoa = Pessoa();
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(pessoa);
        Result<ResultadoDaApuracaoPaginada<IdentificadorDaInscricaoDto>> resultado = await servico.ListarIdentificadoresAsync(Identificadores(query), CancellationToken.None);
        resultado.Value!.Itens.Select(static item => item.InscricaoId).Should().Equal(_primeira);
        await pessoa.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { _primeira })), true, CancellationToken.None);
    }

    [Fact]
    public async Task Listar_RegistroNaoGravado_NaoEntregaAPagina()
    {
        DecisoesDeAcessoDeTeste pessoa = Pessoa();
        pessoa.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default)
            .ReturnsForAnyArgs(Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("broker"))));
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(pessoa);
        Func<Task> consultar = async () => await servico.ListarIdentificadoresAsync(Identificadores(query), CancellationToken.None);
        await consultar.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }

    [Fact]
    public async Task Listar_SemPermissaoDoParecer_RecusaConsulta()
    {
        DecisoesDeAcessoDeTeste pessoa = new DecisoesDeAcessoDeTeste("teste", PermissaoSelecao.DadosPublicosConsultar,
            PermissaoSelecao.LotesDoRetornoDoInepConsultar).DesignadaA(BancaId);
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(pessoa);
        Result<ResultadoDaApuracaoPaginada<IdentificadorDaInscricaoDto>> resultado = await servico.ListarIdentificadoresAsync(Identificadores(query), CancellationToken.None);
        resultado.Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);
    }

    [Fact]
    public async Task Listar_ConfiguracaoMudou_DevolveMesmasRecusas()
    {
        DecisoesDeAcessoDeTeste pessoa = new DecisoesDeAcessoDeTeste("teste", PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao).DesignadaA(BancaId);
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(pessoa);
        query = query with { Pedido = query.Pedido with { Ato = new(Guid.NewGuid(), query.Pedido.Ato.Fase, query.Pedido.Ato.TipoFaseOrigemId, query.Pedido.Ato.Vinculos), Filtro = query.Pedido.Filtro with { NumeroDaInscricao = "A" } } };
        Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> completa = await servico.ConsultarAsync(query, CancellationToken.None);
        Result<ResultadoDaApuracaoPaginada<IdentificadorDaInscricaoDto>> enxuta = await servico.ListarIdentificadoresAsync(Identificadores(query), CancellationToken.None);
        enxuta.Errors.Select(static erro => erro.Error.Code).Should().Equal(completa.Errors.Select(static erro => erro.Error.Code)).And.HaveCount(1);
    }

    [Fact]
    public void Serializar_NumeroAusente_OmiteNumeroEOutrosCampos()
    {
        string json = JsonSerializer.Serialize(new Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos.IdentificadorDaInscricaoDto(_primeira, null));
        using JsonDocument documento = JsonDocument.Parse(json);
        documento.RootElement.EnumerateObject().Select(static propriedade => propriedade.Name).Should().Equal("InscricaoId");
    }

    private static ListarIdentificadoresDaApuracaoQuery Identificadores(ConsultarApuracaoDaHomologacaoQuery query) =>
        new(query.Pedido);

    private DecisoesDeAcessoDeTeste Pessoa() => new DecisoesDeAcessoDeTeste("teste", PermissaoSelecao.DadosPublicosConsultar,
        PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao, PermissaoSelecao.LotesDoRetornoDoInepConsultar).DesignadaA(BancaId);

    private async Task<(ConsultaDaApuracaoDaHomologacao, ConsultarApuracaoDaHomologacaoQuery)> PrepararAsync(DecisoesDeAcessoDeTeste pessoa)
    {
        (ProdutoDaFase Preliminar, ProdutoDaFase Definitivo) produtos = CenarioDosProdutosPrevistos.Par();
        FaseCronograma fase = CenarioDaApuracaoDaHomologacao.CriarFase(CenarioDaApuracaoDaHomologacao.Regra(), [produtos.Preliminar], [_bancaDeclarada]);
        _cenario.Cronograma([fase], []);
        ConfiguracaoVigente vigente = await _cenario.VigenteAsync();
        await PrepararVersaoAsync(vigente);
        PrepararInscricoes();
        PrepararApuracao(vigente.NumeroDaVersao);
        return (Servico(pessoa), Query(fase, vigente.VersaoConfiguracaoId));
    }

    private async Task PrepararVersaoAsync(ConfiguracaoVigente vigente)
    {
        VersaoConfiguracao versao = (await _cenario.Processos.ObterVersaoVigenteAsync(_cenario.ProcessoId, CenarioDosProdutosPrevistos.Agora, CancellationToken.None))!;
        _cenario.Processos.ObterVersaoPorNumeroAsync(_cenario.ProcessoId, vigente.NumeroDaVersao, Arg.Any<CancellationToken>()).Returns(versao);
        _cenario.Processos.ObterVersoesAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns([versao]);
        _cenario.Processos.ObterUnidadeENomeAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns(new UnidadeENomeDoProcesso(DecisoesDeAcessoDeTeste.UnidadeDona, "Processo"));
    }

    private void PrepararInscricoes()
    {
        ResumoDaInscricaoDoProcesso[] resumos = [Resumo(_primeira, "A"), Resumo(_segunda, "B")];
        _inscricoes.ListarEnviadasDoProcessoAsync(_cenario.ProcessoId, null, null, 100, PaginationDirection.Next, new(false, false), CancellationToken.None)
            .Returns(((IReadOnlyList<ResumoDaInscricaoDoProcesso>)resumos, null, null));
    }

    private void PrepararApuracao(int numeroDaVersao) => _apuracao.ApurarComRecusasPorInscricaoAsync(default!, default, default, default, default)
        .ReturnsForAnyArgs(chamada => Result<ApuracaoParcialDaHomologacao>.Success(new(new(chamada.ArgAt<OcorrenciaDoItemDoEdital>(0), numeroDaVersao,
            [new(_primeira, SugestaoDaHomologacao.Deferir, [], null), new(_segunda, SugestaoDaHomologacao.NaoDeferir, [], null)],
            [new(_primeira, 1, "IDADE", JsonSerializer.SerializeToElement(20), new DateOnly(2027, 1, 1))]), [])));

    private ConsultaDaApuracaoDaHomologacao Servico(DecisoesDeAcessoDeTeste pessoa)
    {
        ConfiguracaoVigenteDoProcesso configuracoes = new(_cenario.Processos, _cenario.Codecs);
        ResolvedorDaOcorrenciaDaHomologacao resolvedor = new(configuracoes, new(_cenario.Atos, new(_cenario.Processos, _cenario.Codecs)));
        ProjetorDaApuracao projetor = new(new ProjetorDeItens(pessoa.Verificador, Substitute.For<IDecisoesDaRequisicao>()),
            new AcessoAsInscricoesExibidas(pessoa.Verificador));
        _relogio.GetUtcNow().Returns(CenarioDosProdutosPrevistos.Agora);
        return new(new(configuracoes, resolvedor, projetor, new(new(new(_inscricoes), new(Substitute.For<IComprovanteDaInscricaoRepository>())), _apuracao, DecisoesVazias()), new PaginadorEmMemoria(), _relogio), projetor);
    }

    private ConsultarApuracaoDaHomologacaoQuery Query(FaseCronograma fase, Guid versao)
    {
        AtoAutorizadoDaBanca ato = new(versao, new UnidadeDaFase(fase.Id, DecisoesDeAcessoDeTeste.UnidadeDona),
            fase.TipoFaseOrigemId, VinculosDaBanca.From(fase.Id, BancaId).Value!);
        return new(new(_cenario.ProcessoId, fase.Id, BancaId, ato, new(null, null, null), new(null, null, 1, PaginationDirection.Next)));
    }

    private static ResumoDaInscricaoDoProcesso Resumo(Guid id, string numero) => new(id, numero, SituacaoInscricao.Enviada, Guid.Empty, null, null, null, null, null);

    private static IDecisoesDaHomologacaoRepository DecisoesVazias()
    {
        IDecisoesDaHomologacaoRepository decisoes = Substitute.For<IDecisoesDaHomologacaoRepository>();
        decisoes.ObterVigentesAsync(Arg.Any<OcorrenciaDoItemDoEdital>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, DecisaoVigenteDaInscricao>());
        return decisoes;
    }
}
