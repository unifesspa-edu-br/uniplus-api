namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConferenciaDosFormatosHerdadosTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void Conferir_ExigenciasEmOutraOrdem_ApontaFormatoDaExigenciaCorreta(int indice, int posicaoNoDocumento)
    {
        DocumentoExigido comFormatoIncompativel = Exigencia(true, false);
        DocumentoExigido outra = Exigencia(false, false);
        DocumentoExigido[] exigencias = indice == 0 ? [comFormatoIncompativel, outra] : [outra, comFormatoIncompativel];
        Dictionary<Guid, PadraoDeArquivoDoTipo> padroes = new() { [comFormatoIncompativel.TipoDocumentoOrigemId] = new(["PDF"], ["DOCX — Documento do Word"], 100) };
        OrigemNoDocumento origem = OrigemNoDocumento.DasPosicoes(new Dictionary<string, IReadOnlyList<int>> { ["exigencias"] = [1, 0] });

        IReadOnlyList<Unifesspa.UniPlus.Kernel.Results.FieldError> recusas = ConferenciaDosFormatosHerdados.Conferir(exigencias, padroes);

        PonteiroNoDocumento.Converter(recusas, origem).Should().ContainSingle().Which.Field
            .Should().Be($"/documentosExigidos/exigencias/{posicaoNoDocumento}/formatosPermitidos");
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
