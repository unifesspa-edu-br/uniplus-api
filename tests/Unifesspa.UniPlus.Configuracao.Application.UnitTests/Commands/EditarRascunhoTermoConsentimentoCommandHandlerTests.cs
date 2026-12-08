namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TermosConsentimento;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class EditarRascunhoTermoConsentimentoCommandHandlerTests
{
    private readonly ITermoConsentimentoRepository _repository = Substitute.For<ITermoConsentimentoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static TermoConsentimento TermoExistente() =>
        TermoConsentimento.Criar("Termo LGPD", "Texto", "Lei 13.709/2018").Value!;

    [Fact(DisplayName = "Edita o rascunho de um termo existente e persiste")]
    public async Task Handle_TermoExistente_EditaEPersiste()
    {
        TermoConsentimento termo = TermoExistente();
        _repository.ObterPorIdAsync(termo.Id, Arg.Any<CancellationToken>()).Returns(termo);

        EditarRascunhoTermoConsentimentoCommand comando = new(
            termo.Id, "Novo texto", "Nova base legal");

        Result resultado = await EditarRascunhoTermoConsentimentoCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        termo.TextoRascunho.Should().Be("Novo texto");
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Conflito de concorrência (xmin) descarta o rastreamento antes de devolver 409")]
    public async Task Handle_ConcorrenciaOtimista_DescartaRastreamentoERetornaConflito()
    {
        TermoConsentimento termo = TermoExistente();
        _repository.ObterPorIdAsync(termo.Id, Arg.Any<CancellationToken>()).Returns(termo);
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateConcurrencyException("conflito sintético de teste"));

        EditarRascunhoTermoConsentimentoCommand comando = new(termo.Id, "Texto", "Base legal");

        Result resultado = await EditarRascunhoTermoConsentimentoCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TermoConsentimentoErrorCodes.ConflitoDeConcorrencia);
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Termo inexistente falha sem persistir")]
    public async Task Handle_TermoInexistente_RetornaErroSemPersistir()
    {
        Guid id = Guid.CreateVersion7();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((TermoConsentimento?)null);

        EditarRascunhoTermoConsentimentoCommand comando = new(id, "Texto", "Base legal");

        Result resultado = await EditarRascunhoTermoConsentimentoCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TermoConsentimentoErrorCodes.NaoEncontrado);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Texto longo falha sem persistir")]
    public async Task Handle_TextoLongo_RetornaErroSemPersistir()
    {
        TermoConsentimento termo = TermoExistente();
        _repository.ObterPorIdAsync(termo.Id, Arg.Any<CancellationToken>()).Returns(termo);

        EditarRascunhoTermoConsentimentoCommand comando = new(termo.Id, new string('A', 20_001), "Base legal");

        Result resultado = await EditarRascunhoTermoConsentimentoCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TermoConsentimentoErrorCodes.TextoTamanho);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Texto inválido e termo inexistente são recusados juntos")]
    public async Task Handle_CampoInvalidoETermoInexistente_AcumulaRecusas()
    {
        EditarRascunhoTermoConsentimentoCommand comando = new(
            Guid.CreateVersion7(), new string('A', 20_001), "Base legal");

        Result resultado = await EditarRascunhoTermoConsentimentoCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TermoConsentimentoErrorCodes.TextoTamanho);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("textoRascunho", TermoConsentimentoErrorCodes.TextoTamanho), (null, TermoConsentimentoErrorCodes.NaoEncontrado));
        await _repository.Received(1).ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CamposLongosETermoInexistente_RetornaTodasAsRecusas()
    {
        EditarRascunhoTermoConsentimentoCommand comando = new(Guid.CreateVersion7(), new string('A', 20001), new string('B', 501));
        Result resultado = await EditarRascunhoTermoConsentimentoCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("textoRascunho", TermoConsentimentoErrorCodes.TextoTamanho),
            ("baseLegalRascunho", TermoConsentimentoErrorCodes.BaseLegalTamanho),
            (null, TermoConsentimentoErrorCodes.NaoEncontrado));
    }

}
