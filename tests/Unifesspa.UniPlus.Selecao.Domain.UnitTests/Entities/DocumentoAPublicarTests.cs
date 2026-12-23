namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// O documento que o processo envia para publicar, com o nome que a pessoa recebe no download.
/// </summary>
public sealed class DocumentoAPublicarTests
{
    private static readonly Guid ProcessoSeletivoId = Guid.CreateVersion7();
    private static readonly TimeProvider Relogio = TimeProvider.System;

    [Fact]
    public void IniciarPendente_NomeComSubstitutoIsolado_RecusaNome()
    {
        Result<DocumentoAPublicar> resultado = DocumentoAPublicar.IniciarPendente(
            ProcessoSeletivoId, FinalidadeDoDocumento.AnexoDoEdital, "anexo\uD800", TiposDeMidiaDeArquivo.Pdf, Relogio, TimeSpan.FromMinutes(15));

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(DocumentoAPublicarErrorCodes.NomeArquivoInvalido);
    }

    [Fact(DisplayName = "IniciarPendente cria o registro em Pendente com ExpiraEm = agora + ttl, formato e nome")]
    public void IniciarPendente_CriaRegistroPendente()
    {
        TimeSpan ttl = TimeSpan.FromMinutes(15);

        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(
            ProcessoSeletivoId, FinalidadeDoDocumento.DocumentoDoEdital, "Edital 2027", TiposDeMidiaDeArquivo.Pdf, Relogio, ttl).Value!;

        documento.ProcessoSeletivoId.Should().Be(ProcessoSeletivoId);
        documento.Situacao.Should().Be(StatusArquivoEnviado.Pendente);
        documento.Formato.Should().Be(FormatoDeDocumento.Pdf);
        documento.NomeArquivo.Should().Be("Edital 2027.pdf");
        documento.ExpiraEm.Should().BeCloseTo(Relogio.GetUtcNow().Add(ttl), TimeSpan.FromSeconds(5));
        documento.HashSha256.Should().BeNull();
        documento.TamanhoBytes.Should().BeNull();
        documento.ConfirmadoEm.Should().BeNull();
        documento.ObjectKeyConfirmado.Should().BeNull();
    }

    [Theory(DisplayName = "O edital só admite PDF; o anexo e o documento de ato admitem PDF, DOCX e ODT")]
    [InlineData(FinalidadeDoDocumento.DocumentoDoEdital, TiposDeMidiaDeArquivo.Pdf, true)]
    [InlineData(FinalidadeDoDocumento.DocumentoDoEdital, TiposDeMidiaDeArquivo.Docx, false)]
    [InlineData(FinalidadeDoDocumento.DocumentoDoEdital, TiposDeMidiaDeArquivo.Odt, false)]
    [InlineData(FinalidadeDoDocumento.AnexoDoEdital, TiposDeMidiaDeArquivo.Pdf, true)]
    [InlineData(FinalidadeDoDocumento.AnexoDoEdital, TiposDeMidiaDeArquivo.Docx, true)]
    [InlineData(FinalidadeDoDocumento.AnexoDoEdital, TiposDeMidiaDeArquivo.Odt, true)]
    [InlineData(FinalidadeDoDocumento.DocumentoDeAto, TiposDeMidiaDeArquivo.Docx, true)]
    public void IniciarPendente_FormatoPorFinalidade(FinalidadeDoDocumento finalidade, string tipoDeMidia, bool aceito)
    {
        Result<DocumentoAPublicar> resultado = DocumentoAPublicar.IniciarPendente(
            ProcessoSeletivoId, finalidade, "documento", tipoDeMidia, Relogio, TimeSpan.FromMinutes(15));

        resultado.IsSuccess.Should().Be(aceito);
        if (aceito)
        {
            resultado.Value!.Finalidade.Should().Be(finalidade);
        }
        else
        {
            ConferirFormatoNaoAceitoParaAFinalidade(resultado);
        }
    }

