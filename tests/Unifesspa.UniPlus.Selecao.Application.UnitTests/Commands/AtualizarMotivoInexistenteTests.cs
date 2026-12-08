namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class AtualizarMotivoInexistenteTests
{
    [Fact]
    public async Task Atualizar_MotivoInexistenteEDescricaoInvalida_AcumulaAviso()
    {
        IMotivoDeDecisaoRepository repository = Substitute.For<IMotivoDeDecisaoRepository>();
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
        Result resultado = await AtualizarMotivoDeDecisaoCommandHandler.Handle(
            new AtualizarMotivoDeDecisaoCommand(Guid.Empty, new string('a', 501) + '\0'), repository, unitOfWork, CancellationToken.None);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("descricao", MotivoDeDecisaoErrorCodes.DescricaoCaractereInvalido),
            ("descricao", MotivoDeDecisaoErrorCodes.DescricaoTamanho),
            (null, MotivoDeDecisaoErrorCodes.NaoEncontrado));
        await unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Atualizar_MotivoInexistenteEDescricaoValida_RetornaSomenteAviso()
    {
        Result resultado = await AtualizarMotivoDeDecisaoCommandHandler.Handle(
            new AtualizarMotivoDeDecisaoCommand(Guid.Empty, "Descrição válida"), Substitute.For<IMotivoDeDecisaoRepository>(),
            Substitute.For<IUnitOfWork>(), CancellationToken.None);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal((null, MotivoDeDecisaoErrorCodes.NaoEncontrado));
    }
}
