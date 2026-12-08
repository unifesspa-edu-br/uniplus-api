namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;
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
    [Fact]
    public void Ler_TipoInexistenteESemFormatos_NaoInventaRecusaDeFormato()
    {
        ExigenciasLidas lidas = Ler(Exigencia(0, "documento", tipo: "INEXISTENTE").ComFormatos(null));

        Causas(lidas).Should().Equal(("/documentosExigidos/exigencias/0/tipoDocumentoCodigo", "DocumentoExigido.TipoDocumentoNaoEncontrado"));
    }

    [Fact]
    public void Ler_FormatoHerdadoForaDoEnvio_RecusaNoCampoDosFormatos()
    {
        CadastrosCitadosNoDocumento cadastros = CadastrosDasExigencias(new(["PDF"], ["DOCX"], 1000));
        ExigenciaNoDocumento exigencia = Exigencia(0, "documento").ComFormatos(null);

        ExigenciasLidas lidas = Ler(new ExigenciasNoDocumento([exigencia], []), Fases(), [Etapa(0, "prova", fase: FaseDeInscricao)], cadastros);

        Causas(lidas).Should().Equal(("/documentosExigidos/exigencias/0/formatosPermitidos", "DocumentoExigido.FormatoDoTipoForaDoEnvio"));
    }
}
