namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

public sealed class PreenchimentoNoDocumentoTests
{
    private static VagasNoDocumento Lidas(string documento) => VagasDoDocumentoLidas.De(JsonNode.Parse(documento)!.AsObject());

    private static CodigosDasVagasEDasExigenciasCitados Codigos(VagasNoDocumento vagas) =>
        CodigosCitadosNasVagasENasExigencias.Em(new DeclaracoesDoDocumento(new(null, null, null, null, null, null, null), []) { Vagas = vagas });

    [Fact]
    public void Preenchimento_DestinosAusentesEListaVazia_SaoEquivalentes()
    {
        VagasNoDocumento ausente = Lidas("""{ "preenchimentoDasVagas": { "quadroDeRemanejamento": [{ "modalidadeCodigo": "AC" }] } }""");
        VagasNoDocumento vazio = Lidas("""{ "preenchimentoDasVagas": { "quadroDeRemanejamento": [{ "modalidadeCodigo": "AC", "destinos": [] }] } }""");

        ausente.Preenchimento!.QuadroDeRemanejamento[0]!.Destinos.Should().BeEmpty();
        vazio.Preenchimento!.QuadroDeRemanejamento[0]!.Destinos.Should().Equal(ausente.Preenchimento.QuadroDeRemanejamento[0]!.Destinos!);
    }

    [Fact]
    public void RemanejamentoAntigo_Sozinho_PreservaLeituraDoBlocoAntigo()
    {
        VagasNoDocumento vagas = Lidas("""{ "ordemDeRemanejamento": { "regra": { "codigo": "CRITERIO_FEDERAL", "versao": "v1" }, "destinoFinalCodigo": "AMPLA", "destinos": [{ "modalidadeOrigemCodigo": "COTA_B", "modalidadeDestinoCodigo": "COTA_A" }, { "modalidadeOrigemCodigo": "COTA_B", "modalidadeDestinoCodigo": "AMPLA" }] } }""");

        vagas.Preenchimento.Should().BeNull();
        vagas.Cascata!.Regra.Should().Be(new ReferenciaDeRegraNoDocumento("CRITERIO_FEDERAL", "v1"));
        vagas.Cascata.DestinoFinalCodigo.Should().Be("AMPLA");
        vagas.Cascata.Destinos.Should().Equal(new DestinoDaCascataNoDocumento(0, "COTA_B", "COTA_A"), new DestinoDaCascataNoDocumento(1, "COTA_B", "AMPLA"));
    }

    [Fact]
    public void Preenchimento_CitaTresRegrasEModalidades()
    {
        VagasNoDocumento vagas = new(null, [])
        {
            Preenchimento = new(new("OCUPACAO", "v1"), ["AC", "COTA"], new("QUADRO", "v2"),
                [new("COTA", ["AC", "DESTINO"])], new("MOMENTO", "v3")),
        };

        CodigosDasVagasEDasExigenciasCitados codigos = Codigos(vagas);
        codigos.Regras.Should().Equal(("OCUPACAO", "v1"), ("QUADRO", "v2"), ("MOMENTO", "v3"));
        codigos.Modalidades.Should().Equal("AC", "COTA", "DESTINO");
    }

}
