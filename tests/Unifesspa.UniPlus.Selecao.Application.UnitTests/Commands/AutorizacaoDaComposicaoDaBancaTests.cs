namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas.CenarioDasOperacoesDaComposicao;

public sealed class AutorizacaoDaComposicaoDaBancaTests
{
    [Theory]
    [InlineData("incluir", false)]
    [InlineData("incluir", true)]
    [InlineData("retirar", false)]
    [InlineData("retirar", true)]
    [InlineData("obter", false)]
    [InlineData("obter", true)]
    [InlineData("revogar", false)]
    [InlineData("revogar", true)]
    public async Task Operacao_NaEtapa_UsaUnidadeDaEtapaEConsultaSomenteQuandoPermitido(string operacao, bool permitido)
    {
        CenarioDasOperacoesDaComposicao c = new();
        c.Fases.DaEtapaAsync(c.Processo, c.Etapa, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(c.Fase, c.Unidade));
        c.Acesso.ExigirAsync(default!, default!, default).ReturnsForAnyArgs(permitido ? ResultadoDoAcesso.Permitido : ResultadoDoAcesso.Negado);

        string? codigo = await c.Executar(operacao, c.Etapa);

        codigo.Should().Be(NaoEncontradoDa(operacao));
        await c.Fases.Received(1).DaEtapaAsync(c.Processo, c.Etapa, Arg.Any<CancellationToken>());
        await c.Fases.DidNotReceiveWithAnyArgs().DaFaseAsync(default, default, default);
        await c.Acesso.Received(1).ExigirAsync(operacao == "obter" ? PermissaoSelecao.BancasConsultar.Requisito : PermissaoSelecao.BancasDesignar.Requisito,
            Arg.Is<ResourceContext>(r => r.UnidadeProprietariaId == c.Unidade && r.ResourceTipo == ResourceTiposSelecao.BancaDaFase && r.ResourceId == c.Banca),
            Arg.Any<CancellationToken>());
        await ConferirBuscaDaComposicaoAsync(c, operacao, permitido ? 1 : 0);
    }

