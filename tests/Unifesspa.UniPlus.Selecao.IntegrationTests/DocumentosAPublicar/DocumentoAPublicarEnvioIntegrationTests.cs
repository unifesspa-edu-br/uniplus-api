namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using System.Security.Cryptography;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.ExternalServices;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>
/// Integração real (Testcontainers Postgres + MinIO) do fluxo completo do
/// envio direto do documento a publicar: iniciar → PUT pre-assinado direto ao
/// MinIO → confirmar → hash. Sem passar pelo HTTP
/// pipeline (controllers/auth/idempotência) — exercita Application +
/// Infrastructure reais, que é onde a integração com Postgres/MinIO importa.
/// </summary>
public sealed class DocumentoAPublicarEnvioIntegrationTests : IClassFixture<ProcessoSeletivoDbFixture>, IClassFixture<MinioContainerFixture>
{
    private const string TestBucket = "uniplus-documentos-test";
    private static readonly byte[] ConteudoPdfValido = [.. "%PDF-1.7 conteúdo de teste — Uni+ #784"u8];

    private readonly ProcessoSeletivoDbFixture _dbFixture;
    private readonly ArmazenamentoVerificadoDeTeste _storage;

    public DocumentoAPublicarEnvioIntegrationTests(ProcessoSeletivoDbFixture dbFixture, MinioContainerFixture minio)
    {
        ArgumentNullException.ThrowIfNull(dbFixture);
        ArgumentNullException.ThrowIfNull(minio);
        _dbFixture = dbFixture;
        _storage = new ArmazenamentoVerificadoDeTeste(minio, TestBucket);
    }

    [Fact(DisplayName = "Fluxo completo: iniciar → PUT pre-assinado → confirmar → hash bate com sha256 local")]
    public async Task FluxoCompleto_IniciarEnvioConfirmar_HashConfere()
    {
        await using EnvioDoDocumentoAPublicar envio = await NovoEnvioAsync();
        IniciarEnvioDoDocumentoAPublicarDto iniciar = await envio.IniciarEEnviarAsync(ConteudoPdfValido);

        Result<DocumentoAPublicarDto> confirmar = await envio.ConfirmarAsync(iniciar.DocumentoAPublicarId);

        confirmar.IsSuccess.Should().BeTrue();
        confirmar.Value!.Status.Codigo.Should().Be("EM_VERIFICACAO");
        confirmar = Result<DocumentoAPublicarDto>.Success(await VerificarAsync(envio, iniciar.DocumentoAPublicarId, ConteudoPdfValido));
        confirmar.Value!.Status.Codigo.Should().Be("CONFIRMADO");
        confirmar.Value.TamanhoBytes.Should().Be(ConteudoPdfValido.Length);
        confirmar.Value.HashSha256.Should().Be(Convert.ToHexStringLower(SHA256.HashData(ConteudoPdfValido)));
    }

    [Theory(DisplayName = "DOCX e ODT seguem o mesmo fluxo: o conteúdo da cópia gravada tem o hash do arquivo e o tipo de mídia do formato")]
    [InlineData(TiposDeMidiaDeArquivo.Docx)]
    [InlineData(TiposDeMidiaDeArquivo.Odt)]
    public async Task FluxoCompleto_DocumentoDeTexto_HashConfereESelaComOTipoDeMidia(string tipoDeMidia)
    {
        await using EnvioDoDocumentoAPublicar envio = await NovoEnvioAsync();
        byte[] arquivo = tipoDeMidia == TiposDeMidiaDeArquivo.Docx ? ArquivosDeModeloDeTeste.Docx() : ArquivosDeModeloDeTeste.Odt();
        IniciarEnvioDoDocumentoAPublicarDto iniciar =
            await envio.IniciarEEnviarAsync(arquivo, tipoDeMidia, FinalidadeDoDocumento.AnexoDoEdital, "Anexo I");

        Result<DocumentoAPublicarDto> confirmar = await envio.ConfirmarAsync(iniciar.DocumentoAPublicarId);

        iniciar.ContentTypeExigido.Should().Be(tipoDeMidia);
        confirmar.IsSuccess.Should().BeTrue();
        confirmar = Result<DocumentoAPublicarDto>.Success(await VerificarAsync(envio, iniciar.DocumentoAPublicarId, arquivo));
        confirmar.Value!.HashSha256.Should().Be(Convert.ToHexStringLower(SHA256.HashData(arquivo)));
        confirmar.Value.TipoDeMidia.Should().Be(tipoDeMidia);
        await ConferirCopiaGravadaComOTipoDeMidiaAsync(envio, iniciar.DocumentoAPublicarId, tipoDeMidia);
    }