    private static void ConferirFormatoNaoAceitoParaAFinalidade(Result<DocumentoAPublicar> resultado) =>
        resultado.Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Field = "tipoDeMidia",
            Error = new { Code = DocumentoAPublicarErrorCodes.FormatoNaoAceitoParaAFinalidade },
        });

    [Theory(DisplayName = "Finalidade ausente ou fora do catálogo é recusada")]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(99)]
    public void IniciarPendente_FinalidadeInvalida_Recusa(int? valor)
    {
        Result<DocumentoAPublicar> resultado = DocumentoAPublicar.IniciarPendente(
            ProcessoSeletivoId, (FinalidadeDoDocumento?)valor, "documento", TiposDeMidiaDeArquivo.Pdf, Relogio, TimeSpan.FromMinutes(15));

        resultado.Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Field = "finalidade",
            Error = new { Code = DocumentoAPublicarErrorCodes.FinalidadeInvalida },
        });
    }

    [Theory(DisplayName = "O tipo de mídia define o formato e a extensão da chave de envio e da chave da cópia gravada")]
    [InlineData(TiposDeMidiaDeArquivo.Pdf, FormatoDeDocumento.Pdf, "pdf")]
    [InlineData(TiposDeMidiaDeArquivo.Docx, FormatoDeDocumento.Docx, "docx")]
    [InlineData(TiposDeMidiaDeArquivo.Odt, FormatoDeDocumento.Odt, "odt")]
    public void IniciarPendente_FormatoPeloTipoDeMidia(string tipoDeMidia, FormatoDeDocumento formato, string extensao)
    {
        DocumentoAPublicar documento = Pendente(tipoDeMidia);
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(10, new string('a', 64), Relogio).IsSuccess.Should().BeTrue();

        documento.Formato.Should().Be(formato);
        documento.TipoDeMidia.Should().Be(tipoDeMidia);
        documento.ObjectKey.Should().EndWith($".{extensao}");
        documento.ObjectKeyConfirmado.Should().EndWith($"/confirmado.{extensao}");
        documento.NomeArquivo.Should().EndWith($".{extensao}");
    }

    [Theory(DisplayName = "Tipo de mídia fora da lista é recusado")]
    [InlineData("image/png")]
    [InlineData("application/msword")]
    [InlineData("application/pdf; charset=utf-8")]
    [InlineData("")]
    [InlineData(null)]
    public void IniciarPendente_TipoDeMidiaForaDaLista_Recusa(string? tipoDeMidia)
    {
        Result<DocumentoAPublicar> resultado = DocumentoAPublicar.IniciarPendente(
            ProcessoSeletivoId, FinalidadeDoDocumento.AnexoDoEdital, "anexo", tipoDeMidia, Relogio, TimeSpan.FromMinutes(15));

        resultado.Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Field = "tipoDeMidia",
            Error = new { Code = DocumentoAPublicarErrorCodes.TipoDeMidiaNaoAceito },
        });
    }

    [Theory(DisplayName = "Nome vazio, com separador de caminho ou caractere proibido é recusado")]
    [InlineData(" ")]
    [InlineData("../anexo")]
    [InlineData("anexo:1")]
    [InlineData("anexo\u0001")]
    public void IniciarPendente_NomeInvalido_Recusa(string nome)
    {
        Result<DocumentoAPublicar> resultado = DocumentoAPublicar.IniciarPendente(
            ProcessoSeletivoId, FinalidadeDoDocumento.AnexoDoEdital, nome, TiposDeMidiaDeArquivo.Docx, Relogio, TimeSpan.FromMinutes(15));

        resultado.Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Field = "nomeArquivo",
            Error = new { Code = DocumentoAPublicarErrorCodes.NomeArquivoInvalido },
        });
    }

    [Fact(DisplayName = "Tipo de mídia e nome inválidos são recusados juntos")]
    public void IniciarPendente_TipoDeMidiaENomeInvalidos_RecusasAcumulam()
    {
        Result<DocumentoAPublicar> resultado = DocumentoAPublicar.IniciarPendente(
            ProcessoSeletivoId, FinalidadeDoDocumento.AnexoDoEdital, "", "image/png", Relogio, TimeSpan.FromMinutes(15));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().BeEquivalentTo(
        [
            ("tipoDeMidia", DocumentoAPublicarErrorCodes.TipoDeMidiaNaoAceito),
            ("nomeArquivo", DocumentoAPublicarErrorCodes.NomeArquivoInvalido),
        ]);
    }

    [Fact(DisplayName = "O documento enviado para uma fase guarda a fase e é sempre documento de ato")]
    public void IniciarPendenteDaFase_GuardaAFaseEAFinalidadeDeAto()
    {
        Guid faseId = Guid.CreateVersion7();

        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendenteDaFase(
            ProcessoSeletivoId, faseId, "resultado", TiposDeMidiaDeArquivo.Pdf, Relogio, TimeSpan.FromMinutes(15)).Value!;

        documento.FaseId.Should().Be(faseId);
        documento.Finalidade.Should().Be(FinalidadeDoDocumento.DocumentoDeAto);
        documento.ProcessoSeletivoId.Should().Be(ProcessoSeletivoId);
        documento.Situacao.Should().Be(StatusArquivoEnviado.Pendente);
    }

    [Fact(DisplayName = "O documento enviado pela unidade dona não tem fase")]
    public void IniciarPendente_NaoTemFase() => Pendente(TiposDeMidiaDeArquivo.Pdf).FaseId.Should().BeNull();

    [Fact(DisplayName = "No envio para uma fase, o tipo de mídia e o nome inválidos são recusados juntos")]
    public void IniciarPendenteDaFase_TipoENomeInvalidos_SomaAsRecusas()
    {
        Result<DocumentoAPublicar> resultado = DocumentoAPublicar.IniciarPendenteDaFase(
            ProcessoSeletivoId, Guid.CreateVersion7(), " ", "image/png", Relogio, TimeSpan.FromMinutes(15));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().BeEquivalentTo(
        [
            ("tipoDeMidia", DocumentoAPublicarErrorCodes.TipoDeMidiaNaoAceito),
            ("nomeArquivo", DocumentoAPublicarErrorCodes.NomeArquivoInvalido),
        ]);
    }

    [Fact(DisplayName = "O resultado da verificação confirma o documento")]
    public void RegistrarVerificado_EmVerificacao_Finaliza()
    {
        DocumentoAPublicar documento = Pendente(TiposDeMidiaDeArquivo.Pdf);

        Result resultado = new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), Relogio);

        resultado.IsSuccess.Should().BeTrue();
        documento.Situacao.Should().Be(StatusArquivoEnviado.Confirmado);
        documento.TamanhoBytes.Should().Be(1024);
        documento.HashSha256.Should().Be(new string('a', 64));
        documento.ConfirmadoEm.Should().BeCloseTo(Relogio.GetUtcNow(), TimeSpan.FromSeconds(5));
    }

    [Fact(DisplayName = "A chave da cópia confirmada é determinística e existe desde o documento pendente")]
    public void ChaveDefinitivaPrevista_DeterministicaDesdeOPendente()
    {
        DocumentoAPublicar documento = Pendente(TiposDeMidiaDeArquivo.Pdf);

        documento.ObjectKeyConfirmado.Should().BeNull();
        documento.ChaveDefinitivaPrevista.Should().Be(
            $"selecao/documentos-a-publicar/{ProcessoSeletivoId:D}/{documento.Id:D}/confirmado.pdf");
        documento.ChaveDefinitivaPrevista.Should().NotBe(documento.ObjectKey);
    }

    [Fact(DisplayName = "A confirmação grava como chave da cópia a mesma chave que o pendente já calculava")]
    public void Confirmar_GravaAChaveDaCopiaGravadaCalculadaAntes()
    {
        DocumentoAPublicar documento = Pendente(TiposDeMidiaDeArquivo.Docx);
        string chaveCalculadaAntes = documento.ChaveDefinitivaPrevista;

        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), Relogio).IsSuccess.Should().BeTrue();

        documento.ObjectKeyConfirmado.Should().Be(chaveCalculadaAntes);
        documento.ChaveDefinitivaPrevista.Should().Be(chaveCalculadaAntes);
    }

    [Fact(DisplayName = "Confirmar um documento já confirmado é recusado (imutabilidade)")]
    public void Confirmar_DocumentoJaConfirmado_Recusa()
    {
        DocumentoAPublicar documento = Pendente(TiposDeMidiaDeArquivo.Pdf);
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), Relogio).IsSuccess.Should().BeTrue();

        Result resultado = documento.EnviarParaVerificacao("outro-etag");

        resultado.Errors.Should().ContainSingle(e => e.Error.Code == DocumentoAPublicarErrorCodes.StatusInvalidoParaConfirmacao);
        documento.TamanhoBytes.Should().Be(1024);
        documento.HashSha256.Should().Be(new string('a', 64));
    }

    private static DocumentoAPublicar Pendente(string tipoDeMidia) =>
        DocumentoAPublicar.IniciarPendente(ProcessoSeletivoId, FinalidadeDoDocumento.AnexoDoEdital, "anexo", tipoDeMidia, Relogio, TimeSpan.FromMinutes(15)).Value!;
}
