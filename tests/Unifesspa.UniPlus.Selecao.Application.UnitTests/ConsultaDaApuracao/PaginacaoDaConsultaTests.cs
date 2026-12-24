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
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Pagination;

public sealed class PaginacaoDaConsultaTests
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();
    private readonly IInscricaoRepository _inscricoes = Substitute.For<IInscricaoRepository>();
    private readonly IComprovanteDaInscricaoRepository _comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();
    private readonly IApuracaoDaHomologacao _apuracao = Substitute.For<IApuracaoDaHomologacao>();
    private readonly TimeProvider _relogio = Substitute.For<TimeProvider>();
    private readonly BancaRequerida _bancaDeclarada = ConfiguracaoComConsultaAoInepDeTeste.BancaDeHomologacao("homologacao");
    private Guid BancaId => _bancaDeclarada.Id;
    private readonly Guid _primeira = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private readonly Guid _segunda = Guid.Parse("00000000-0000-0000-0000-000000000002");

    [Fact]
    public async Task Consultar_FiltrosAusentesOuVazios_ProduzemMesmaChave()
    {
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(Pessoa());
        FiltroDaApuracao ausentes = FiltroPedidoDaApuracao.Resolver(null, null, null).Value!;
        FiltroDaApuracao vazios = FiltroPedidoDaApuracao.Resolver("", "", "").Value!;
        Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> primeira = await servico.ConsultarAsync(
            query with { Pedido = query.Pedido with { Filtro = ausentes } }, CancellationToken.None);
        Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> segunda = await servico.ConsultarAsync(
            query with { Pedido = query.Pedido with { Filtro = vazios } }, CancellationToken.None);
        primeira.Value!.Proximo!.Value.SortKey.Should().Be(segunda.Value!.Proximo!.Value.SortKey);
    }

    [Fact]
    public async Task Consultar_CursorDeTodasAsSituacoes_RecusaFiltroSemParecer()
    {
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(Pessoa());
        Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> primeira = await servico.ConsultarAsync(query, CancellationToken.None);
        (string chave, Guid id) = primeira.Value!.Proximo!.Value;
        query = query with
        {
            Pedido = query.Pedido with
            {
                Filtro = query.Pedido.Filtro with { SituacaoDoParecer = SituacaoDoParecerNaApuracao.SemParecer },
                Pagina = new(id, chave, 1, PaginationDirection.Next)
            }
        };
        Func<Task> consultar = async () => await servico.ConsultarAsync(query, CancellationToken.None);
        await consultar.Should().ThrowAsync<CursorAnchorMismatchException>();
    }

    [Fact]
    public async Task Consultar_CursorDeOutraForma_RecusaAntesDeRegistrarAcesso()
    {
        DecisoesDeAcessoDeTeste pessoa = Pessoa();
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(pessoa);
        query = query with { Pedido = query.Pedido with { Pagina = new(_primeira, "outra-forma", 1, PaginationDirection.Next) } };
        Func<Task> consultar = async () => await servico.ConsultarAsync(query, CancellationToken.None);
        await consultar.Should().ThrowAsync<CursorAnchorMismatchException>();
        await pessoa.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Fact]
    public async Task Consultar_LimiteDeUmaInscricao_RegistraSomenteAPagina()
    {
        DecisoesDeAcessoDeTeste pessoa = Pessoa();
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(pessoa);
        Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> resultado = await servico.ConsultarAsync(query, CancellationToken.None);
        resultado.Value!.Itens.Select(static item => item.InscricaoId).Should().Equal(_primeira);
        resultado.Value.Total.Should().Be(2);
        await pessoa.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { _primeira })), true, CancellationToken.None);
    }

    [Fact]
    public async Task Consultar_RegistroNaoGravado_NaoEntregaAPagina()
    {
        DecisoesDeAcessoDeTeste pessoa = Pessoa();
        pessoa.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default)
            .ReturnsForAnyArgs(Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("broker"))));
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(pessoa);
        Func<Task> consultar = async () => await servico.ConsultarAsync(query, CancellationToken.None);
        await consultar.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }

    [Fact]
    public async Task Consultar_FiltroDeSugestao_ApresentaTotalFiltrado()
    {
        DecisoesDeAcessoDeTeste pessoa = Pessoa();
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(pessoa);
        Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> resultado = await servico.ConsultarAsync(query with { Pedido = query.Pedido with { Filtro = query.Pedido.Filtro with { Sugestao = SugestaoNaApuracao.NaoDeferir } } }, CancellationToken.None);
        resultado.Value!.Itens.Select(static item => item.InscricaoId).Should().Equal(_segunda);
        resultado.Value.Total.Should().Be(1);
        _relogio.Received(1).GetUtcNow();
    }

    [Fact]
    public async Task Consultar_FiltroDeNumero_RetornaSomenteInscricaoCorrespondente()
    {
        DecisoesDeAcessoDeTeste pessoa = Pessoa();
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(pessoa);
        Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> resultado = await servico.ConsultarAsync(query with { Pedido = query.Pedido with { Filtro = query.Pedido.Filtro with { NumeroDaInscricao = "B" } } }, CancellationToken.None);
        resultado.Value!.Itens.Select(static item => item.InscricaoId).Should().Equal(_segunda);
        resultado.Value.Total.Should().Be(1);
    }

    [Fact]
    public async Task Consultar_NumeroForaDoAlcance_RetornaPaginaVaziaETotalZero()
    {
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(Pessoa(), true);
        PrepararAlcanceDaPrimeira();
        Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> resultado = await servico.ConsultarAsync(query with { Pedido = query.Pedido with { Filtro = query.Pedido.Filtro with { NumeroDaInscricao = "B" } } }, CancellationToken.None);
        resultado.Value!.Itens.Should().BeEmpty();
        resultado.Value.Total.Should().Be(0);
        await _apuracao.Received(1).ApurarComRecusasPorInscricaoAsync(Arg.Any<OcorrenciaDoItemDoEdital>(), Arg.Any<int>(),
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(_primeira)), Arg.Any<DateTimeOffset>(), CancellationToken.None);
    }

    [Fact]
    public async Task Consultar_ComDadosCalculados_NaoGravaInscricoes()
    {
        (ConsultaDaApuracaoDaHomologacao servico, ConsultarApuracaoDaHomologacaoQuery query) = await PrepararAsync(Pessoa());
        Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> resultado = await servico.ConsultarAsync(query, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        await _inscricoes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _inscricoes.DidNotReceiveWithAnyArgs().AtualizarAsync(default!, default);
        await _inscricoes.DidNotReceiveWithAnyArgs().AtualizarAsync(default!, default!, default, default, default);
        await _inscricoes.DidNotReceiveWithAnyArgs().RemoverAsync(default!, default);
    }

    private void PrepararAlcanceDaPrimeira()
    {
        _comprovantes.ObterModalidadesDoComprovanteMaisRecenteAsync(Arg.Any<IReadOnlyCollection<Guid>>(), CancellationToken.None)
            .Returns(new Dictionary<Guid, CodigosDeModalidadeDaInscricao> { [_primeira] = new(["AC"], []), [_segunda] = new(["OUTRA"], []) });
        _apuracao.Configure().ApurarComRecusasPorInscricaoAsync(default!, default, default!, default, default)
            .ReturnsForAnyArgs(chamada => Result<ApuracaoParcialDaHomologacao>.Success(new(
                new(chamada.ArgAt<OcorrenciaDoItemDoEdital>(0), chamada.ArgAt<int>(1),
                    [new(_primeira, SugestaoDaHomologacao.Deferir, [], null)], []), [])));
    }

    private DecisoesDeAcessoDeTeste Pessoa() => new DecisoesDeAcessoDeTeste("teste", PermissaoSelecao.DadosPublicosConsultar,
        PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao, PermissaoSelecao.LotesDoRetornoDoInepConsultar).DesignadaA(BancaId);

    private async Task<(ConsultaDaApuracaoDaHomologacao, ConsultarApuracaoDaHomologacaoQuery)> PrepararAsync(DecisoesDeAcessoDeTeste pessoa, bool filtrarModalidade = false)
    {
        (ProdutoDaFase Preliminar, ProdutoDaFase Definitivo) produtos = CenarioDosProdutosPrevistos.Par();
        FaseCronograma fase = CenarioDaApuracaoDaHomologacao.CriarFase(CenarioDaApuracaoDaHomologacao.Regra(), [produtos.Preliminar], [_bancaDeclarada]);
        ConferenciasDasBancasPorChave? conferencias = filtrarModalidade ? new([new(_bancaDeclarada.Chave,
            [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.NewGuid())], [])]) : null;
        _cenario.Cronograma([fase], [], conferencias: conferencias);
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
        return new(new(configuracoes, resolvedor, projetor, new(new(new(_inscricoes), new(_comprovantes)), _apuracao, DecisoesVazias()), new PaginadorEmMemoria(), _relogio), projetor);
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
