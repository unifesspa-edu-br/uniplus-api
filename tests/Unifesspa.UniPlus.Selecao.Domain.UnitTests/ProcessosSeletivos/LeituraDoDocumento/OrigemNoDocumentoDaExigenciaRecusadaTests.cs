namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ExigenciasLidasDeTeste;

public sealed class OrigemNoDocumentoDaExigenciaRecusadaTests
{
    [Fact]
    public void ExigenciaComFaseRecusadaETipoInexistente_TemCausaPropriaENaoContaComoDescarteSemCausa()
    {
        FaseNoDocumento[] fases = [Fase(0, FaseDeInscricao, "INSCRICAO"), Fase(1, "recusada", "INEXISTENTE")];
        ExigenciaNoDocumento exigencia = Exigencia(0, "documento", tipo: "INEXISTENTE", fase: "recusada");

        ExigenciasLidas lidas = Ler(new ExigenciasNoDocumento([exigencia], []), fases, []);

        lidas.Origem.LeituraDeixouExigenciaDeFora.Should().BeFalse();
        lidas.Origem.PartesRecusadas.Should().ContainSingle().Which.Causa.Field.Should().Be("/documentosExigidos/exigencias/0/tipoDocumentoCodigo");
    }
}
