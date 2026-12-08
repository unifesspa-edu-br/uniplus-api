namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;

public sealed class PaginasRecusadasNoDocumentoTests
{
    [Fact]
    public void Ler_RevisaoRepetidaComTituloVazio_DevolveAmbas()
    {
        FormularioNoDocumento formulario = DoFormulario(0) with
        {
            Paginas = [new(0, "REVISAO", "BLOCO") { Bloco = "REVISAO_E_ACEITE", Titulo = "Revisão" },
                new(1, "OUTRA", "BLOCO") { Bloco = "REVISAO_E_ACEITE", Titulo = "" }],
        };
        Causas(Ler(formulario)).Should().Equal(
            ("/formularios/0/paginas/1/apresentacao/titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido),
            ("/formularios/0/paginas/1/bloco", EstruturaFormularioErrorCodes.BlocoRepetido));
    }
}
