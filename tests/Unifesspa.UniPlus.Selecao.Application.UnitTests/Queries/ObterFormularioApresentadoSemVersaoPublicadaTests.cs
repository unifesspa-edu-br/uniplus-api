namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.ApoioDoFormularioApresentado;

public sealed class ObterFormularioApresentadoSemVersaoPublicadaTests
{
    [Fact]
    public async Task Handle_SemVersaoPublicada_RetornaNaoEncontrado()
    {
        Guid processoId = Guid.CreateVersion7();
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        processos.ObterVersaoAtualAsync(processoId, Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);
        Result<FormularioApresentadoDoProcessoDto> resultado = await HandleAsync(processos, processoId);
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }
}
