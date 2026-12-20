namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DesignacaoSobTravaTests
{
    [Theory]
    [InlineData(ResultadoDoAcesso.Permitido, true)]
    [InlineData(ResultadoDoAcesso.Negado, false)]
    [InlineData(ResultadoDoAcesso.Impedido, false)]
    public async Task ConferirAsync_DecisaoDeAcesso_RetornaSePermitida(ResultadoDoAcesso decisao, bool esperado)
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(c => DecisaoDeAcessoDeTeste.Tomada(decisao, c.Arg<PermissionRequirement>(), c.Arg<ResourceContext?>()));

        bool resultado = await DesignacaoSobTrava.ConferirAsync(verificador, CriarAto(), Guid.NewGuid(), PermissaoSelecao.NotasEnemResolverConflito.Requisito, CancellationToken.None);

        resultado.Should().Be(esperado);
        await verificador.Received(1).AvaliarAsync(PermissaoSelecao.NotasEnemResolverConflito.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
        await verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
        await verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
        await verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Fact]
    public async Task ConferirAsync_RecursoInvalido_RetornaFalsoSemAvaliar()
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();

        bool resultado = await DesignacaoSobTrava.ConferirAsync(verificador, CriarAto(), Guid.Empty, PermissaoSelecao.NotasEnemResolverConflito.Requisito, CancellationToken.None);

        resultado.Should().BeFalse();
        await verificador.DidNotReceiveWithAnyArgs().AvaliarAsync(default!, default, default);
        await verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
        await verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }

    private static AtoAutorizadoDaBanca CriarAto()
    {
        Guid fase = Guid.NewGuid();
        Guid versao = Guid.NewGuid();
        return new(versao, new UnidadeDaFase(fase, Guid.NewGuid()), Guid.NewGuid(),
            VinculosDaBanca.From(fase, Guid.NewGuid(), null, versao).Value!);
    }
}
