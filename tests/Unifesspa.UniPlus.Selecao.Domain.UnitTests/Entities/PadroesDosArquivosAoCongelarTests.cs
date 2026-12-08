namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PadroesDosArquivosAoCongelarTests
{
    [Theory(DisplayName = "O congelamento atualiza somente os requisitos herdados")]
    [InlineData(true, false, FormatoPermitido.Jpeg, 10_485_760)]
    [InlineData(false, true, FormatoPermitido.Pdf, 5_242_880)]
    public void Congelar_AtualizaSomenteCamposHerdados(
        bool formatosHerdados, bool tamanhoHerdado, FormatoPermitido formato, int tamanho)
    {
        DocumentoExigido exigencia = Exigencia(formatosHerdados, tamanhoHerdado);
        Dictionary<Guid, PadraoDeArquivoDoTipo> padrao = new()
        {
            [exigencia.TipoDocumentoOrigemId] = new(["JPEG"], 5_242_880),
        };

        PadroesDosArquivosAoCongelar plano = PadroesDosArquivosAoCongelar.Planejar([exigencia], padrao);

        plano.Aplicar();
        exigencia.FormatosPermitidos.Lista.Should().ContainSingle().Which.Formato.Should().Be(formato);
        exigencia.TamanhoMaximoBytes.Should().Be(tamanho);
    }

    [Fact]
    public void Planejar_TamanhoHerdadoAcimaDoInteiro_RetornaMudancaSemTamanho()
    {
        DocumentoExigido exigencia = Exigencia(false, true);
        Dictionary<Guid, PadraoDeArquivoDoTipo> padroes = new()
        {
            [exigencia.TipoDocumentoOrigemId] = new(["PDF"], (long)int.MaxValue + 1),
        };

        PadroesDosArquivosAoCongelar plano = PadroesDosArquivosAoCongelar.Planejar([exigencia], padroes);

        plano.Mudancas.Should().ContainSingle().Which.Tamanho.Should().BeNull();
    }

    private static DocumentoExigido Exigencia(bool formatosHerdados, bool tamanhoHerdado)
    {
        FormatosPermitidos formatos = FormatosPermitidos.Criar(false, [("PDF", null)]).Value!;
        return new DocumentoExigidoBuilder().ComRequisitos(new RequisitosDoDocumento(formatos, 10_485_760, null, null)
        {
            FormatosHerdados = formatosHerdados,
            TamanhoHerdado = tamanhoHerdado,
        }).Construir();
    }
}
