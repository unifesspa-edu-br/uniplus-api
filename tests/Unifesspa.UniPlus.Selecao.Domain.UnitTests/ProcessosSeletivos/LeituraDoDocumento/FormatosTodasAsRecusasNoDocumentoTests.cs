namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ExigenciasLidasDeTeste;

public sealed class FormatosTodasAsRecusasNoDocumentoTests
{
    [Fact]
    public void Ler_ItensInvalidos_ApontaCadaPosicao()
    {
        FormatosPermitidosNoDocumento formatos = new(false,
            [new(0, null, null), new(1, FormatoPermitido.Pdf, null), new(2, FormatoPermitido.Pdf, null)]);
        ExigenciasLidas lidas = Ler(Exigencia(0, "documento").ComFormatos(formatos));

        Causas(lidas).Should().Equal(
            ("/documentosExigidos/exigencias/0/formatosPermitidos/lista/0", "FormatosPermitidos.FormatoInvalido"),
            ("/documentosExigidos/exigencias/0/formatosPermitidos/lista/2", "FormatosPermitidos.FormatoDuplicado"));
    }
}
