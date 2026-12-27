namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Authorization.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// As permissões de julgar recurso, decididas pelo motor real sobre o resource que a Seleção monta: julgar exige a designação à
/// banca, e presidir o julgamento exige a condução dos trabalhos dela.
/// </summary>
public sealed class JulgamentoDeRecursoNoMotorTests
{
    private readonly UnidadeDaFase _fase = new(Guid.CreateVersion7(), Guid.CreateVersion7());
    private readonly Guid _processo = Guid.CreateVersion7();
    private readonly Guid _banca = Guid.CreateVersion7();

    [Fact(DisplayName = "Com a concessão na unidade da fase e a designação à banca, julga e não preside")]
    public async Task Designada_JulgaENaoPreside()
    {
        AuthorizationDecision julgar = await DecidirAsync(PermissaoSelecao.RecursosJulgar, designada: true);
        AuthorizationDecision presidir = await DecidirAsync(PermissaoSelecao.RecursosPresidirJulgamento, designada: true);

        julgar.Allowed.Should().BeTrue();
        presidir.DenyReason!.Codigo.Should().Be(MotivoNegativa.ForaDaDesignacao);
    }

    [Fact(DisplayName = "Quem conduz os trabalhos da banca preside o julgamento, sem exercer a presidência")]
    public async Task Conducao_Preside() =>
        (await DecidirAsync(PermissaoSelecao.RecursosPresidirJulgamento, conduz: true)).Allowed.Should().BeTrue();

    [Theory(DisplayName = "Conduzir os trabalhos não basta para os atos do INEP, que exigem o exercício da presidência")]
    [InlineData(PermissaoSelecao.EnviosInepGerar)]
    [InlineData(PermissaoSelecao.NotasEnemImportar)]
    public async Task Conducao_NaoPraticaAtoDoInep(PermissaoSelecao permissao) =>
        (await DecidirAsync(permissao, designada: true, conduz: true)).DenyReason!.Codigo.Should().Be(MotivoNegativa.ForaDaDesignacao);

    [Fact(DisplayName = "Sem designação à banca, não julga")]
    public async Task SemDesignacao_NaoJulga() =>
        (await DecidirAsync(PermissaoSelecao.RecursosJulgar)).DenyReason!.Codigo.Should().Be(MotivoNegativa.ForaDaDesignacao);

    [Fact(DisplayName = "A concessão em outra unidade não alcança a banca da fase")]
    public async Task ConcessaoEmOutraUnidade_NaoJulga() =>
        (await DecidirAsync(PermissaoSelecao.RecursosJulgar, designada: true, unidadeDaConcessao: Guid.CreateVersion7()))
            .DenyReason!.Codigo.Should().Be(MotivoNegativa.SemConcessaoAplicavel);

    [Fact(DisplayName = "Quem está inscrito no processo fica impedido de julgar, mesmo designado")]
    public async Task Inscrita_Impedida() =>
        (await DecidirAsync(PermissaoSelecao.RecursosJulgar, designada: true, inscrita: true))
            .DenyReason!.Codigo.Should().Be(MotivoNegativa.ImpedidoPorInscricaoNoProcesso);

    private Task<AuthorizationDecision> DecidirAsync(
        PermissaoSelecao permissao, bool designada = false, bool conduz = false, bool inscrita = false, Guid? unidadeDaConcessao = null)
    {
        ResourceContext recurso = AcessoAoProcesso.BancaDaFase(_fase, _processo, _banca, permissao.Requisito.Sensibilidade).Value!;

        return Motor(designada, conduz, inscrita).DecidirAsync(
            Sujeito(permissao, unidadeDaConcessao ?? _fase.UnidadeId),
            permissao.Requisito,
            recurso,
            AuthorizationRequestContext.From("req-1", DateTimeOffset.UtcNow, OrigemRequisicao.Api).Value!,
            CancellationToken.None);
    }

    private static AuthorizationSubject Sujeito(PermissaoSelecao permissao, Guid unidade)
    {
        EffectiveGrant concessao = EffectiveGrant.DaConcessaoDePerfil(
            permissao.Codigo, EscopoDaPermissaoEfetiva.DaUnidade(unidade).Value!).Value!;

        return AuthorizationSubject.From(
            UsuarioRef.From("https://idp.exemplo/realms/unifesspa", "sub-banca").Value!, "jti", concessoesEfetivas: [concessao]).Value!;
    }

    private static AuthorizationDecisionService Motor(bool designada, bool conduz, bool inscrita)
    {
        IDesignacaoDeBanca designacoes = Substitute.For<IDesignacaoDeBanca>();
        designacoes.TemDesignacaoVigenteAsync(default!, default!, default, default!, default, default).ReturnsForAnyArgs(designada);
        designacoes.ConduzOTrabalhoDaBancaAsync(default!, default!, default, default!, default, default).ReturnsForAnyArgs(conduz);
        IInscricaoDoSujeitoNoProcesso inscricoes = Substitute.For<IInscricaoDoSujeitoNoProcesso>();
        inscricoes.TemInscricaoEnviadaAsync(default!, default!, default, default).ReturnsForAnyArgs(inscrita);

        return new AuthorizationDecisionService(
            new GrantEfetivoAplicavelCheck(),
            new ImpedimentoPorInscricaoCheck(inscricoes),
            [
                new DesignacaoNaBancaCheck(designacoes, TimeProvider.System),
                new ExercicioDaPresidenciaDaBancaCheck(designacoes, TimeProvider.System),
                new ConducaoDoTrabalhoDaBancaCheck(designacoes, TimeProvider.System),
            ]);
    }
}
