namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.ListasDeConferencia;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ListasDeConferencia;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class AtualizarListaDeConferenciaCommandHandlerTests
{
    [Fact]
    public async Task Handle_ListaInexistenteECorpoInvalido_AcumulaRecusasSemGravar()
    {
        IListaDeConferenciaRepository repositorio = Substitute.For<IListaDeConferenciaRepository>();
        IDadoCandidatoRepository dados = Substitute.For<IDadoCandidatoRepository>();
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
        AtualizarListaDeConferenciaCommand comando = new(Guid.NewGuid(), "", null, []);
        Result resultado = await AtualizarListaDeConferenciaCommandHandler.Handle(comando, repositorio, dados, unitOfWork, CancellationToken.None);
        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(ListaDeConferenciaErrorCodes.NomeObrigatorio, ListaDeConferenciaErrorCodes.NaoEncontrada);
        await unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
