namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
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
        Cenario c = new(Guid.Empty);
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
        Cenario c = new();
        c.PermitirNaFase();

        await c.Executar(operacao, null);

        await c.Acesso.Received(1).ExigirAsync(operacao == "obter" ? PermissaoSelecao.BancasConsultar.Requisito : PermissaoSelecao.BancasDesignar.Requisito,
            Arg.Is<ResourceContext>(r => r.UnidadeProprietariaId == c.Unidade && r.ResourceTipo == ResourceTiposSelecao.BancaDaFase && r.ResourceId == c.Banca),
            Arg.Any<CancellationToken>());
    }

    private static string NaoEncontradoDa(string operacao) => operacao switch
    {
        "retirar" or "revogar" => ComposicaoDaBancaErrorCodes.DesignacaoNaoEncontrada,
        "antecipar" => ComposicaoDaBancaErrorCodes.SubstituicaoNaoEncontrada,
        _ => ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada,
    };

    private sealed class Cenario(Guid? banca = null)
    {
        public Guid Processo { get; } = Guid.NewGuid();
        public Guid Fase { get; } = Guid.NewGuid();
        public Guid Etapa { get; } = Guid.NewGuid();
        public Guid Banca { get; } = banca ?? Guid.NewGuid();
        public Guid Unidade { get; } = Guid.NewGuid();
        public Guid Designacao { get; } = Guid.NewGuid();
        public IUnidadeDasBancasNaVersaoVigente Fases { get; } = Substitute.For<IUnidadeDasBancasNaVersaoVigente>();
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

        public Task<string?> Executar(string operacao, Guid? etapa) => operacao switch
        {
            "incluir" => Incluir(etapa),
            "retirar" => CodigoDe(Retirar(etapa)),
            "obter" => Obter(etapa),
            "confirmar" => CodigoDe(Confirmar(etapa)),
            "substituir" => Substituir(etapa),
            "revogar" => CodigoDe(Revogar(etapa)),
            "antecipar" => CodigoDe(Antecipar(etapa)),
            _ => throw new ArgumentOutOfRangeException(nameof(operacao), operacao, null),
        };

        private static async Task<string?> CodigoDe(Task<Result> resultado) => (await resultado).Error?.Code;

        private async Task<string?> Incluir(Guid? etapa) =>
            (await Integrantes.Handle(new IncluirIntegranteNaComposicaoCommand(Processo, Fase, etapa, Banca, "emissor", "conta", null,
                TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, DateTimeOffset.UtcNow, null), CancellationToken.None)).Error?.Code;

        private async Task<string?> Obter(Guid? etapa) =>
            (await ObterComposicaoDaBancaQueryHandler.Handle(new(Processo, Fase, etapa, Banca), Acesso, Fases,
                Repositorio, TimeProvider.System, CancellationToken.None)).Error?.Code;

        private Task<Result> Revogar(Guid? etapa) =>
            new RevogacaoDaDesignacaoNaBancaHandler(Acesso, Fases, Repositorio, Substitute.For<IUserContext>(), TimeProvider.System, UnidadeDeTrabalho)
                .Handle(new(Processo, Fase, etapa, Banca, Designacao), CancellationToken.None);

        private Task<Result> Antecipar(Guid? etapa) =>
            new AntecipacaoDoFimDaSubstituicaoHandler(Acesso, Fases, Repositorio, TimeProvider.System, UnidadeDeTrabalho)
                .Handle(new(Processo, Fase, etapa, Banca, Guid.NewGuid()), CancellationToken.None);

        private Task<Result> Confirmar(Guid? etapa) =>
            new ConfirmacaoDaComposicaoHandler(Acesso, Fases, Repositorio, Bloqueio(), LeituraDaDesignacaoSemDados(), AutoriaSemUsuario(), UnidadeDeTrabalho)
                .Handle(new(Processo, Fase, etapa, Banca, "portaria 01/2026"), CancellationToken.None);

        private async Task<string?> Substituir(Guid? etapa)
        {
            AutoriaDoAto autoria = AutoriaSemUsuario();
            ICifradorDeTextoSensivel cifrador = Substitute.For<ICifradorDeTextoSensivel>();
            AtuacoesDaSubstitutaNasBancas atuacoes = new(Substitute.For<IAtuacoesDaPessoaNasBancas>(), LeituraDaDesignacaoSemDados());
            RegistroDaSubstituicaoNaBancaHandler handler = new(Acesso, Fases, Repositorio, Bloqueio(),
                new SubstituicaoComDesignacaoExistente(atuacoes, cifrador, autoria),
                new SubstituicaoComSuplenteDaPortaria(Repositorio, LeituraDaDesignacaoSemDados(), autoria, cifrador), UnidadeDeTrabalho);
            DateTimeOffset inicio = DateTimeOffset.UtcNow;
            return (await handler.Handle(new RegistrarSubstituicaoNaBancaCommand(Processo, Fase, etapa, Banca, Designacao,
                new SubstitutaIndicada(Guid.NewGuid(), null), new DadosDaSubstituicao(inicio, inicio.AddDays(5), "motivo fictício")), CancellationToken.None)).Error?.Code;
        }

        private BloqueioDasBancasParalelas Bloqueio() => new(LeituraDaDesignacaoSemDados(), Repositorio);

        private static AutoriaDoAto AutoriaSemUsuario() => new(Substitute.For<IUserContext>(), TimeProvider.System);

        private static LeituraDaDesignacao LeituraDaDesignacaoSemDados() => new(Substitute.For<IProcessoSeletivoRepository>(),
            Substitute.For<IRegistroCodecsEnvelope>(), Substitute.For<IInscricaoDoSujeitoNoProcesso>(), Substitute.For<IAtuacoesDaPessoaNasBancas>(),
            Substitute.For<ICadastroDaBancaRepository>());
    }
}
