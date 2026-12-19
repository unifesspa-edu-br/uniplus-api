namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Authorization.ValueObjects;

internal static class VerificadorQuePermiteDeTeste
{
    public static IVerificadorDeAcesso Criar()
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.AvaliarAsync(default!, default, default)
            .ReturnsForAnyArgs(chamada => Task.FromResult(Decidir(chamada.ArgAt<PermissionRequirement>(0), chamada.ArgAt<ResourceContext>(1))));
        verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default)
            .ReturnsForAnyArgs(Task.CompletedTask);
        return verificador;
    }

    private static DecisaoDeAcesso Decidir(PermissionRequirement requisito, ResourceContext resource)
    {
        EffectiveGrant concessao = EffectiveGrant.DaConcessaoDePerfil(requisito.Permissao,
            EscopoDaPermissaoEfetiva.DaUnidade(Guid.Parse("00000000-0000-0000-0000-000000000001")).Value!).Value!;
        AuthorizationSubject sujeito = AuthorizationSubject.From(
            UsuarioRef.From("https://idp.exemplo/realms/unifesspa", "pessoa-de-teste").Value!, "jti", concessoesEfetivas: [concessao]).Value!;
        AuthorizationRequestContext contexto = AuthorizationRequestContext.From("requisicao-de-teste", DateTimeOffset.UnixEpoch, OrigemRequisicao.Api).Value!;
        return DecisaoDeAcesso.Tomada(requisito, resource,
            RegistroDecisaoAcesso.De(sujeito, requisito, resource, contexto, AuthorizationDecision.Permitir(concessao)));
    }
}
