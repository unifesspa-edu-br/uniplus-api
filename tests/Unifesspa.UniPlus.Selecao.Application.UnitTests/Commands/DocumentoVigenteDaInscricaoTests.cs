namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class DocumentoVigenteDaInscricaoTests
{
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();

    [Fact]
    public async Task Iniciar_SemIdComDocumentoVigente_JuntaOArquivo()
    {
        Inscricao inscricao = _cenario.Rascunho();
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(inscricao.Id, Guid.NewGuid(), _cenario.Laudo, null, null).Value!;
        _cenario.Documentos.ObterApresentacaoVigenteAsync(inscricao.Id, _cenario.Laudo.Id, null, null, Arg.Any<CancellationToken>()).Returns(documento);
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Laudo);
        resultado.Value!.ApresentacaoId.Should().Be(documento.Id);
        await _cenario.Documentos.DidNotReceive().AdicionarApresentacaoAsync(Arg.Any<ApresentacaoDeDocumento>(), Arg.Any<CancellationToken>());
        await _cenario.Documentos.Received(1).AdicionarArquivoAsync(Arg.Is<ArquivoDaApresentacao>(a => a.ApresentacaoId == documento.Id), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Iniciar_ExigenciaPorPessoa_GravaGrupoEMembro()
    {
        _cenario.Rascunho("pessoa-1");
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Certidao, "pessoa-1");
        resultado.IsSuccess.Should().BeTrue();
        await _cenario.Documentos.Received(1).AdicionarApresentacaoAsync(
            Arg.Is<ApresentacaoDeDocumento>(a => a.GrupoCodigo == "DEPENDENTES" && a.MembroId == "pessoa-1"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Iniciar_SemPreenchimentoDoFormulario_CriaPreenchimento()
    {
        _cenario.Rascunho();
        _cenario.Documentos.ObterPreenchimentoAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((Guid?)null);
        Guid preenchimentoId = Guid.NewGuid();
        _cenario.Documentos.CriarPreenchimentoAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(preenchimentoId);
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Laudo);
        resultado.IsSuccess.Should().BeTrue();
        await _cenario.Documentos.Received(1).AdicionarApresentacaoAsync(
            Arg.Is<ApresentacaoDeDocumento>(a => a.PreenchimentoId == preenchimentoId), Arg.Any<CancellationToken>());
    }
}