    /// <summary>
    /// O que nenhum teste de unidade alcança: a URL emitida abre de dado o
    /// objeto no storage. Um handler que devolvesse uma URL bem formada e
    /// inservível — chave errada, assinatura de outro método, bucket trocado —
    /// passaria em qualquer mock e falharia no primeiro clique do operador.
    /// </summary>
    [Fact(DisplayName = "Acesso a documento confirmado devolve URL que abre o conteúdo da cópia gravada")]
    public async Task Acesso_DocumentoConfirmado_UrlAbreConteudoDaCopiaGravada()
    {
        await using EnvioDoDocumentoAPublicar envio = await NovoEnvioAsync();
        Guid documentoId = (await envio.IniciarEEnviarAsync(ConteudoPdfValido)).DocumentoAPublicarId;
        (await envio.ConfirmarAsync(documentoId)).IsSuccess.Should().BeTrue();
        await VerificarAsync(envio, documentoId, ConteudoPdfValido);

        Result<AcessoDocumentoAPublicarDto> acesso = await envio.AcessarAsync(documentoId);

        acesso.IsSuccess.Should().BeTrue();
        using HttpClient http = new();
        (await http.GetByteArrayAsync(acesso.Value!.Url)).Should().Equal(ConteudoPdfValido);
    }

    [Fact(DisplayName = "Acesso a documento pendente recusa — o conteúdo ainda não foi validado")]
    public async Task Acesso_DocumentoPendente_Recusa()
    {
        await using EnvioDoDocumentoAPublicar envio = await NovoEnvioAsync();
        IniciarEnvioDoDocumentoAPublicarDto iniciar = await envio.IniciarAsync();

        Result<AcessoDocumentoAPublicarDto> acesso = await envio.AcessarAsync(iniciar.DocumentoAPublicarId);

        acesso.IsFailure.Should().BeTrue();
        acesso.Error!.Code.Should().Be("DocumentoAPublicar.NaoConfirmado");
    }

    /// <summary>
    /// A URL de upload original ainda vale (TTL não expirou): um titular mal-intencionado ou um retry duplicado do
    /// cliente sobrescreve a ObjectKey de staging depois da confirmação.
    /// </summary>
    [Fact(DisplayName = "Sobrescrever a object key original após confirmação não afeta o conteúdo da cópia gravada (P1)")]
    public async Task Confirmar_ObjectKeyOriginalSobrescritaDepois_ConteudoDaCopiaGravadaPermaneceIntacto()
    {
        await using EnvioDoDocumentoAPublicar envio = await NovoEnvioAsync();
        IniciarEnvioDoDocumentoAPublicarDto iniciar = await envio.IniciarEEnviarAsync(ConteudoPdfValido);
        Result<DocumentoAPublicarDto> confirmar = await envio.ConfirmarAsync(iniciar.DocumentoAPublicarId);
        confirmar.IsSuccess.Should().BeTrue();
        confirmar = Result<DocumentoAPublicarDto>.Success(await VerificarAsync(envio, iniciar.DocumentoAPublicarId, ConteudoPdfValido));
        DocumentoAPublicar confirmado = (await envio.Documentos.ObterPorIdAsync(iniciar.DocumentoAPublicarId, CancellationToken.None))!;

        await EnvioDoDocumentoAPublicar.EnviarAsync(iniciar.UrlUpload, [.. "%PDF-1.7 conteúdo trocado após a confirmação"u8]);

        byte[] copiaGravada = await LerCopiaGravadaAsync(confirmado.ObjectKeyConfirmado!);
        copiaGravada.Should().Equal(ConteudoPdfValido);
        Convert.ToHexStringLower(SHA256.HashData(copiaGravada)).Should().Be(confirmar.Value!.HashSha256);
    }

    [Fact(DisplayName = "Confirmar sem ETag recusa o envio")]
    public async Task Confirmar_SemETag_Recusa()
    {
        await using EnvioDoDocumentoAPublicar envio = await NovoEnvioAsync();
        Guid id = (await envio.IniciarAsync()).DocumentoAPublicarId;
        Result<DocumentoAPublicarDto> resultado = await envio.ConfirmarAsync(id);
        resultado.IsFailure.Should().BeTrue();
        DocumentoAPublicar documento = (await envio.Documentos.ObterPorIdAsync(id, CancellationToken.None))!;
        documento.Situacao.Should().Be(StatusArquivoEnviado.Pendente);
    }

