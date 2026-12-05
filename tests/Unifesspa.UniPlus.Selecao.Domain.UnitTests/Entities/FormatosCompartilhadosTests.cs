namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class FormatosCompartilhadosTests
{
    [Theory]
    [InlineData(TiposDeMidiaDeArquivo.Xlsx)]
    [InlineData(TiposDeMidiaDeArquivo.Ods)]
    public void IniciarPendente_PlanilhaNoDocumento_RecusaTipoDeMidia(string tipoDeMidia)
    {
        Result<DocumentoAPublicar> resultado = DocumentoAPublicar.IniciarPendente(Guid.NewGuid(), FinalidadeDoDocumento.DocumentoDoEdital, "arquivo", tipoDeMidia, new RelogioFixo(DateTimeOffset.UnixEpoch), TimeSpan.FromMinutes(15));
        resultado.Errors.Should().Contain(erro => erro.Error.Code == DocumentoAPublicarErrorCodes.TipoDeMidiaNaoAceito);
    }

    [Theory]
    [InlineData("XLSX")]
    [InlineData("ODS")]
    public void IniciarPendente_PlanilhaNoModelo_RecusaFormato(string formato)
    {
        Result<ModeloDeDocumento> resultado = ModeloDeDocumento.IniciarPendente(Guid.NewGuid(), "modelo", formato, new RelogioFixo(DateTimeOffset.UnixEpoch), TimeSpan.FromMinutes(15));
        resultado.Errors.Should().Contain(erro => erro.Error.Code == ModeloDeDocumentoErrorCodes.FormatoNaoEditavel);
    }

    [Theory]
    [InlineData(FormatoDeDocumento.Docx)]
    [InlineData(FormatoDeDocumento.Odt)]
    [InlineData(FormatoDeDocumento.Pdf)]
    public void Extensao_FormatoDaSelecao_IgualAoCodigoMinusculo(FormatoDeDocumento formato) =>
        FormatosDeArquivo.Extensao(FormatosDeDocumento.ParaFormatoDeArquivo(formato)).Should().Be(formato.Codigo().ToLowerInvariant());
}
