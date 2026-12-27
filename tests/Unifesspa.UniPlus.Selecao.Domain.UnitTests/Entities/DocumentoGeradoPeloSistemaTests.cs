namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>O PDF do resultado, que o sistema gera e grava sem envio nem verificação.</summary>
public sealed class DocumentoGeradoPeloSistemaTests
{
    private const string PrefixoEsperadoDosAnexos = "selecao/anexos-do-resultado/";

    private static readonly Guid Processo = Guid.CreateVersion7();
    private static readonly DateTimeOffset Prazo = new(2027, 1, 22, 14, 40, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset GeradoEm = Prazo.AddMinutes(-5);
    private static readonly string Hash = new('a', 64);

    [Fact(DisplayName = "O documento gerado nasce pendente, em PDF, com a finalidade e o caminho próprios")]
    public void IniciarGerado_NomeValido_NascePendente()
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarGerado(Processo, " Resultado preliminar – Anexo I ", FormatoDeDocumento.Pdf, Prazo.AddTicks(4));

        (documento.Finalidade, documento.Formato, documento.Situacao).Should()
            .Be((FinalidadeDoDocumento.AnexoDoResultado, FormatoDeDocumento.Pdf, StatusArquivoEnviado.Pendente));
        (documento.ProcessoSeletivoId, documento.NomeArquivo, documento.ExpiraEm).Should().Be((Processo, "Resultado preliminar – Anexo I.pdf", Prazo));
        documento.ChaveDefinitivaPrevista.Should().Be($"{PrefixoEsperadoDosAnexos}{Processo:D}/{documento.Id:D}/confirmado.pdf");
        documento.ObjectKey.Should().Be(documento.ChaveDefinitivaPrevista);
        documento.ObjectKeyConfirmado.Should().BeNull();
    }

    [Fact(DisplayName = "A planilha gerada nasce em ODS, com a extensão dela no nome e no caminho")]
    public void IniciarGerado_Planilha_NasceEmOds()
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarGerado(Processo, "Lista de espera", FormatoDeDocumento.Ods, Prazo);

