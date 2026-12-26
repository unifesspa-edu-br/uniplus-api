namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PermissaoDeLerOsCadastrosTests
{
    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly Guid _bancaId = Guid.CreateVersion7();

    [Theory]
    [InlineData(true, PermissaoSelecao.AvaliacoesAvaliar)]
    [InlineData(true, PermissaoSelecao.AvaliacoesConduzir)]
    [InlineData(false, PermissaoSelecao.AvaliacoesAvaliar)]
    public async Task Exigir_UmaDasPermissoesQueBastam_PermiteERegistraSoADecisaoQuePermitiu(bool votacao, PermissaoSelecao concedida)
    {
        DecisoesDeAcessoDeTeste acesso = Designada(concedida);
        string codigo = concedida.Codigo;

        (await ExigirAsync(acesso, votacao)).Should().Be(ResultadoDoAcesso.Permitido);

        await acesso.Verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(decisoes => ((DecisaoPermitida)decisoes.Single()).Requisito.Permissao == codigo),
            IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
        (await PodeAsync(acesso, votacao)).Should().Be(ResultadoDoAcesso.Permitido);
    }

    [Fact]
    public async Task Exigir_SoConduzNaBancaDeAtoIndividual_Nega()
    {
        DecisoesDeAcessoDeTeste acesso = Designada(PermissaoSelecao.AvaliacoesConduzir);
        string avaliar = PermissaoSelecao.AvaliacoesAvaliar.Codigo;

        (await ExigirAsync(acesso, votacao: false)).Should().Be(ResultadoDoAcesso.Negado);
        await acesso.Verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(decisoes =>
                ((DecisaoNegada)decisoes.Single()).Requisito.Permissao == avaliar),
            IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
        (await PodeAsync(acesso, votacao: false)).Should().Be(ResultadoDoAcesso.Negado);
    }

    [Theory(DisplayName = "Sem designação ou permissão na banca que vota, registra as duas negativas")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Exigir_SemDesignacaoOuSemPermissao_NegaERegistraAsDuasRecusas(bool semDesignacao)
    {
        DecisoesDeAcessoDeTeste acesso = semDesignacao
            ? new("avaliadora", PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConduzir)
            : Designada(PermissaoSelecao.AvaliacoesConsultar);

        (await ExigirAsync(acesso, votacao: true)).Should().Be(ResultadoDoAcesso.Negado);

        await acesso.Verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(decisoes => SaoAsDuasRecusas(decisoes)),
            IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
        (await PodeAsync(acesso, votacao: true)).Should().Be(ResultadoDoAcesso.Negado);
    }

    [Theory]
    [InlineData(ResultadoDoAcesso.Impedido, ResultadoDoAcesso.Negado)]
    [InlineData(ResultadoDoAcesso.Negado, ResultadoDoAcesso.Impedido)]
    public async Task Pode_UmaPermissaoImpedidaEAOutraNegada_RespondeImpedido(ResultadoDoAcesso aoAvaliar, ResultadoDoAcesso aoConduzir)
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        string avaliar = PermissaoSelecao.AvaliacoesAvaliar.Codigo;
        verificador.PodeAsync(default!, default, default)
            .ReturnsForAnyArgs(chamada => chamada.Arg<PermissionRequirement>().Permissao == avaliar ? aoAvaliar : aoConduzir);

        ResultadoDoAcesso resultado = await PermissaoDeLerOsCadastros.PodeAsync(verificador, Ato(votacao: true), _processoId, CancellationToken.None);

        resultado.Should().Be(ResultadoDoAcesso.Impedido);
    }

    [Fact]
    public async Task ExigirLeitura_SemBanca_NegaSemDecidir()
    {
        DecisoesDeAcessoDeTeste acesso = Designada(PermissaoSelecao.AvaliacoesAvaliar);

        (await ResolvedorDoAtoDaBancaDaEtapa.ExigirLeituraAsync(acesso.Verificador, ato: null, _processoId, CancellationToken.None))
            .Should().Be(ResultadoDoAcesso.Negado);

        acesso.Verificador.ReceivedCalls().Should().BeEmpty();
    }

    private static bool SaoAsDuasRecusas(IReadOnlyCollection<DecisaoDeAcesso> decisoes) =>
        decisoes.Count == 2 &&
        decisoes.All(decisao => decisao.Resultado == ResultadoDoAcesso.Negado) &&
        decisoes.OfType<DecisaoNegada>().Any(decisao => decisao.Requisito.Permissao == PermissaoSelecao.AvaliacoesAvaliar.Codigo) &&
        decisoes.OfType<DecisaoNegada>().Any(decisao => decisao.Requisito.Permissao == PermissaoSelecao.AvaliacoesConduzir.Codigo);

    private DecisoesDeAcessoDeTeste Designada(params PermissaoSelecao[] permissoes) =>
        new DecisoesDeAcessoDeTeste("avaliadora", permissoes).DesignadaA(_bancaId);

    private Task<ResultadoDoAcesso> ExigirAsync(DecisoesDeAcessoDeTeste acesso, bool votacao) =>
        ResolvedorDoAtoDaBancaDaEtapa.ExigirLeituraAsync(acesso.Verificador, Ato(votacao), _processoId, CancellationToken.None);

    private Task<ResultadoDoAcesso> PodeAsync(DecisoesDeAcessoDeTeste acesso, bool votacao) =>
        PermissaoDeLerOsCadastros.PodeAsync(acesso.Verificador, Ato(votacao), _processoId, CancellationToken.None);

    private AtoAutorizadoDaBanca Ato(bool votacao)
    {
        Guid versao = Guid.CreateVersion7();
        Guid fase = Guid.CreateVersion7();
        return new(versao, new UnidadeDaFase(fase, UnidadesDeTeste.Ceps.OrigemId), Guid.CreateVersion7(),
            VinculosDaBanca.From(fase, _bancaId, Guid.CreateVersion7(), versao).Value!)
        {
            DecidePorVotacao = votacao,
        };
    }
}
