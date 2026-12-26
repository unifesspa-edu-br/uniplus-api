namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>A confirmação, a abertura e a retirada do arquivo enviado no recurso.</summary>
public sealed class ArquivoEnviadoNoRecursoTests
{
    private readonly CenarioDosDocumentosDoRecurso _cenario = new();

    [Fact(DisplayName = "A confirmação põe o arquivo em verificação e devolve o pedido ao verificador")]
    public async Task Confirmar_Pendente_PedeAVerificacao()
    {
        ArquivoDaApresentacao arquivo = await _cenario.Pendente();

        (Result<ArquivoDaApresentacaoDto> resposta, IEnumerable<object> mensagens) = await _cenario.Confirmar(arquivo.Id);

        resposta.Errors.Should().BeEmpty();
        (resposta.Value!.ExigenciaId, resposta.Value.Rotulo, resposta.Value.Acoes.PodeRemover).Should().Be((DocumentosNoRecursoDoPsr.Laudo, "Arquivo 1", true));
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.EmVerificacao);
        mensagens.Should().ContainSingle().Which.Should().BeOfType<PedidoDeVerificacaoDeArquivo>().Which.ArquivoId.Should().Be(arquivo.Id);
    }

    [Fact(DisplayName = "Com o prazo encerrado, a confirmação sem ETag responde só o prazo, sem mandar enviar o arquivo de novo")]
    public async Task Confirmar_ForaDoPrazoESemETag_MostraSoOPrazo()
    {
        ArquivoDaApresentacao arquivo = await _cenario.Pendente();
        _cenario.Recurso.Relogio.SetUtcNow(CenarioDoRecurso.Fim);

        (Result<ArquivoDaApresentacaoDto> resposta, IEnumerable<object> mensagens) = await _cenario.Confirmar(arquivo.Id, string.Empty);

        resposta.Errors.Select(static e => e.Error.Code).Should().Equal(RecursoErrorCodes.ForaDoPrazo);
        mensagens.Should().BeEmpty();
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Pendente);
    }

    [Fact(DisplayName = "Com o prazo aberto, a confirmação sem ETag é recusada pela falta dele")]
    public async Task Confirmar_SemETag_Recusa()
    {
        ArquivoDaApresentacao arquivo = await _cenario.Pendente();

        (await _cenario.Confirmar(arquivo.Id, string.Empty)).Resposta.Errors.Select(static e => e.Error.Code)
            .Should().Equal(DocumentoDaInscricaoErrorCodes.ETagObrigatorio);
    }

    [Fact(DisplayName = "O arquivo já confirmado não é confirmado de novo")]
    public async Task Confirmar_JaEmVerificacao_Recusa()
    {
        ArquivoDaApresentacao arquivo = await _cenario.EmVerificacao();

        (Result<ArquivoDaApresentacaoDto> resposta, IEnumerable<object> mensagens) = await _cenario.Confirmar(arquivo.Id);

        resposta.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.StatusInvalidoParaConfirmacao);
        mensagens.Should().BeEmpty();
    }

    [Fact(DisplayName = "O arquivo que não é do recurso da pessoa responde como inexistente em todos os pedidos")]
    public async Task ArquivoDeForaDoRecurso_NaoEncontrado()
    {
        await _cenario.Pendente();
        Guid outro = Guid.CreateVersion7();

        (await _cenario.Confirmar(outro)).Resposta.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoEncontrado);
        (await _cenario.Retirar(outro)).Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoEncontrado);
        (await _cenario.Abrir(outro)).Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoEncontrado);
    }

    [Fact(DisplayName = "O arquivo que nunca constou de versão é apagado e a chave dele vai para a limpeza, mesmo em verificação")]
    public async Task Retirar_ForaDeVersao_Apaga()
    {
        ArquivoDaApresentacao arquivo = await _cenario.EmVerificacao();

        (await _cenario.Retirar(arquivo.Id)).Errors.Should().BeEmpty();

        _cenario.Documentos.Arquivos.Should().BeEmpty();
        await _cenario.ArquivosAApagar.Received().AgendarLimpezaAsync(
            arquivo.ChaveDefinitivaPrevista, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O arquivo que consta de versão continua guardado como retirado, e o documento sem arquivo sai")]
    public async Task Retirar_ConstaDeVersao_Guarda()
    {
        ArquivoDaApresentacao arquivo = await _cenario.Verificado(consta: true);

        (await _cenario.Retirar(arquivo.Id)).Errors.Should().BeEmpty();

        _cenario.Documentos.Arquivos.Should().Equal(arquivo);
        (arquivo.Situacao, arquivo.RecursoId, arquivo.ExigenciaId).Should().Be(
            (SituacaoDoArquivoDoCandidato.Retirado, _cenario.Documentos.Preenchimento!.RecursoId, DocumentosNoRecursoDoPsr.Laudo));
        _cenario.Documentos.Documentos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O arquivo retirado de documento que não é do formulário do recurso abre com o nome que a versão do edital dá")]
    public async Task Abrir_RetiradoDeOutroFormulario_UsaONomeDaVersao()
    {
        await _cenario.Pendente();
        ArquivoDaApresentacao arquivo = await RetiradoDeOutroFormularioAsync();

        (await _cenario.Abrir(arquivo.Id)).Errors.Should().BeEmpty();

        await _cenario.Armazenamento.Received().GerarUrlLeituraAsync(arquivo.ChaveDefinitiva!,
            Arg.Is<string>(nome => nome.Contains("Histórico escolar", StringComparison.Ordinal)), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
    }

    private async Task<ArquivoDaApresentacao> RetiradoDeOutroFormularioAsync()
    {
        DocumentoExigido historico = DocumentoExigidoDeTeste.Novo().ComTipo("HISTORICO", "Histórico escolar", "ESCOLAR")
            .Reidratar(DocumentosNoRecursoDoPsr.DaInscricao);
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(Guid.CreateVersion7(), Guid.CreateVersion7(), historico, null, null).Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DoPreenchimento(documento.Id), documento.InscricaoId, historico, "application/pdf", 1024,
            _cenario.Recurso.Relogio, TimeSpan.FromMinutes(10)).Value!;
        arquivo.Confirmar("\"etag\"", _cenario.Recurso.Relogio).IsSuccess.Should().BeTrue();
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        arquivo.Retirar(documento);
        await _cenario.Documentos.Repositorio.AdicionarArquivoAsync(arquivo, CancellationToken.None);

        return arquivo;
    }

    [Fact(DisplayName = "Retirar um dos arquivos de versão não tira o documento que ainda tem outro")]
    public async Task Retirar_DocumentoComOutroArquivo_Mantem()
    {
        ArquivoDaApresentacao arquivo = await _cenario.Verificado(consta: true);
        await _cenario.Pendente();

        await _cenario.Retirar(arquivo.Id);

        _cenario.Documentos.Documentos.Should().ContainSingle();
    }

    [Fact(DisplayName = "O arquivo que consta de versão não é retirado durante a verificação, para o resultado dela não se perder")]
    public async Task Retirar_ConstaDeVersaoEmVerificacao_Recusa()
    {
        ArquivoDaApresentacao arquivo = await _cenario.EmVerificacao(consta: true);

        Result resposta = await _cenario.Retirar(arquivo.Id);

        resposta.Error!.Code.Should().Be(RecursoErrorCodes.DocumentoEmVerificacao);
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.EmVerificacao);
    }

    [Fact(DisplayName = "Depois do prazo, a retirada é recusada só pelo prazo, sem mandar aguardar a verificação; a do arquivo já retirado continua respondendo que deu certo")]
    public async Task Retirar_DepoisDoPrazo()
    {
        ArquivoDaApresentacao retirado = await _cenario.Verificado(consta: true);
        await _cenario.Retirar(retirado.Id);
        ArquivoDaApresentacao outro = await _cenario.EmVerificacao(consta: true);
        _cenario.Recurso.Relogio.SetUtcNow(CenarioDoRecurso.Fim);

        (await _cenario.Retirar(retirado.Id)).IsSuccess.Should().BeTrue();
        (await _cenario.Retirar(outro.Id)).Errors.Select(static e => e.Error.Code)
            .Should().Equal(RecursoErrorCodes.ForaDoPrazo);
    }

    [Theory(DisplayName = "O arquivo verificado abre com o nome do documento, mesmo depois do prazo, e também o retirado que consta de versão")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Abrir_Verificado_EmiteAUrl(bool retirado)
    {
        ArquivoDaApresentacao arquivo = await _cenario.Verificado(consta: true);
        if (retirado) await _cenario.Retirar(arquivo.Id);
        _cenario.Recurso.Relogio.SetUtcNow(CenarioDoRecurso.Fim);

        (await _cenario.Abrir(arquivo.Id)).Errors.Should().BeEmpty();

        await _cenario.Armazenamento.Received(1).GerarUrlLeituraAsync(
            arquivo.ChaveDefinitiva!, "Arquivo 1 - Laudo - aaaaaaaa.pdf", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O arquivo em verificação e o recusado não abrem, nem o recusado depois de retirado")]
    public async Task Abrir_NaoVerificado_Recusa()
    {
        ArquivoDaApresentacao recusado = await _cenario.Recusado(consta: true);
        ArquivoDaApresentacao emVerificacao = await _cenario.EmVerificacao();

        (await _cenario.Abrir(emVerificacao.Id)).Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoVerificado);
        (await _cenario.Abrir(recusado.Id)).Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoVerificado);
        (await _cenario.Retirar(recusado.Id)).Errors.Should().BeEmpty();
        (await _cenario.Abrir(recusado.Id)).Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoVerificado);
        await _cenario.Armazenamento.DidNotReceiveWithAnyArgs().GerarUrlLeituraAsync(default!, default!, default, default);
    }
}
