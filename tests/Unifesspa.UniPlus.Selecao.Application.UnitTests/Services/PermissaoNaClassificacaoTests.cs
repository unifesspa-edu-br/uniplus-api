namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Authorization.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>As permissões exigidas no item do edital que decide a classificação, decididas pelo avaliador real na unidade da fase.</summary>
public sealed class PermissaoNaClassificacaoTests
{
    private readonly UnidadeDaFase _fase = new(Guid.CreateVersion7(), Guid.CreateVersion7());
    private readonly Guid _processo = Guid.CreateVersion7();

    [Fact(DisplayName = "A publicação de documentos da fase é concedida a quem tem a concessão na unidade da fase")]
    public async Task PublicarDocumentosDaFase_ConcessaoNaUnidadeDaFase_Concede()
    {
        AuthorizationDecision decisao = await DecidirAsync(_fase.UnidadeId);

        decisao.Allowed.Should().BeTrue();
    }

    [Fact(DisplayName = "Com a concessão só em outra unidade, a publicação de documentos da fase é negada")]
    public async Task PublicarDocumentosDaFase_ConcessaoEmOutraUnidade_Nega()
    {
        AuthorizationDecision decisao = await DecidirAsync(Guid.CreateVersion7());

        decisao.DenyReason!.Codigo.Should().Be(MotivoNegativa.SemConcessaoAplicavel);
    }

    [Theory(DisplayName = "O acesso concedido no item da classificação trata dado pessoal e entra no registro")]
    [InlineData(PermissaoSelecao.ClassificacaoConsultar)]
    [InlineData(PermissaoSelecao.ClassificacaoCalcular)]
    [InlineData(PermissaoSelecao.DocumentosDaFasePublicar)]
    public void Permissao_NoItemDaClassificacao_SensibilidadeEfetivaPessoal(PermissaoSelecao permissao) =>
        RegistroDecisaoAcesso.SensibilidadeEfetiva(permissao.Requisito, AcessoAoProcesso.ResourceDaClassificacao(_fase, _processo))
            .Should().Be(ClassificacaoDeProtecao.Pessoal);

    private Task<AuthorizationDecision> DecidirAsync(Guid unidadeDaConcessao) =>
        Avaliador().DecidirAsync(
            Sujeito(unidadeDaConcessao),
            PermissaoSelecao.DocumentosDaFasePublicar.Requisito,
            AcessoAoProcesso.ResourceDaClassificacao(_fase, _processo),
            Requisicao(),
            CancellationToken.None);

    private static AuthorizationRequestContext Requisicao() =>
        AuthorizationRequestContext.From("req-1", DateTimeOffset.UtcNow, OrigemRequisicao.Api).Value!;

    private static AuthorizationSubject Sujeito(Guid unidadeDaConcessao)
    {
        EffectiveGrant concessao = EffectiveGrant.DaConcessaoDePerfil(
            PermissaoSelecao.DocumentosDaFasePublicar.Codigo, EscopoDaPermissaoEfetiva.DaUnidade(unidadeDaConcessao).Value!).Value!;

        return AuthorizationSubject.From(
            UsuarioRef.From("https://idp.exemplo/realms/unifesspa", "sub-da-fase").Value!, "jti", concessoesEfetivas: [concessao]).Value!;
    }

    private static AuthorizationDecisionService Avaliador() => new(
        new GrantEfetivoAplicavelCheck(), new ImpedimentoPorInscricaoCheck(Substitute.For<IInscricaoDoSujeitoNoProcesso>()), []);
}
