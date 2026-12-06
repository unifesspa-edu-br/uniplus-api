namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class CadastrosCitadosNoDocumentoCopiasTests
{
    [Fact]
    public void Regra_BuscadaDuasVezes_DevolveCopiasIguaisComReferenciasDistintas()
    {
        RegraDoCatalogoCitada item = new(TipoRegra.ConvencaoContagemPrazo, ReferenciaRegra.De(CodigoDaConvencao, "v1", new string('a', 64)), default);
        CadastrosCitadosNoDocumento cadastros = new(LidoEm) { Catalogo = new() { Regras = new Dictionary<(string, string), RegraDoCatalogoCitada> { [(CodigoDaConvencao, "v1")] = item } } };
        RegraDoCatalogoCitada primeira = cadastros.Regra(CodigoDaConvencao, "v1")!;
        RegraDoCatalogoCitada segunda = cadastros.Regra(CodigoDaConvencao, "v1")!;

        primeira.Should().NotBeSameAs(segunda);
        primeira.Should().Be(segunda);
        primeira.Referencia.Should().NotBeSameAs(segunda.Referencia);
    }

    [Fact]
    public void TipoDeBanca_BuscadoDuasVezes_DevolveCopiasIguais()
    {
        TipoDeBancaCopiado item = new(Guid.Parse("11111111-1111-1111-1111-111111111111"), TipoDeBanca.AnaliseDeRecursos,
            "Banca", PapelDaBanca.JulgaAPrimeiraInstancia, false, false, [TipoMotivoDeDecisao.NotaDaEtapa]);
        CadastrosCitadosNoDocumento cadastros = new(LidoEm) { TiposDeBanca = new Dictionary<string, TipoDeBancaCopiado> { ["ANALISE_RECURSOS"] = item } };
        TipoDeBancaCopiado primeira = cadastros.TipoDeBanca("ANALISE_RECURSOS")!;
        TipoDeBancaCopiado segunda = cadastros.TipoDeBanca("ANALISE_RECURSOS")!;

        primeira.Should().NotBeSameAs(segunda);
        primeira.Should().Be(segunda);
    }

    [Fact]
    public void TipoDeEtapa_BuscadoDuasVezes_DevolveCopiasIguais()
    {
        TipoEtapaSnapshot item = TipoEtapaSnapshot.Criar(Guid.Parse("11111111-1111-1111-1111-111111111111"), "PROVA", "Prova", true, true, false, true).Value!;
        CadastrosCitadosNoDocumento cadastros = new(LidoEm) { TiposDeEtapa = new Dictionary<string, TipoEtapaSnapshot> { ["PROVA"] = item } };
        TipoEtapaSnapshot primeira = cadastros.TipoDeEtapa("PROVA")!;
        TipoEtapaSnapshot segunda = cadastros.TipoDeEtapa("PROVA")!;

        primeira.Should().NotBeSameAs(segunda);
        primeira.Should().Be(segunda);
    }

    [Fact]
    public void ReferenciaDemografica_BuscadaDuasVezes_DevolveCopiasIguais()
    {
        ReferenciaReservaDemograficaSnapshot item = ReferenciaReservaDemograficaSnapshot.Criar(Guid.Parse("11111111-1111-1111-1111-111111111111"), "CENSO", 40, 5, 10, "Lei").Value!;
        CadastrosCitadosNoDocumento cadastros = new(LidoEm) { VagasEExigencias = new() { ReferenciasDemograficas = new Dictionary<string, ReferenciaReservaDemograficaSnapshot> { ["CENSO"] = item } } };
        ReferenciaReservaDemograficaSnapshot primeira = cadastros.ReferenciaDemografica("CENSO")!;
        ReferenciaReservaDemograficaSnapshot segunda = cadastros.ReferenciaDemografica("CENSO")!;

        primeira.Should().NotBeSameAs(segunda);
        primeira.Should().Be(segunda);
    }
}
