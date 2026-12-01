namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class VersaoAtualDoProcessoResolverTests
{
    [Fact]
    public async Task ResolverAsync_SemVersao_RetornaNaoEncontrado()
    {
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        Result<VersaoConfiguracao> resultado = await VersaoAtualDoProcessoResolver.ResolverAsync(Guid.CreateVersion7(), processos, default);
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    [Fact]
    public async Task ResolverAsync_ComVersao_RetornaAVersao()
    {
        Guid processoId = Guid.CreateVersion7();
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(processoId);
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        processos.ObterVersaoAtualAsync(processoId, Arg.Any<CancellationToken>()).Returns(versao);
        Result<VersaoConfiguracao> resultado = await VersaoAtualDoProcessoResolver.ResolverAsync(processoId, processos, default);
        resultado.Value.Should().BeSameAs(versao);
    }
}
