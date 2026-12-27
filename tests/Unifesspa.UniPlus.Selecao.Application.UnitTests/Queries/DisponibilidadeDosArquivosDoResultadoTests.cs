namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class DisponibilidadeDosArquivosDoResultadoTests
{
    [Fact(DisplayName = "A planilha citada não torna o PDF indisponível")]
    public async Task Recusa_PlanilhaCitada_MantemPdfDisponivel()
    {
        CenarioDoDocumentoDoResultado c = await CriarAsync();
        Guid planilha = c.Documento.Arquivos.First(a => a.Formato == FormatoDeDocumento.Ods).DocumentoAPublicarId;
        c.Atos.ListarDocumentosJaUsadosAsync(c.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => new HashSet<Guid>(chamada.ArgAt<IReadOnlyCollection<Guid>>(1).Where(id => id == planilha)));
        (await c.Disponibilidade().RecusaAsync(c.Documento, Pdf(c), null, default)).Should().BeNull();
    }

    [Fact(DisplayName = "O assinado citado torna indisponíveis o PDF e o outro assinado, mas conserva a planilha")]
    public async Task Recusa_AssinadoCitado_ConservaApenasAssinadoCitadoEPlanilha()
    {
        CenarioDoDocumentoDoResultado c = await CriarAsync();
        DocumentoAPublicar gerado = c.ArquivosGerados.Single(a => a.Id == Pdf(c).DocumentoAPublicarId);
        DocumentoAPublicar citado = DocumentoAPublicar.IniciarAssinado(gerado, c.Relogio, TimeSpan.FromMinutes(15));
        DocumentoAPublicar outro = DocumentoAPublicar.IniciarAssinado(gerado, c.Relogio, TimeSpan.FromMinutes(15));
        c.Arquivos.ListarAssinadosDosArquivosAsync(c.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([citado, outro]);
        c.Atos.ListarDocumentosJaUsadosAsync(c.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { citado.Id });
        (await c.Disponibilidade().RecusaAsync(c.Documento, Pdf(c), null, default))!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.ArquivoApagado);
        (await c.Disponibilidade().RecusaAsync(c.Documento, Pdf(c), outro.Id, default))!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.ArquivoApagado);
        (await c.Disponibilidade().RecusaAsync(c.Documento, Pdf(c), citado.Id, default)).Should().BeNull();
        (await c.Disponibilidade().RecusaAsync(c.Documento, c.Documento.Arquivos.First(a => a.Formato == FormatoDeDocumento.Ods), null, default)).Should().BeNull();
    }

    private static async Task<CenarioDoDocumentoDoResultado> CriarAsync()
    {
        CenarioDoDocumentoDoResultado c = await CenarioDoDocumentoDoResultado.CriarAsync();
        c.Concluir();
        return c;
    }

    private static ArquivoDoResultado Pdf(CenarioDoDocumentoDoResultado c) =>
        c.Documento.Arquivos.First(a => a.Formato == FormatoDeDocumento.Pdf);
}