    [Theory(DisplayName = "O resultado do verificador recusa documento vazio ou de formato incompatível")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Verificador_ArquivoVazioOuFormatoInvalido_RegistraRecusa(bool vazio)
    {
        await using EnvioDoDocumentoAPublicar envio = await NovoEnvioAsync();
        byte[] conteudo = vazio ? [] : [.. "não é um pdf de verdade"u8];
        Guid id = (await envio.IniciarEEnviarAsync(conteudo)).DocumentoAPublicarId;
        (await envio.ConfirmarAsync(id)).IsSuccess.Should().BeTrue();
        ResultadoDaVerificacaoDeArquivo resultado = new(id, VeredictoDaVerificacao.Recusado,
            MotivoDaRecusa.FormatoNaoCorresponde, null, null, null);
        await new EnvioDoDocumentoParaVerificacaoDeTeste(envio.Context).RegistrarResultadoAsync(resultado);
        DocumentoAPublicar documento = (await envio.Documentos.ObterPorIdAsync(id, CancellationToken.None))!;
        documento.Situacao.Should().Be(StatusArquivoEnviado.Recusado);
        documento.MotivoDaRecusa.Should().Be(MotivoDeRecusaDoArquivo.FormatoNaoCorresponde);
        (await envio.AcessarAsync(id)).IsFailure.Should().BeTrue();
    }

    [Fact(DisplayName = "Confirmar um documento já confirmado recusa (imutabilidade — CA)")]
    public async Task Confirmar_DocumentoJaConfirmado_Recusa()
    {
        await using EnvioDoDocumentoAPublicar envio = await NovoEnvioAsync();
        Guid documentoId = (await envio.IniciarEEnviarAsync(ConteudoPdfValido)).DocumentoAPublicarId;
        (await envio.ConfirmarAsync(documentoId)).IsSuccess.Should().BeTrue();
        await VerificarAsync(envio, documentoId, ConteudoPdfValido);

        Result<DocumentoAPublicarDto> segundaConfirmacao = await envio.ConfirmarAsync(documentoId);

        ConferirRecusa(segundaConfirmacao, "DocumentoAPublicar.StatusInvalidoParaConfirmacao");
    }

    [Fact(DisplayName = "Iniciar upload duas vezes para o mesmo processo cria dois registros com object keys distintas (CA — nunca sobrescreve)")]
    public async Task IniciarUpload_DuasVezes_CriaRegistrosDistintos()
    {
        await using EnvioDoDocumentoAPublicar envio = await NovoEnvioAsync();
        IniciarEnvioDoDocumentoAPublicarDto primeiro = await envio.IniciarAsync();
        IniciarEnvioDoDocumentoAPublicarDto segundo = await envio.IniciarAsync();

        primeiro.DocumentoAPublicarId.Should().NotBe(segundo.DocumentoAPublicarId);

        DocumentoAPublicar? doc1 = await envio.Documentos.ObterPorIdAsync(primeiro.DocumentoAPublicarId, CancellationToken.None);
        DocumentoAPublicar? doc2 = await envio.Documentos.ObterPorIdAsync(segundo.DocumentoAPublicarId, CancellationToken.None);
        doc1!.ObjectKey.Should().NotBe(doc2!.ObjectKey);
    }

    private static void ConferirRecusa(Result<DocumentoAPublicarDto> confirmar, string codigo)
    {
        confirmar.IsFailure.Should().BeTrue();
        confirmar.Error!.Code.Should().Be(codigo);
    }

    private async Task<EnvioDoDocumentoAPublicar> NovoEnvioAsync()
    {
        await _storage.PrepararAsync();
        return await EnvioDoDocumentoAPublicar.NovoAsync(_dbFixture, _storage.Verificados);
    }

    private async Task<DocumentoAPublicarDto> VerificarAsync(EnvioDoDocumentoAPublicar envio, Guid id, byte[] conteudo)
    {
        DocumentoAPublicar documento = (await envio.Documentos.ObterPorIdAsync(id, CancellationToken.None))!;
        await _storage.GravarVerificadoAsync(documento.ChaveDefinitivaPrevista, conteudo, documento.TipoDeMidia);
        return await envio.RegistrarVerificadoAsync(id, conteudo);
    }

    private async Task<byte[]> LerCopiaGravadaAsync(string chave)
    {
        await using Stream copia = await _storage.LerAsync(chave);
        using MemoryStream buffer = new();
        await copia.CopyToAsync(buffer, CancellationToken.None);
        return buffer.ToArray();
    }

    private async Task ConferirCopiaGravadaComOTipoDeMidiaAsync(EnvioDoDocumentoAPublicar envio, Guid documentoId, string tipoDeMidia)
    {
        DocumentoAPublicar gravado = await envio.Context.DocumentosAPublicar.AsNoTracking().SingleAsync(d => d.Id == documentoId);
        ObjetoMetadados? infoDaCopia = await _storage.ObterInfoAsync(gravado.ObjectKeyConfirmado!);
        infoDaCopia.Should().NotBeNull();
        infoDaCopia!.ContentType.Should().Be(tipoDeMidia);
    }

}
