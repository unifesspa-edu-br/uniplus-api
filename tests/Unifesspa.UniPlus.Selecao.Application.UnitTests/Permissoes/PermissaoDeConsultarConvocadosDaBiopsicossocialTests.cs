namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Permissoes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Authorization.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>A permissão decidida pelo ponto de decisão real, ao lado da de avaliar, sobre a mesma banca de etapa.</summary>
public sealed class PermissaoDeConsultarConvocadosDaBiopsicossocialTests
{
    private const PermissaoSelecao Consultar = PermissaoSelecao.ConvocadosDaAvaliacaoBiopsicossocialConsultar;
    private readonly UnidadeDaFase _fase = new(Guid.CreateVersion7(), Guid.CreateVersion7());
    private readonly Guid _processo = Guid.CreateVersion7();
    private readonly IDesignacaoDeBanca _designacoes = Substitute.For<IDesignacaoDeBanca>();
    private readonly IInscricaoDoSujeitoNoProcesso _inscricoes = Substitute.For<IInscricaoDoSujeitoNoProcesso>();

    [Fact(DisplayName = "Consultar os convocados exige a banca da etapa e integrar a banca, e protege como dado sensível")]
    public void Catalogo_ExigeBancaDaEtapaEIntegrante()
    {
        DefinicaoDePermissao definicao = CatalogoDePermissoes<PermissaoSelecao>.Obter(Consultar);
        PermissionRequirement avaliar = PermissaoSelecao.AvaliacoesAvaliar.Requisito;

        definicao.Codigo.Should().Be("selecao:convocados-da-avaliacao-biopsicossocial:consultar");
        definicao.Requisito.Sensibilidade.Should().Be(ClassificacaoDeProtecao.Sensivel);
        definicao.Requisito.BaseLegalPadrao.Should().Be(avaliar.BaseLegalPadrao);
        definicao.Requisito.EscopoContextoObrigatorio.Should().Equal(avaliar.EscopoContextoObrigatorio);
        definicao.Requisito.VerificacoesDeContexto.Should().Equal(IntegranteDaBancaCheck.NomeDaVerificacao);
    }

    [Fact(DisplayName = "Quem tem designação vigente sem estar em exercício consulta os convocados e não avalia")]
    public async Task SemExercicio_ConsultaENaoAvalia()
    {
        Designado(emExercicio: false);

        (await DecidirAsync(Consultar)).Allowed.Should().BeTrue();
        (await DecidirAsync(PermissaoSelecao.AvaliacoesAvaliar)).DenyReason!.Codigo.Should().Be(MotivoNegativa.ForaDaDesignacao);
    }

    [Fact(DisplayName = "Sem designação vigente, a permissão sozinha não basta")]
    public async Task SemDesignacao_Recusa() =>
        (await DecidirAsync(Consultar)).DenyReason!.Codigo.Should().Be(MotivoNegativa.ForaDaDesignacao);

    [Fact(DisplayName = "Quem só pode avaliar não consulta os convocados, mesmo em exercício")]
    public async Task SoAvaliar_NaoConsulta()
    {
        Designado(emExercicio: true);

        (await DecidirAsync(Consultar, concedida: PermissaoSelecao.AvaliacoesAvaliar)).DenyReason!.Codigo
            .Should().Be(MotivoNegativa.SemConcessaoAplicavel);
    }

    [Fact(DisplayName = "Quem está inscrito no processo é impedido, mesmo integrando a banca")]
    public async Task Inscrito_Impedido()
    {
        Designado(emExercicio: true);
        _inscricoes.TemInscricaoEnviadaAsync(default!, default!, default, default).ReturnsForAnyArgs(true);

        (await DecidirAsync(Consultar)).DenyReason!.Codigo.Should().Be(MotivoNegativa.ImpedidoPorInscricaoNoProcesso);
    }

    private void Designado(bool emExercicio)
    {
        _designacoes.IntegraABancaAsync(default!, default!, default, default!, default, default).ReturnsForAnyArgs(true);
        _designacoes.TemDesignacaoVigenteAsync(default!, default!, default, default!, default, default).ReturnsForAnyArgs(emExercicio);
    }

    private Task<AuthorizationDecision> DecidirAsync(PermissaoSelecao pedida, PermissaoSelecao? concedida = null)
    {
        AuthorizationDecisionService motor = new(new GrantEfetivoAplicavelCheck(), new ImpedimentoPorInscricaoCheck(_inscricoes),
            [new DesignacaoNaBancaCheck(_designacoes, TimeProvider.System), new IntegranteDaBancaCheck(_designacoes, TimeProvider.System)]);
        ResourceContext banca = AcessoAoProcesso.BancaDaFase(
            _fase, _processo, Guid.CreateVersion7(), pedida.Requisito.Sensibilidade, Guid.CreateVersion7()).Value!;
        return motor.DecidirAsync(Sujeito(concedida ?? pedida), pedida.Requisito, banca,
            AuthorizationRequestContext.From("req-1", DateTimeOffset.UtcNow, OrigemRequisicao.Api).Value!, CancellationToken.None);
    }

    private AuthorizationSubject Sujeito(PermissaoSelecao permissao) => AuthorizationSubject.From(
        UsuarioRef.From("https://idp.exemplo/realms/unifesspa", "sub-banca").Value!, "jti",
        concessoesEfetivas: [EffectiveGrant.DaConcessaoDePerfil(permissao.Codigo, EscopoDaPermissaoEfetiva.DaUnidade(_fase.UnidadeId).Value!).Value!]).Value!;
}
