namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class PadraoDoTipoNaAplicacaoDoModeloTests
{
    [Fact]
    public async Task Handle_TipoComDoisFormatosNaoRecebidos_IdentificaCadaFormato()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.FaseDoCronograma("INSCRICAO");
        cenario.DeclararAtendimentoEspecializado(["PDF", "DOCX", "ODT"]);
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(ModeloComDocumentos(DocumentoDoModelo("LAUDO_MEDICO", "PCD")));
        resultado.Errors.Select(erro => (erro.Error.Code, erro.Error.Message)).Should().Equal(
            ("DocumentoExigido.FormatoDoTipoForaDoEnvio", "No item 1 da lista: O tipo de documento aceita DOCX — Documento Word, formato que o envio da inscrição não recebe. Informe os formatos da exigência ou ajuste o tipo de documento."),
            ("DocumentoExigido.FormatoDoTipoForaDoEnvio", "No item 1 da lista: O tipo de documento aceita ODT — Documento OpenDocument, formato que o envio da inscrição não recebe. Informe os formatos da exigência ou ajuste o tipo de documento."));
    }

    [Fact]
    public async Task Handle_TamanhoHerdadoAcimaDoTeto_Recusa()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.FaseDoCronograma("INSCRICAO");
        cenario.DeclararAtendimentoEspecializado(["PDF"], 25 * 1024 * 1024);
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(ModeloComDocumentos(DocumentoDoModelo("LAUDO_MEDICO", "PCD")));
        resultado.Errors.Should().Contain(erro => erro.Error.Message.Contains("25 MB", StringComparison.Ordinal)
            && erro.Error.Message.Contains("20 MB", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_TipoComFormatosMistos_ExigeFormatosProprios(bool formatosProprios)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.FaseDoCronograma("INSCRICAO");
        cenario.DeclararAtendimentoEspecializado(["PDF", "JPEG", "PNG", "DOCX", "ODT", "XLSX", "ODS"]);
        DocumentoExigidoDoModeloInput documento = DocumentoDoModelo("LAUDO_MEDICO", "PCD") with
        {
            Requisitos = formatosProprios ? new(FormatosPermitidos: ["PDF"]) : null,
        };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(ModeloComDocumentos(documento));
        resultado.IsSuccess.Should().Be(formatosProprios);
        if (!formatosProprios)
        {
            resultado.Errors.Should().Contain(erro => erro.Field != null && erro.Field.StartsWith("modelo.conjuntoDeDocumentos.documentosExigidos[0]", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void PadraoDeArquivo_TamanhoMaiorQueInt_ConservaValorParaConferencia()
    {
        TipoDocumentoView tipo = new(Guid.CreateVersion7(), "TIPO", "Tipo", "SAUDE", new(ClassificacaoDeProtecao.Pessoal, "Finalidade", "HIPOTESE", true), new([new("PDF", "PDF")], 4_294_967_296L));
        ((long)CopiaDosCadastrosDasVagas.PadraoDeArquivo(tipo).TamanhoMaximoBytes).Should().Be(4_294_967_296L);
    }

    [Theory]
    [InlineData(4_294_967_296L, 4_294_967_296L)]
    [InlineData(31_457_280L, 31_457_280L)]
    [InlineData(2_097_152L, 2_097_152)]
    public void PadraoDeArquivo_TamanhoDoTipo_CopiaSemCortar(long tamanho, long esperado)
    {
        TipoDocumentoView tipo = new(Guid.CreateVersion7(), "TIPO", "Tipo", "SAUDE", new(ClassificacaoDeProtecao.Pessoal, "Finalidade", "HIPOTESE", true), new([new("PDF", "PDF")], tamanho));

        CopiaDosCadastrosDasVagas.PadraoDeArquivo(tipo)!.TamanhoMaximoBytes.Should().Be(esperado);
    }
}
