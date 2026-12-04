namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authorization;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Authorization.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;

using static Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authorization.VerificadorDeAcessoHttpTests;

public sealed class AceitePendenteNoVerificadorTests
{
    private readonly IAuthorizationDecisionService _decisao = Substitute.For<IAuthorizationDecisionService>();
    private readonly IRegistroOperacionalRestrito _registro = Substitute.For<IRegistroOperacionalRestrito>();

    [Fact]
    public async Task AvaliarEmAlgumaUnidade_GlobalPendente_NegaERegistraExigenciaDeUnidade()
    {
        ConfigurarPendencia();
        VerificadorDeAcessoHttp verificador = Verificador(_decisao, _registro, Sujeito(Concessao(false)));
        IReadOnlyList<DecisaoDeAcesso> decisoes = await verificador.AvaliarEmAlgumaUnidadeAsync(RequisitoPessoal());
        DecisaoDeAcesso decisao = decisoes.Should().ContainSingle().Subject;
        decisao.Resultado.Should().Be(ResultadoDoAcesso.Negado);
        ((DecisaoNegada)decisao).Registro.MotivoNegativa.Should().Be("concessao_em_unidade_exigida");
        await verificador.RegistrarDesfechoAsync(decisoes.ToArray(), IntencaoDoRegistro.Pedido);
        await _registro.Received(1).RegistrarAsync(
            Arg.Is<IReadOnlyList<RegistroDecisaoAcesso>>(l => l.Count == 1 && l[0].MotivoNegativa == "concessao_em_unidade_exigida"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AvaliarEmAlgumaUnidade_ConcessaoNaUnidadePendente_PreservaPendenciaEUnidade()
    {
        ConfigurarPendencia();
        EffectiveGrant concessao = Concessao(true);
        VerificadorDeAcessoHttp verificador = Verificador(_decisao, _registro, Sujeito(concessao));
        IReadOnlyList<DecisaoDeAcesso> decisoes = await verificador.AvaliarEmAlgumaUnidadeAsync(RequisitoPessoal());
        DecisaoNegada decisao = decisoes.Should().ContainSingle().Which.Should().BeOfType<DecisaoNegada>().Subject;
        decisao.Resultado.Should().Be(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente);
        decisao.Registro.UnidadeProprietariaId.Should().Be(concessao.Escopo.UnidadeId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Filtro_GlobalPendenteNaAlternativa_RespondeConformePrincipal(bool principalPendente)
    {
        EffectiveGrant global = Concessao(false, "autorizacao:pedidos:aprovar-funcional");
        _decisao.DecidirAsync(default!, default!, default!, default!, default).ReturnsForAnyArgs(chamada =>
            AuthorizationDecision.Negar(chamada.ArgAt<PermissionRequirement>(1).Permissao == global.PermissaoCodigo || principalPendente
                ? MotivoNegativa.AceiteDoTermoDeConfidencialidadePendente : MotivoNegativa.SemConcessaoAplicavel));
        AuthorizationFilterContext contexto = await FiltrarAsync(Verificador(_decisao, _registro, Sujeito(global)),
            new ExigePermissaoAttribute<PermissaoAutorizacao>(PermissaoAutorizacao.ConcessoesAdministrar) { OuEmAlgumaUnidade = PermissaoAutorizacao.PedidosAprovarFuncional });
        if (principalPendente)
        {
            contexto.Result.Should().BeOfType<RespostaDeAceiteDoTermoPendente>();
        }
        else
        {
            contexto.Result.Should().BeOfType<ForbidResult>();
        }
    }

    private void ConfigurarPendencia() => _decisao.DecidirAsync(default!, default!, default!, default!, default)
        .ReturnsForAnyArgs(AuthorizationDecision.Negar(MotivoNegativa.AceiteDoTermoDeConfidencialidadePendente));

    private static EffectiveGrant Concessao(bool unidade, string permissao = "selecao:inscricoes:consultar")
    {
        ConcessaoAtiva gravada = new(Guid.CreateVersion7(), Guid.CreateVersion7(), null, "Perfil", unidade ? Guid.CreateVersion7() : null, !unidade, null, [permissao])
        {
            AguardaAceiteDoTermo = true,
        };
        return EffectiveGrant.DaConcessao(permissao, gravada).Value!;
    }
}
