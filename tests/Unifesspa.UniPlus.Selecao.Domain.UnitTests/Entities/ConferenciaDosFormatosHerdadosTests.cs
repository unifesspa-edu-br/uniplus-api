namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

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
        Dictionary<Guid, PadraoDeArquivoDoTipo> padroes = new() { [comFormatoIncompativel.Id] = new(["PDF"], ["DOCX — Documento do Word"], 100) };
        OrigemNoDocumento origem = OrigemNoDocumento.DasPosicoes(new Dictionary<string, IReadOnlyList<int>> { ["exigencias"] = [1, 0] });

        IReadOnlyList<Unifesspa.UniPlus.Kernel.Results.FieldError> recusas = ConferenciaDosFormatosHerdados.Conferir(exigencias, padroes);

        PonteiroNoDocumento.Converter(recusas, origem).Should().ContainSingle().Which.Field
            .Should().Be($"/documentosExigidos/exigencias/{posicaoNoDocumento}/formatosPermitidos");
    }

    [Fact]
    public void Conferir_DuasExigenciasDoMesmoTipo_ConfereSoAQueTemPadrao()
    {
        CopiaDoTipoDeDocumento tipo = new(Guid.CreateVersion7(), "LAUDO", "Laudo médico", "CAT", ProtecaoDoDocumentoDeTeste.Pessoal);
        DocumentoExigido semPadrao = Exigencia(true, false, tipo);
        DocumentoExigido comPadrao = Exigencia(true, false, tipo);
        Dictionary<Guid, PadraoDeArquivoDoTipo> padroes = new() { [comPadrao.Id] = new(["PDF"], ["DOCX — Documento do Word"], 100) };

        IReadOnlyList<Unifesspa.UniPlus.Kernel.Results.FieldError> recusas = ConferenciaDosFormatosHerdados.Conferir([semPadrao, comPadrao], padroes);

        recusas.Should().ContainSingle().Which.Field.Should().Be("exigencias[1].formatosPermitidos");
    }

    private static DocumentoExigido Exigencia(bool formatosHerdados, bool tamanhoHerdado, CopiaDoTipoDeDocumento? tipo = null)
    {
        FormatosPermitidos formatos = FormatosPermitidos.Criar(false, [("PDF", null)]).Value!;
        DocumentoExigidoBuilder construtor = new();
        return (tipo is null ? construtor : construtor.ComTipo(tipo)).ComRequisitos(new RequisitosDoDocumento(formatos, 10_485_760, null, null)
        {
            FormatosHerdados = formatosHerdados,
            TamanhoHerdado = tamanhoHerdado,
        }).Construir();
    }
}
