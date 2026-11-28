namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ExigenciasLidasDeTeste;

/// <summary>
/// A exigência que não traz a fase, o tipo de documento ou o formulário não lança: sai da lista e a falta é apontada como causa no
/// campo que falta.
/// </summary>
public sealed class ExigenciaSemCitacaoTests
{
    public static TheoryData<string> Campos => ["faseChave", "tipoDocumentoCodigo", "formularioCodigo"];

    [Theory(DisplayName = "A exigência sem um dos três campos de citação é recusada só nesse campo, sem exceção")]
    [MemberData(nameof(Campos))]
    public void ExigenciaSemOCampo_RecusaSoNoCampo(string campo)
    {
        ExigenciasLidas lidas = Ler(SemOCampo(campo));

        lidas.Exigencias.DocumentosExigidos.Should().BeEmpty();
        Causas(lidas).Select(static causa => causa.Ponteiro).Should().Equal($"/documentosExigidos/exigencias/0/{campo}");
    }

    private static ExigenciaNoDocumento SemOCampo(string campo) => campo switch
    {
        "faseChave" => Exigencia(0, "a", fase: null),
        "tipoDocumentoCodigo" => Exigencia(0, "a", tipo: null),
        _ => Exigencia(0, "a") with { FormularioCodigo = null },
    };
}
