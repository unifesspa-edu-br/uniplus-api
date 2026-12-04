namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authorization;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Middleware;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class PermissoesEfetivasHttpTests
{
    private static readonly DateTimeOffset Agora = DateTimeOffset.UnixEpoch.AddDays(10);
    private static readonly string Codigo = CatalogoDePermissoes<PermissaoAutorizacao>.Obter(PermissaoAutorizacao.PerfisManter).Codigo;

    [Theory]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, false, true)]
    [InlineData(false, false, false, true)]
    [InlineData(false, false, true, false)]
    public async Task Obter_ConformePendenciaEValidade_ListaApenasPermissoesQueAutorizam(
        bool pendente, bool temOutraEmDia, bool expirada, bool esperada)
    {
        List<EffectiveGrant> concessoes = [Concessao(pendente, expirada)];
        if (temOutraEmDia)
        {
            concessoes.Add(Concessao(false, false));
        }
        IReadOnlyList<DefinicaoDePermissao>? resultado = await Servico(concessoes).ObterAsync();
        resultado.Should().NotBeNull();
        resultado!.Any(d => d.Codigo == Codigo).Should().Be(esperada);
    }

    private static PermissoesEfetivasHttp Servico(List<EffectiveGrant> concessoes)
    {
        AuthorizationSubject sujeito = AuthorizationSubject.From(UsuarioRef.From("https://idp.exemplo", "conta-opaca").Value!,
            "jti-teste", concessoesEfetivas: concessoes).Value!;
        IAuthorizationSubjectResolver resolver = Substitute.For<IAuthorizationSubjectResolver>();
        resolver.ResolveAsync(default!, default!, default).ReturnsForAnyArgs(Result<AuthorizationSubject>.Success(sujeito));
        IFonteDeCatalogo fonte = Substitute.For<IFonteDeCatalogo>();
        fonte.TipoDoEnum.Returns(typeof(PermissaoAutorizacao));
        fonte.Definicoes().Returns(CatalogoDePermissoes<PermissaoAutorizacao>.Todas());
        ICorrelationIdAccessor correlacao = Substitute.For<ICorrelationIdAccessor>();
        correlacao.CorrelationId.Returns("requisicao-teste");
        return new PermissoesEfetivasHttp(Substitute.For<IUserContext>(), resolver, new CatalogoDaAplicacao([fonte]),
            Substitute.For<IHttpContextAccessor>(), correlacao, new RelogioFixo());
    }

    private static EffectiveGrant Concessao(bool pendente, bool expirada)
    {
        ConcessaoAtiva gravada = new(Guid.CreateVersion7(), Guid.CreateVersion7(), null, "Perfil", null, true, expirada ? Agora : null, [Codigo])
        {
            AguardaAceiteDoTermo = pendente,
        };
        return EffectiveGrant.DaConcessao(Codigo, gravada).Value!;
    }

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Agora;
    }
}
