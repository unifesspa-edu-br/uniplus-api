namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDeficiencia;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class RemoverTipoDeficienciaCommandHandlerTests
{
    private readonly ITipoDeficienciaRepository _repository = Substitute.For<ITipoDeficienciaRepository>();
    private readonly IProcessosQueCitamCadastroReader _reader = Substitute.For<IProcessosQueCitamCadastroReader>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static TipoDeficiencia Tipo() =>
        TipoDeficiencia.Criar("DEFICIENCIA_FISICA", "Física", "Deficiência física").Value!;

    [Fact(DisplayName = "Remover um tipo sem citação faz soft-delete")]
    public async Task Handle_TipoExistente_FazSoftDelete()
    {
        TipoDeficiencia tipo = Tipo();
        _repository.ObterPorIdAsync(tipo.Id, Arg.Any<CancellationToken>()).Returns(tipo);

        _reader.ListarAsync(CadastroCitadoPorProcesso.TipoDeDeficiencia, tipo.Id, 5, Arg.Any<CancellationToken>()).Returns(new ProcessosQueCitamCadastro([], 0, 0));
        Result resultado = await RemoverTipoDeficienciaCommandHandler.Handle(
            new RemoverTipoDeficienciaCommand(tipo.Id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        _repository.Received(1).Remover(tipo);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Remover um tipo inexistente retorna NaoEncontrado (404)")]
    public async Task Handle_Inexistente_RetornaNaoEncontrado()
    {
        Guid id = Guid.CreateVersion7();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((TipoDeficiencia?)null);

        Result resultado = await RemoverTipoDeficienciaCommandHandler.Handle(
            new RemoverTipoDeficienciaCommand(id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDeficienciaErrorCodes.NaoEncontrado);
        _repository.DidNotReceive().Remover(Arg.Any<TipoDeficiencia>());
        await _reader.DidNotReceive().ListarAsync(Arg.Any<CadastroCitadoPorProcesso>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }
    [Theory]
    [InlineData(1, 0, "1 processo seletivo: ps-a.")]
    [InlineData(2, 1, "3 processos seletivos: ps-a, ps-b e mais 1 não publicado.")]
    [InlineData(0, 1, "1 processo seletivo não publicado.")]
    public async Task Handle_Citado_RecusaSemRemover(int publicados, int naoPublicados, string relacao)
    {
        TipoDeficiencia tipo = Tipo();
        string[] nomes = [.. new[] { "ps-a", "ps-b" }.Take(publicados)];
        _repository.ObterPorIdAsync(tipo.Id, Arg.Any<CancellationToken>()).Returns(tipo);
        _reader.ListarAsync(CadastroCitadoPorProcesso.TipoDeDeficiencia, tipo.Id, 5, Arg.Any<CancellationToken>()).Returns(new ProcessosQueCitamCadastro(nomes, publicados, naoPublicados));
        Result resultado = await RemoverTipoDeficienciaCommandHandler.Handle(new(tipo.Id), _repository, _reader, _unitOfWork, CancellationToken.None);
        resultado.Error!.Code.Should().Be(TipoDeficienciaErrorCodes.RemocaoBloqueadaPorProcessoSeletivo);
        resultado.Error.Message.Should().Be($"O tipo de deficiência {tipo.Codigo.Valor} não pode ser excluído porque é citado por {relacao} Retire a citação dos processos ou aguarde sua exclusão antes de tentar novamente.");
        _repository.DidNotReceive().Remover(Arg.Any<TipoDeficiencia>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