    private static async Task ConferirBuscaDaComposicaoAsync(CenarioDasOperacoesDaComposicao c, string operacao, int chamadas)
    {
        if (operacao == "obter")
            await c.Repositorio.Received(chamadas).ObterParaLeituraAsync(c.Processo, c.Fase, c.Etapa, c.Banca, Arg.Any<CancellationToken>());
        else if (operacao == "revogar")
            await c.Repositorio.Received(chamadas).ObterParaAlterarDesignacoesESubstituicoesAsync(c.Processo, c.Fase, c.Etapa, c.Banca, Arg.Any<CancellationToken>());
        else
            await c.Repositorio.Received(chamadas).ObterParaAlterarComposicaoEmMontagemAsync(c.Processo, c.Fase, c.Etapa, c.Banca, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("incluir")]
    [InlineData("retirar")]
    [InlineData("obter")]
    public async Task Operacao_PermissaoEmOutraUnidade_NaoConsultaComposicao(string operacao)
    {
        CenarioDasOperacoesDaComposicao c = new();
        Guid outraUnidade = Guid.NewGuid();
        c.Fases.DaFaseAsync(c.Processo, c.Fase, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(c.Fase, c.Unidade));
        c.Acesso.ExigirAsync(default!, default!, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        c.Acesso.ExigirAsync(Arg.Any<PermissionRequirement>(),
            Arg.Is<ResourceContext>(r => r.UnidadeProprietariaId == outraUnidade), Arg.Any<CancellationToken>()).Returns(ResultadoDoAcesso.Permitido);

        (await c.Executar(operacao, null)).Should().Be(NaoEncontradoDa(operacao));
        await c.Acesso.Received(1).ExigirAsync(operacao == "obter" ? PermissaoSelecao.BancasConsultar.Requisito : PermissaoSelecao.BancasDesignar.Requisito,
            Arg.Is<ResourceContext>(r => r.UnidadeProprietariaId == c.Unidade), Arg.Any<CancellationToken>());
        await c.Repositorio.DidNotReceiveWithAnyArgs().ObterParaAlterarComposicaoEmMontagemAsync(default, default, default, default, default);
    }

    [Fact]
    public async Task Incluir_FaseNaoResolvida_NaoConsultaBancaNemVerificador()
    {
        CenarioDasOperacoesDaComposicao c = new();
        (await c.Executar("incluir", null)).Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await c.Acesso.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default!, default);
        await c.Repositorio.DidNotReceiveWithAnyArgs().ObterParaAlterarComposicaoEmMontagemAsync(default, default, default, default, default);
    }

    [Fact]
    public async Task Retirar_RepositorioSemComposicao_RetornaNaoEncontradoSemAlterarNada()
    {
        CenarioDasOperacoesDaComposicao c = new();
        c.PermitirNaFase();
        (await c.Executar("retirar", null)).Should().Be(ComposicaoDaBancaErrorCodes.DesignacaoNaoEncontrada);
        await c.Repositorio.Received(1).ObterParaAlterarComposicaoEmMontagemAsync(c.Processo, c.Fase, null, c.Banca, Arg.Any<CancellationToken>());
        c.Repositorio.DidNotReceiveWithAnyArgs().Remover(default!);
        await c.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Retirar_DesignacaoInexistenteNaBanca_PreservaARecusaDeNaoEncontrado()
    {
        CenarioDasOperacoesDaComposicao c = new();
        c.PermitirNaFase();
        c.Repositorio.ObterParaAlterarComposicaoEmMontagemAsync(c.Processo, c.Fase, null, c.Banca, Arg.Any<CancellationToken>())
            .Returns(new ComposicaoDaBanca(c.Banca, [], []));
        Result resultado = await c.Retirar(null);
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ComposicaoDaBancaErrorCodes.DesignacaoNaoEncontrada);
        resultado.Errors[0].Field.Should().BeNull();
        c.Repositorio.DidNotReceiveWithAnyArgs().Remover(default!);
        await c.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Theory]
    [InlineData("obter")]
    [InlineData("incluir")]
    [InlineData("retirar")]
    [InlineData("confirmar")]
    [InlineData("substituir")]
    [InlineData("revogar")]
    [InlineData("antecipar")]
    public async Task Operacao_ComBancaVazia_NaoConsultaVerificadorNemComposicao(string operacao)
    {
        CenarioDasOperacoesDaComposicao c = new(Guid.Empty);
        c.PermitirNaFase();

        (await c.Executar(operacao, null)).Should().Be(NaoEncontradoDa(operacao));
        await c.Acesso.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
        c.Acesso.ReceivedCalls().Should().BeEmpty();
        c.Repositorio.ReceivedCalls().Should().BeEmpty();
    }

    [Theory]
    [InlineData("obter")]
    [InlineData("incluir")]
    [InlineData("retirar")]
    [InlineData("confirmar")]
    [InlineData("substituir")]
    [InlineData("revogar")]
    [InlineData("antecipar")]
    public async Task Operacao_ComBancaEPermissaoNaUnidade_ConsultaVerificadorSobreABancaDaFase(string operacao)
    {
        CenarioDasOperacoesDaComposicao c = new();
        c.PermitirNaFase();

        await c.Executar(operacao, null);

        await c.Acesso.Received(1).ExigirAsync(operacao == "obter" ? PermissaoSelecao.BancasConsultar.Requisito : PermissaoSelecao.BancasDesignar.Requisito,
            Arg.Is<ResourceContext>(r => r.UnidadeProprietariaId == c.Unidade && r.ResourceTipo == ResourceTiposSelecao.BancaDaFase && r.ResourceId == c.Banca),
            Arg.Any<CancellationToken>());
    }
}
