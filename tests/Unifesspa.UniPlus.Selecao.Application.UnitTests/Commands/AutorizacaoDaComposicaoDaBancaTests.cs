namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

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
        Cenario c = new();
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

    private static async Task ConferirBuscaDaComposicaoAsync(Cenario c, string operacao, int chamadas)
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
        Cenario c = new();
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
        Cenario c = new();
        (await c.Executar("incluir", null)).Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await c.Acesso.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default!, default);
        await c.Repositorio.DidNotReceiveWithAnyArgs().ObterParaAlterarComposicaoEmMontagemAsync(default, default, default, default, default);
    }

    [Fact]
    public async Task Retirar_RepositorioSemComposicao_RetornaNaoEncontradoSemAlterarNada()
    {
        Cenario c = new();
        c.PermitirNaFase();
        (await c.Executar("retirar", null)).Should().Be(ComposicaoDaBancaErrorCodes.DesignacaoNaoEncontrada);
        await c.Repositorio.Received(1).ObterParaAlterarComposicaoEmMontagemAsync(c.Processo, c.Fase, null, c.Banca, Arg.Any<CancellationToken>());
        c.Repositorio.DidNotReceiveWithAnyArgs().Remover(default!);
        await c.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Retirar_DesignacaoInexistenteNaBanca_PreservaARecusaDeNaoEncontrado()
    {
        Cenario c = new();
        c.PermitirNaFase();
        c.Repositorio.ObterParaAlterarComposicaoEmMontagemAsync(c.Processo, c.Fase, null, c.Banca, Arg.Any<CancellationToken>())
            .Returns(new ComposicaoDaBanca(c.Banca, [], []));
        Result resultado = await c.Retirar(null);
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ComposicaoDaBancaErrorCodes.DesignacaoNaoEncontrada);
        resultado.Errors[0].Field.Should().BeNull();
        c.Repositorio.DidNotReceiveWithAnyArgs().Remover(default!);
        await c.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    private static string NaoEncontradoDa(string operacao) =>
        operacao is "retirar" or "revogar" ? ComposicaoDaBancaErrorCodes.DesignacaoNaoEncontrada : ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada;

    private sealed class Cenario
    {
        public Guid Processo { get; } = Guid.NewGuid();
        public Guid Fase { get; } = Guid.NewGuid();
        public Guid Etapa { get; } = Guid.NewGuid();
        public Guid Banca { get; } = Guid.NewGuid();
        public Guid Unidade { get; } = Guid.NewGuid();
        public Guid Designacao { get; } = Guid.NewGuid();
        public IUnidadeDaFaseNaVersaoVigente Fases { get; } = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();
        public IVerificadorDeAcesso Acesso { get; } = Substitute.For<IVerificadorDeAcesso>();
        public IComposicaoDaBancaRepository Repositorio { get; } = Substitute.For<IComposicaoDaBancaRepository>();
        public IUnitOfWork UnidadeDeTrabalho { get; } = Substitute.For<IUnitOfWork>();
        private IntegrantesNaComposicaoHandler Integrantes => new(Acesso, Fases, Repositorio, Substitute.For<IInscricaoDoSujeitoNoProcesso>(), UnidadeDeTrabalho);

        public void PermitirNaFase()
        {
            Fases.DaFaseAsync(Processo, Fase, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(Fase, Unidade));
            Acesso.ExigirAsync(default!, default!, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        }

        public Task<Result> Retirar(Guid? etapa) => Integrantes.Handle(new RetirarIntegranteDaComposicaoCommand(Processo, Fase, etapa, Banca, Designacao), CancellationToken.None);

        public async Task<string?> Executar(string operacao, Guid? etapa)
        {
            if (operacao == "incluir")
            {
                Result<Guid> resultado = await Integrantes.Handle(new IncluirIntegranteNaComposicaoCommand(Processo, Fase, etapa, Banca, "emissor", "conta", null,
                    TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, DateTimeOffset.UtcNow, null), CancellationToken.None);
                return resultado.Error?.Code;
            }
            if (operacao == "retirar") { return (await Retirar(etapa)).Error?.Code; }
            if (operacao == "obter")
            {
                return (await ObterComposicaoDaBancaQueryHandler.Handle(new(Processo, Fase, etapa, Banca), Acesso, Fases,
                    Repositorio, TimeProvider.System, CancellationToken.None)).Error?.Code;
            }
            return (await new RevogacaoDaDesignacaoNaBancaHandler(Acesso, Fases, Repositorio, Substitute.For<IUserContext>(), TimeProvider.System, UnidadeDeTrabalho)
                .Handle(new(Processo, Fase, etapa, Banca, Designacao), CancellationToken.None)).Error?.Code;
        }
    }
}
