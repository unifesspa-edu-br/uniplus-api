namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ConsultaDaApuracao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RecusasDaConsultaTests
{
    private readonly CenarioDoEnemDeTeste _cenario = new("2025");
    private readonly IInscricaoRepository _inscricoes = Substitute.For<IInscricaoRepository>();
    private readonly IApuracaoDaHomologacao _apuracao = Substitute.For<IApuracaoDaHomologacao>();
    private readonly DecisoesDeAcessoDeTeste _persona = new DecisoesDeAcessoDeTeste("teste", PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao);

    [Fact]
    public async Task Consultar_VersaoAlterada_RecusaAntesDeLerInscricoes()
    {
        Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> resultado = await ConsultarAsync(Guid.NewGuid(), "A");
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (null, AtoDaBancaErrorCodes.ConfiguracaoMudou));
        await _inscricoes.DidNotReceiveWithAnyArgs().ListarEnviadasDoProcessoAsync(default, default, default, default, default, default!, default);
        await _apuracao.DidNotReceiveWithAnyArgs().ApurarComRecusasPorInscricaoAsync(default!, default, default, default, default);
    }

    [Fact]
    public async Task Consultar_DesignacaoRevogada_NaoEncontraProcessoNemLeInscricoes()
    {
        Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> resultado = await ConsultarSemDesignacaoAsync();
        resultado.Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);
        await _persona.Verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Any<IReadOnlyCollection<DecisaoDeAcesso>>(), IntencaoDoRegistro.Pedido, CancellationToken.None);
        await _inscricoes.DidNotReceiveWithAnyArgs().ListarEnviadasDoProcessoAsync(default, default, default, default, default, default!, default);
    }

    private Task<Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>>> ConsultarSemDesignacaoAsync()
    {
        Guid banca = Guid.NewGuid(), fase = Guid.NewGuid();
        AtoAutorizadoDaBanca ato = new(Guid.NewGuid(), new UnidadeDaFase(fase, DecisoesDeAcessoDeTeste.UnidadeDona), fase,
            VinculosDaBanca.From(fase, banca).Value!);
        ConsultarApuracaoDaHomologacaoQuery query = new(new(_cenario.ProcessoId, fase, banca, ato, new(null, null, null),
            new(null, null, 20, PaginationDirection.Next)));
        return ConsultarApuracaoDaHomologacaoQueryHandler.Handle(query, Servico(), CancellationToken.None);
    }

    private Task<Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>>> ConsultarAsync(Guid versao, string numero)
    {
        Guid banca = Guid.NewGuid(), fase = Guid.NewGuid();
        _persona.DesignadaA(banca);
        AtoAutorizadoDaBanca ato = new(versao, new UnidadeDaFase(fase, DecisoesDeAcessoDeTeste.UnidadeDona), fase,
            VinculosDaBanca.From(fase, banca).Value!);
        ConsultarApuracaoDaHomologacaoQuery query = new(new(_cenario.ProcessoId, fase, banca, ato, new(null, null, numero),
            new(null, null, 20, PaginationDirection.Next)));
        _cenario.Processos.ObterUnidadeENomeAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns(new UnidadeENomeDoProcesso(DecisoesDeAcessoDeTeste.UnidadeDona, "Processo"));
        return ConsultarApuracaoDaHomologacaoQueryHandler.Handle(query, Servico(), CancellationToken.None);
    }

    private ConsultaDaApuracaoDaHomologacao Servico()
    {
        ConfiguracaoVigenteDoProcesso configuracoes = new(_cenario.Processos, _cenario.Codecs);
        ProjetorDaApuracao projetor = new(new ProjetorDeItens(_persona.Verificador, Substitute.For<IDecisoesDaRequisicao>()),
            new AcessoAsInscricoesExibidas(_persona.Verificador));
        return new(new(configuracoes, new(configuracoes, null!), projetor, new(new(new(_inscricoes), new(Substitute.For<IComprovanteDaInscricaoRepository>())), _apuracao, Substitute.For<IDecisoesDaHomologacaoRepository>()),
            Substitute.For<IPaginadorEmMemoria>(), new Microsoft.Extensions.Time.Testing.FakeTimeProvider(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero))), projetor);
    }
}
