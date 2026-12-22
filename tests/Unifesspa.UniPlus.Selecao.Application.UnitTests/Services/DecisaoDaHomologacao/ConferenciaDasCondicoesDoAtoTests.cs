namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DecisaoDaHomologacao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ConferenciaDasCondicoesDoAtoTests
{
    [Fact]
    public async Task ConferirAsync_SemVersao_ConfereDesignacaoSemConsultarDependenciasDaVersao()
    {
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        IMotivoDeDecisaoDoProcessoRepository motivos = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
        IFasesIniciadasDoProcesso fases = Substitute.For<IFasesIniciadasDoProcesso>();
        IVerificadorDeAcesso acesso = Substitute.For<IVerificadorDeAcesso>();
        AtoAutorizadoDaBanca ato = CriarAto();
        ConferenciaDasCondicoesDoAto conferencia = new(new(new(processos, codecs)), null!, new(motivos), fases, acesso);

        CondicoesDoAto resultado = await conferencia.ConferirAsync(PedidoDaDecisao.De(null, Guid.Empty, [], null), ato, Guid.NewGuid(), DateTimeOffset.UtcNow, CancellationToken.None);

        resultado.Recusas.Select(r => r.Error.Code).Should().Equal(AtoDaBancaErrorCodes.ConfiguracaoMudou, AtoDaBancaErrorCodes.DesignacaoMudou);
        await acesso.Received(1).AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext>(), Arg.Any<CancellationToken>());
        await motivos.DidNotReceiveWithAnyArgs().ListarDaVersaoPublicadaAsync(default, default, default);
        await fases.DidNotReceiveWithAnyArgs().ObterInicioAsync(default, default, default);
    }
    [Fact]
    public async Task ConferirAsync_VersaoDiferente_RecusaSemConsultarDependenciasDaVersao()
    {
        CenarioDosProdutosPrevistos cenario = new();
        cenario.Cronograma([]);
        IMotivoDeDecisaoDoProcessoRepository motivos = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
        IFasesIniciadasDoProcesso fases = Substitute.For<IFasesIniciadasDoProcesso>();
        IVerificadorDeAcesso acesso = Substitute.For<IVerificadorDeAcesso>();
        ConferenciaDasCondicoesDoAto conferencia = new(new(new(cenario.Processos, cenario.Codecs)), null!, new(motivos), fases, acesso);

        CondicoesDoAto resultado = await conferencia.ConferirAsync(PedidoDaDecisao.De(null, Guid.Empty, [], null), CriarAto(), cenario.ProcessoId, CenarioDosProdutosPrevistos.Agora, CancellationToken.None);

        resultado.Recusas.Select(r => r.Error.Code).Should().Equal(AtoDaBancaErrorCodes.ConfiguracaoMudou, AtoDaBancaErrorCodes.DesignacaoMudou);
        resultado.Recusas[0].Field.Should().BeNull();
        await motivos.DidNotReceiveWithAnyArgs().ListarDaVersaoPublicadaAsync(default, default, default);
        await fases.DidNotReceiveWithAnyArgs().ObterInicioAsync(default, default, default);
        await acesso.Received(1).AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConferirAsync_FalhaNaLeituraDaConfiguracao_RecusaSemCampo()
    {
        CenarioDosProdutosPrevistos cenario = new();
        cenario.Cronograma([]);
        cenario.Codecs.LeAVersao(CenarioDosProdutosPrevistos.Versao).Returns(false);
        IMotivoDeDecisaoDoProcessoRepository motivos = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
        IFasesIniciadasDoProcesso fases = Substitute.For<IFasesIniciadasDoProcesso>();
        IVerificadorDeAcesso acesso = Substitute.For<IVerificadorDeAcesso>();
        ConferenciaDasCondicoesDoAto conferencia = new(new(new(cenario.Processos, cenario.Codecs)), null!, new(motivos), fases, acesso);

        CondicoesDoAto resultado = await conferencia.ConferirAsync(PedidoDaDecisao.De(null, Guid.Empty, [], null), CriarAto(), cenario.ProcessoId, CenarioDosProdutosPrevistos.Agora, CancellationToken.None);

        resultado.Recusas.Select(r => r.Error.Code).Should().Equal(AtoDaBancaErrorCodes.ConfiguracaoMudou, AtoDaBancaErrorCodes.DesignacaoMudou);
        resultado.Recusas[0].Field.Should().BeNull();
        await motivos.DidNotReceiveWithAnyArgs().ListarDaVersaoPublicadaAsync(default, default, default);
        await fases.DidNotReceiveWithAnyArgs().ObterInicioAsync(default, default, default);
    }
    private static AtoAutorizadoDaBanca CriarAto()
    {
        Guid fase = Guid.NewGuid();
        Guid versao = Guid.NewGuid();
        return new(versao, new UnidadeDaFase(fase, Guid.NewGuid()), Guid.NewGuid(),
            VinculosDaBanca.From(fase, Guid.NewGuid(), null, versao).Value!);
    }
}
