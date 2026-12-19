namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class AtualizarModalidadeOrdemDasRecusasTests
{
    private readonly IModalidadeRepository _repository = Substitute.For<IModalidadeRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static Dictionary<string, JsonElement> CampoExtra() =>
        new Dictionary<string, JsonElement> { ["campoDesconhecido"] = JsonSerializer.SerializeToElement(true) };

    [Fact]
    public async Task Handle_ExistenteComTodasAsRecusas_DevolveNaOrdem()
    {
        Modalidade modalidade = ModalidadesEntregues.PorCodigo("AC");
        _repository.ObterPorIdAsync(modalidade.Id, Arg.Any<CancellationToken>()).Returns(modalidade);
        _repository.NomeExisteEntreVivosAsync("Nome usado", modalidade.Id, Arg.Any<CancellationToken>()).Returns(true);
        Result resultado = await AtualizarModalidadeCommandHandler.Handle(
            new(modalidade.Id, "Nome usado", new string('a', 301), new string('b', 501)) { OutrosCampos = CampoExtra() },
            _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("descricao", ModalidadeErrorCodes.DescricaoTamanho),
            ("baseLegal", ModalidadeErrorCodes.BaseLegalTamanho),
            (null, ModalidadeErrorCodes.EstruturaProtegidaNaoEditavel),
            ("nome", ModalidadeErrorCodes.NomeJaExiste));
        resultado.Errors[2].Error.Message.Should().NotContain("campoDesconhecido");
    }

    [Fact]
    public async Task Handle_InexistenteComTodasAsRecusas_DevolveNaOrdem()
    {
        Result resultado = await AtualizarModalidadeCommandHandler.Handle(
            new(Guid.NewGuid(), new string('n', 201), new string('d', 301), new string('b', 501)) { OutrosCampos = CampoExtra() },
            _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("nome", ModalidadeErrorCodes.NomeTamanho),
            ("descricao", ModalidadeErrorCodes.DescricaoTamanho),
            ("baseLegal", ModalidadeErrorCodes.BaseLegalTamanho),
            (null, ModalidadeErrorCodes.EstruturaProtegidaNaoEditavel),
            (null, ModalidadeErrorCodes.NaoEncontrada));
        await _repository.DidNotReceive().NomeExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }
}
