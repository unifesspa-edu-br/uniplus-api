namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Documento de recurso não faz parte da inscrição: pelas rotas dela, o arquivo dele não existe.</summary>
public sealed class DocumentoDeRecursoPelasRotasDaInscricaoTests
{
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();

    [Fact(DisplayName = "A confirmação do envio pela inscrição não alcança o arquivo de recurso")]
    public async Task Confirmar_ArquivoDeRecurso_NaoEncontrado()
    {
        ArquivoDaApresentacao arquivo = await ArquivoDoRecursoAsync(_cenario.Rascunho());

        (Result<ArquivoDaApresentacaoDto> resposta, IEnumerable<object> mensagens) = await _cenario.Confirmar(arquivo.Id);

        resposta.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoEncontrado);
        mensagens.Should().BeEmpty();
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Pendente);
    }

    [Fact(DisplayName = "A remoção pela inscrição não alcança o arquivo de recurso")]
    public async Task Remover_ArquivoDeRecurso_NaoEncontrado()
    {
        ArquivoDaApresentacao arquivo = await ArquivoDoRecursoAsync(_cenario.Rascunho());

        Result resultado = await _cenario.Remover(arquivo.Id);

        resultado.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoEncontrado);
        await _cenario.Documentos.DidNotReceive().RemoverArquivoAsync(arquivo, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O envio pela inscrição não acrescenta arquivo a um documento de recurso")]
    public async Task Iniciar_DocumentoDeRecurso_NaoEncontrado()
    {
        ArquivoDaApresentacao arquivo = await ArquivoDoRecursoAsync(_cenario.Rascunho());

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Laudo, apresentacaoId: arquivo.ApresentacaoId);

        resultado.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ApresentacaoNaoEncontrada);
        await _cenario.Documentos.DidNotReceive().AdicionarArquivoAsync(Arg.Any<ArquivoDaApresentacao>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "A abertura pelo dono não alcança o arquivo de recurso, ligado ao documento ou já retirado dele")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AbrirComoDono_ArquivoDeRecurso_NaoEncontrado(bool retirado)
    {
        ArquivoDaApresentacao arquivo = await ArquivoDoRecursoAsync(InscricaoEnviadaDeTeste.Enviar(_cenario.Rascunho()));
        if (retirado) arquivo.Retirar((await _cenario.Documentos.ObterApresentacaoAsync(arquivo.ApresentacaoId!.Value))!);
        _cenario.Consultas.ExisteArquivoDoDonoAsync(arquivo.Id, _cenario.ProcessoId, _cenario.Dono, "conta-1", Arg.Any<CancellationToken>()).Returns(true);

        Result<ArquivoDaApresentacao> resultado = await _cenario.Acesso().ResolverArquivoDoDonoAsync(_cenario.ProcessoId, arquivo.Id, CancellationToken.None);

        resultado.Error.Should().Be(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
    }

    private async Task<ArquivoDaApresentacao> ArquivoDoRecursoAsync(Inscricao inscricao)
    {
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente(inscricao);
        DocumentoDeRecursoDeTeste.LigarAoRecurso((await _cenario.Documentos.ObterApresentacaoAsync(arquivo.ApresentacaoId!.Value))!);
        return arquivo;
    }
}
