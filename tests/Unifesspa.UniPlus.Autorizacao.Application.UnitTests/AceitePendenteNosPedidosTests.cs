namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AceitePendenteNosPedidosTests
{
    [Theory]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(ResultadoDoAcesso.Negado, PedidoErrorCodes.SemPermissao)]
    public async Task Negar_SemPermissao_DevolveRecusaCorrespondente(ResultadoDoAcesso resultado, string codigo)
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada =>
            Task.FromResult(DecisaoDeAcessoDeTeste.Tomada(resultado, chamada.ArgAt<PermissionRequirement>(0))));
        PreparoDaDecisao preparo = new(Substitute.For<IPedidoDeConcessaoRepository>(), Substitute.For<IConcessaoRepository>(),
            verificador, new CatalogoDaAplicacao([]), CriarAcesso(resultado, resultado), DoublesDaInstalacao.Executor);

        Result<PreparoDaDecisao> recusa = await preparo.NegarAsync(Guid.Empty, CancellationToken.None);

        recusa.Error!.Code.Should().Be(codigo);
    }

    [Theory]
    [InlineData(FilaDePedidos.Gestor, ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(FilaDePedidos.ProtecaoDeDados, ResultadoDoAcesso.Permitido)]
    [InlineData(FilaDePedidos.Todos, ResultadoDoAcesso.Permitido)]
    public void DesfechoDaFila_ConsideraSomentePermissoesDaFila(FilaDePedidos fila, ResultadoDoAcesso esperado)
    {
        AcessoDoAprovador acesso = CriarAcesso(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ResultadoDoAcesso.Permitido);

        acesso.DesfechoDaFila(fila).Should().Be(esperado);
    }

    private static AcessoDoAprovador CriarAcesso(ResultadoDoAcesso primeiro, ResultadoDoAcesso segundo)
    {
        PermissionRequirement requisito = CatalogoDePermissoes<PermissaoAutorizacao>.Obter(PermissaoAutorizacao.PedidosConsultar).Requisito;
        return new AcessoDoAprovador(DecisaoDeAcessoDeTeste.Tomada(primeiro, requisito), DecisaoDeAcessoDeTeste.Tomada(segundo, requisito), null, null);
    }
}
