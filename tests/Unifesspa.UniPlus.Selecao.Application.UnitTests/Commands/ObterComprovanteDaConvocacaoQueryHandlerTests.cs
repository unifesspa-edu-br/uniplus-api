namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>As recusas da leitura do comprovante de um formulário da convocação.</summary>
public sealed class ObterComprovanteDaConvocacaoQueryHandlerTests
{
    private readonly CenarioDoRascunhoDaConvocacao _cenario = new();

    [Fact(DisplayName = "A convocação que não é da pessoa responde como não encontrada, sem ler comprovante")]
    public async Task Obter_ConvocacaoDeOutraPessoa_NaoLeComprovante()
    {
        Result<ComprovanteDaConvocacaoDto> lido = await ObterAsync(Guid.CreateVersion7(), numero: 1);

        lido.Error!.Code.Should().Be(PreenchimentoDaConvocacaoErrorCodes.ConvocacaoNaoEncontrada);
        await _cenario.Comprovantes.DidNotReceiveWithAnyArgs().ObterComprovanteDaConvocacaoAsync(default, default, default!, default, default);
    }

    [Fact(DisplayName = "O número que o formulário não emitiu nesta convocação não tem comprovante")]
    public async Task Obter_NumeroNaoEmitido_Recusa()
    {
        Result<ComprovanteDaConvocacaoDto> lido = await ObterAsync(_cenario.ConvocacaoId, numero: 3);

        lido.Error!.Code.Should().Be(InscricaoErrorCodes.ComprovanteNaoEncontrado);
        await _cenario.Comprovantes.Received(1).ObterComprovanteDaConvocacaoAsync(
            _cenario.InscricaoId, _cenario.ConvocacaoId, CenarioDoRascunhoDaConvocacao.Formulario, 3, Arg.Any<CancellationToken>());
    }

    private Task<Result<ComprovanteDaConvocacaoDto>> ObterAsync(Guid convocacaoId, int numero) =>
        ObterComprovanteDaConvocacaoQueryHandler.Handle(
            new(_cenario.ProcessoId, new(convocacaoId, CenarioDoRascunhoDaConvocacao.Formulario), numero),
            _cenario.Acesso(), _cenario.Comprovantes, new MontadorDoComprovanteDaConvocacao(_cenario.Processos),
            _cenario.Usuario, CancellationToken.None);
}
