namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ExigenciasLidasDeTeste;

public sealed class AdocaoDasExigenciasGravadasTests
{
    [Fact]
    public void Ler_ChaveGravada_AdotaInstancia()
    {
        DocumentoExigido gravada = Ler(Exigencia(0, "identidade")).Exigencias.DocumentosExigidos.Single();
        ExigenciasNoDocumento bloco = new([Exigencia(0, "identidade"), Exigencia(1, "outra")], []);
        var existentes = new Dictionary<string, DocumentoExigido>(StringComparer.Ordinal) { ["identidade"] = gravada };

        ExigenciasLidas lidas = Ler(bloco, Fases(), [], CadastrosDasExigencias(), existentes);

        lidas.Exigencias.DocumentosExigidos[0].Should().BeSameAs(gravada);
        lidas.Exigencias.DocumentosExigidos[1].Should().NotBeSameAs(gravada);
    }

    [Fact]
    public void Ler_ChaveGravadaComTipoDiferente_AdotaInstancia()
    {
        DocumentoExigido gravada = Ler(Exigencia(0, "identidade")).Exigencias.DocumentosExigidos.Single();
        ExigenciasNoDocumento bloco = new([Exigencia(0, "identidade", tipo: "INEXISTENTE")], []);
        var existentes = new Dictionary<string, DocumentoExigido>(StringComparer.Ordinal) { ["identidade"] = gravada };

        ExigenciasLidas lidas = Ler(bloco, Fases(), [], CadastrosDasExigencias(), existentes);

        lidas.Exigencias.DocumentosExigidos.Should().ContainSingle().Which.Should().BeSameAs(gravada);
        Causas(lidas).Should().BeEmpty();
    }
}