        (documento.Formato, documento.NomeArquivo).Should().Be((FormatoDeDocumento.Ods, "Lista de espera.ods"));
        documento.ChaveDefinitivaPrevista.Should().Be($"{CaminhoDosAnexosDoResultado.Prefixo}{Processo:D}/{documento.Id:D}/confirmado.ods");
    }

    [Theory(DisplayName = "O sistema não gera documento de texto")]
    [InlineData(FormatoDeDocumento.Docx)]
    [InlineData(FormatoDeDocumento.Odt)]
    public void IniciarGerado_FormatoQueNaoSeGera_Recusa(FormatoDeDocumento formato) =>
        FluentActions.Invoking(() => DocumentoAPublicar.IniciarGerado(Processo, "Anexo I", formato, Prazo)).Should().Throw<ArgumentOutOfRangeException>();

    [Theory(DisplayName = "A planilha ODS não é aceita no envio, para finalidade nenhuma")]
    [InlineData(FinalidadeDoDocumento.DocumentoDoEdital)]
    [InlineData(FinalidadeDoDocumento.AnexoDoEdital)]
    [InlineData(FinalidadeDoDocumento.DocumentoDeAto)]
    public void IniciarPendente_Planilha_Recusa(FinalidadeDoDocumento finalidade)
    {
        DocumentoAPublicar.IniciarPendente(Processo, finalidade, "Lista", TiposDeMidiaDeArquivo.Ods, TimeProvider.System, TimeSpan.FromMinutes(15))
            .IsFailure.Should().BeTrue();
        FinalidadesDeDocumento.AceitaFormato(finalidade, FormatoDeDocumento.Ods).Should().BeFalse();
    }

    [Fact(DisplayName = "A chave do documento gerado é aceita pela gravação do arquivo gerado")]
    public void IniciarGerado_Chave_EAceitaPelaGravacao()
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarGerado(Processo, "Anexo I", FormatoDeDocumento.Pdf, Prazo);

        FluentActions.Invoking(() => CaminhoDosAnexosDoResultado.Conferir(documento.ObjectKey)).Should().NotThrow();
    }

    [Theory(DisplayName = "O nome que não serve como nome de arquivo é recusado")]
    [InlineData("")]
    [InlineData(".pdf")]
    [InlineData("pasta/anexo")]
    public void IniciarGerado_NomeInvalido_Recusa(string nome) =>
        FluentActions.Invoking(() => DocumentoAPublicar.IniciarGerado(Processo, nome, FormatoDeDocumento.Pdf, Prazo)).Should().Throw<ArgumentException>();

    [Fact(DisplayName = "O documento gerado exige o processo")]
    public void IniciarGerado_SemProcesso_Recusa() =>
        FluentActions.Invoking(() => DocumentoAPublicar.IniciarGerado(Guid.Empty, "Anexo I", FormatoDeDocumento.Pdf, Prazo)).Should().Throw<ArgumentException>();

    [Fact(DisplayName = "Gravado o arquivo, o documento gerado fica confirmado com o tamanho, o SHA-256 e a chave definitiva")]
    public void RegistrarGerado_Pendente_Confirma()
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarGerado(Processo, "Anexo I", FormatoDeDocumento.Pdf, Prazo);

        documento.RegistrarGerado(2048, Hash, GeradoEm.AddTicks(9));

        (documento.Situacao, documento.TamanhoBytes, documento.HashSha256).Should().Be((StatusArquivoEnviado.Confirmado, 2048L, Hash));
        (documento.ConfirmadoEm, documento.ObjectKeyConfirmado, documento.ETag).Should().Be((GeradoEm, documento.ChaveDefinitivaPrevista, null));
        documento.Mensagem.Should().BeNull();
    }

    [Theory(DisplayName = "Tamanho fora do limite ou SHA-256 fora da forma não confirma o documento gerado")]
    [InlineData(0, 'a')]
    [InlineData(DocumentoAPublicar.TamanhoMaximoBytes + 1, 'a')]
    [InlineData(2048, 'A')]
    public void RegistrarGerado_DadoInvalido_RecusaSemMudar(long tamanho, char digito)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarGerado(Processo, "Anexo I", FormatoDeDocumento.Pdf, Prazo);

        documento.Invoking(d => d.RegistrarGerado(tamanho, new string(digito, 64), GeradoEm)).Should().Throw<ArgumentException>();

        (documento.Situacao, documento.ObjectKeyConfirmado).Should().Be((StatusArquivoEnviado.Pendente, null));
    }

    [Fact(DisplayName = "O documento enviado por uma pessoa e o já confirmado não se confirmam sem verificação")]
    public void RegistrarGerado_EnviadoOuConfirmado_Recusa()
    {
        DocumentoAPublicar enviado = Iniciar(FinalidadeDoDocumento.AnexoDoEdital).Value!;
        DocumentoAPublicar confirmado = DocumentoAPublicar.IniciarGerado(Processo, "Anexo I", FormatoDeDocumento.Pdf, Prazo);
        confirmado.RegistrarGerado(2048, Hash, GeradoEm);

        enviado.Invoking(d => d.RegistrarGerado(2048, Hash, GeradoEm)).Should().Throw<InvalidOperationException>();
        confirmado.Invoking(d => d.RegistrarGerado(4096, Hash, GeradoEm)).Should().Throw<InvalidOperationException>();

        enviado.Situacao.Should().Be(StatusArquivoEnviado.Pendente);
        confirmado.TamanhoBytes.Should().Be(2048);
    }

    [Fact(DisplayName = "O envio com a finalidade do anexo do resultado é recusado como finalidade inválida")]
    public void IniciarPendente_AnexoDoResultado_Recusa() =>
        Iniciar(FinalidadeDoDocumento.AnexoDoResultado).Errors.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { Field = "finalidade", Error = new { Code = DocumentoAPublicarErrorCodes.FinalidadeInvalida } });

    [Fact(DisplayName = "Nenhum envio produz chave no caminho dos anexos do resultado, qualquer que seja a finalidade")]
    public void IniciarPendente_TodaFinalidade_NaoAlcancaOCaminhoDosAnexosDoResultado()
    {
        DocumentoAPublicar[] enviados = [.. Enum.GetValues<FinalidadeDoDocumento>().Select(Iniciar)
            .Where(static resultado => resultado.IsSuccess).Select(static resultado => resultado.Value!)];

        enviados.Select(static d => d.Finalidade).Should().Equal(
            FinalidadeDoDocumento.DocumentoDoEdital, FinalidadeDoDocumento.AnexoDoEdital, FinalidadeDoDocumento.DocumentoDeAto);
        enviados.SelectMany(static d => new[] { d.ObjectKey, d.ChaveDefinitivaPrevista }).Should()
            .OnlyContain(static chave => chave.StartsWith("selecao/documentos-a-publicar/", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "A lista assinada nasce pendente, ligada ao PDF gerado, com o nome dele e no caminho dos documentos a publicar")]
    public void IniciarAssinado_PdfGeradoEGravado_NascePendenteLigadoAoGerado()
    {
        DocumentoAPublicar gerado = Gravado(FormatoDeDocumento.Pdf);

        DocumentoAPublicar assinado = DocumentoAPublicar.IniciarAssinado(gerado, TimeProvider.System, TimeSpan.FromMinutes(15));

        (assinado.Finalidade, assinado.Formato, assinado.Situacao, assinado.ArquivoGeradoId).Should()
            .Be((FinalidadeDoDocumento.ListaAssinada, FormatoDeDocumento.Pdf, StatusArquivoEnviado.Pendente, gerado.Id));
        (assinado.ProcessoSeletivoId, assinado.NomeArquivo).Should().Be((gerado.ProcessoSeletivoId, gerado.NomeArquivo));
        assinado.ObjectKey.Should().StartWith("selecao/documentos-a-publicar/");
        assinado.ChaveDefinitivaPrevista.Should().StartWith("selecao/documentos-a-publicar/").And.NotBe(gerado.ChaveDefinitivaPrevista);
    }

    [Fact(DisplayName = "Só o PDF gerado e já gravado recebe assinatura")]
    public void IniciarAssinado_OutroArquivo_Recusa()
    {
        DocumentoAPublicar[] outros =
        [
            Gravado(FormatoDeDocumento.Ods),
            DocumentoAPublicar.IniciarGerado(Processo, "Anexo I", FormatoDeDocumento.Pdf, Prazo),
            Iniciar(FinalidadeDoDocumento.DocumentoDeAto).Value!,
        ];

        foreach (DocumentoAPublicar outro in outros)
        {
            FluentActions.Invoking(() => DocumentoAPublicar.IniciarAssinado(outro, TimeProvider.System, TimeSpan.FromMinutes(15)))
                .Should().Throw<ArgumentException>();
        }
    }

    [Fact(DisplayName = "O envio comum com a finalidade da lista assinada é recusado, e as rotas comuns não a aceitam")]
    public void IniciarPendente_ListaAssinada_Recusa()
    {
        Iniciar(FinalidadeDoDocumento.ListaAssinada).Errors.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { Field = "finalidade", Error = new { Code = DocumentoAPublicarErrorCodes.FinalidadeInvalida } });
        FinalidadesDeDocumento.AceitaNasRotasDeDocumentosAPublicar(FinalidadeDoDocumento.ListaAssinada).Should().BeFalse();
    }

    private static DocumentoAPublicar Gravado(FormatoDeDocumento formato)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarGerado(Processo, "Anexo I", formato, Prazo);
        documento.RegistrarGerado(2048, Hash, GeradoEm);
        return documento;
    }

    private static Result<DocumentoAPublicar> Iniciar(FinalidadeDoDocumento finalidade) => DocumentoAPublicar.IniciarPendente(
        Processo, finalidade, "Anexo I", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15));
}
