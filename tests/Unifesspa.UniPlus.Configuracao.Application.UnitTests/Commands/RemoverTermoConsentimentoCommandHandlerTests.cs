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
using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class RemoverTermoConsentimentoCommandHandlerTests
{
    private static readonly DateTimeOffset Agora = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly ITermoConsentimentoRepository _repository = Substitute.For<ITermoConsentimentoRepository>();
    private readonly IProcessosQueCitamCadastroReader _reader = Substitute.For<IProcessosQueCitamCadastroReader>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    public RemoverTermoConsentimentoCommandHandlerTests()
    {
        _reader.ListarAsync(Arg.Any<CadastroCitadoPorProcesso>(), Arg.Any<Guid>(), 5, Arg.Any<CancellationToken>())
            .Returns(new ProcessosQueCitamCadastro([], 0, 0));
    }

    [Fact(DisplayName = "Remove termo sem nenhuma versão promovida")]
    public async Task Handle_SemVersaoPromovida_RemoveEPersiste()
    {
        TermoConsentimento termo = TermoConsentimento.Criar("Termo LGPD", null, null, null).Value!;
        _repository.ObterPorIdAsync(termo.Id, Arg.Any<CancellationToken>()).Returns(termo);

        Result resultado = await RemoverTermoConsentimentoCommandHandler.Handle(
            new RemoverTermoConsentimentoCommand(termo.Id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        _repository.Received(1).Remover(termo);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Recusa remover termo com versão promovida")]
    public async Task Handle_ComVersaoPromovida_RecusaSemPersistir()
    {
        TermoConsentimento termo = TermoConsentimento.Criar("Termo LGPD", "Texto", "Lei 13.709/2018", null).Value!;
        termo.MarcarRevisado("usuario.revisor", Agora);
        termo.Promover("usuario.revisor", Agora);
        _repository.ObterPorIdAsync(termo.Id, Arg.Any<CancellationToken>()).Returns(termo);

        Result resultado = await RemoverTermoConsentimentoCommandHandler.Handle(
            new RemoverTermoConsentimentoCommand(termo.Id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TermoConsentimentoErrorCodes.RemocaoBloqueadaComVersaoPromovida);
        _repository.DidNotReceive().Remover(Arg.Any<TermoConsentimento>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Conflito de concorrência (xmin) propaga sem catch local (ADR-0119) — endpoint DELETE não é idempotency-protected")]
    public async Task Handle_ConcorrenciaOtimista_PropagaSemCatchLocal()
    {
        TermoConsentimento termo = TermoConsentimento.Criar("Termo LGPD", null, null, null).Value!;
        _repository.ObterPorIdAsync(termo.Id, Arg.Any<CancellationToken>()).Returns(termo);
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateConcurrencyException("conflito sintético de teste"));

        Func<Task> act = async () => await RemoverTermoConsentimentoCommandHandler.Handle(
            new RemoverTermoConsentimentoCommand(termo.Id), _repository, _reader, _unitOfWork, CancellationToken.None);

        await act.Should().ThrowAsync<DbUpdateConcurrencyException>(
            "o GlobalExceptionMiddleware mapeia a exceção para 409 centralmente (ADR-0119) — o handler não a captura");
    }

    [Fact(DisplayName = "Termo inexistente falha sem persistir")]
    public async Task Handle_TermoInexistente_RetornaErroSemPersistir()
    {
        Guid id = Guid.CreateVersion7();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((TermoConsentimento?)null);

        Result resultado = await RemoverTermoConsentimentoCommandHandler.Handle(
            new RemoverTermoConsentimentoCommand(id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TermoConsentimentoErrorCodes.NaoEncontrado);
        _repository.DidNotReceive().Remover(Arg.Any<TermoConsentimento>());
        await _reader.DidNotReceive().ListarAsync(Arg.Any<CadastroCitadoPorProcesso>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
    [Theory]
    [InlineData(1, 0, "1 processo seletivo: ps-a.")]
    [InlineData(2, 1, "3 processos seletivos: ps-a, ps-b e mais 1 não publicado.")]
    [InlineData(0, 1, "1 processo seletivo não publicado.")]
    public async Task Handle_ExigidoComVersaoPromovida_RecusaPorProcesso(int publicados, int naoPublicados, string relacao)
    {
        TermoConsentimento termo = TermoConsentimento.Criar("Termo LGPD", "Texto", "Lei 13.709/2018", null).Value!;
        termo.MarcarRevisado("usuario.revisor", Agora);
        termo.Promover("usuario.revisor", Agora);
        _repository.ObterPorIdAsync(termo.Id, Arg.Any<CancellationToken>()).Returns(termo);
        string[] nomes = [.. new[] { "ps-a", "ps-b" }.Take(publicados)];
        _reader.ListarAsync(CadastroCitadoPorProcesso.TermoDeConsentimento, termo.Id, 5, Arg.Any<CancellationToken>())
            .Returns(new ProcessosQueCitamCadastro(nomes, publicados, naoPublicados));
        Result resultado = await RemoverTermoConsentimentoCommandHandler.Handle(new(termo.Id), _repository, _reader, _unitOfWork, CancellationToken.None);
        resultado.Error!.Code.Should().Be(TermoConsentimentoErrorCodes.RemocaoBloqueadaPorProcessoSeletivo);
        resultado.Error.Message.Should().Be($"O termo de consentimento {termo.Codigo.Valor} não pode ser excluído porque é exigido por {relacao} Retire a exigência dos processos ou exclua-os, quando permitido.");
        _repository.DidNotReceive().Remover(Arg.Any<TermoConsentimento>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
