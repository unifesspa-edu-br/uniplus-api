namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class ArquivosAssinadosDoResultadoTests
{
    [Fact(DisplayName = "O assinado confirmado mais tarde prevalece sobre o criado depois")]
    public async Task UltimoConfirmado_CriadoDepoisConfirmadoAntes_EscolheConfirmacaoMaisRecente()
    {
        CenarioDaGeracaoDoDocumento c = new();
        await c.GerarAsync();
        ArquivoDoResultado pdf = c.Documento.Arquivos[0];
        DocumentoAPublicar gerado = c.Registrados.Single(a => a.Id == pdf.DocumentoAPublicarId);
        DocumentoAPublicar primeiro = Criar(gerado, c);
        DocumentoAPublicar segundo = Criar(gerado, c);
        Confirmar(segundo, c.Relogio.GetUtcNow());
        Confirmar(primeiro, c.Relogio.GetUtcNow().AddMinutes(1));
        ArquivosAssinadosDoResultado.UltimoConfirmado(pdf, [segundo, primeiro]).Should().BeSameAs(primeiro);
    }

    [Fact(DisplayName = "Confirmações no mesmo instante são ordenadas pelo identificador decrescente")]
    public async Task UltimoConfirmado_MesmoInstante_EscolheMaiorId()
    {
        CenarioDaGeracaoDoDocumento c = new();
        await c.GerarAsync();
        ArquivoDoResultado pdf = c.Documento.Arquivos[0];
        DocumentoAPublicar gerado = c.Registrados.Single(a => a.Id == pdf.DocumentoAPublicarId);
        DocumentoAPublicar primeiro = Criar(gerado, c);
        DocumentoAPublicar segundo = Criar(gerado, c);
        Confirmar(primeiro, c.Relogio.GetUtcNow());
        Confirmar(segundo, c.Relogio.GetUtcNow());
        DocumentoAPublicar maior = primeiro.Id.CompareTo(segundo.Id) > 0 ? primeiro : segundo;
        DocumentoAPublicar menor = ReferenceEquals(maior, primeiro) ? segundo : primeiro;
        ArquivosAssinadosDoResultado.UltimoConfirmado(pdf, [menor, maior]).Should().BeSameAs(maior);
    }

    private static DocumentoAPublicar Criar(DocumentoAPublicar gerado, CenarioDaGeracaoDoDocumento c) =>
        DocumentoAPublicar.IniciarAssinado(gerado, c.Relogio, TimeSpan.FromMinutes(15));

    private static void Confirmar(DocumentoAPublicar assinado, DateTimeOffset instante)
    {
        assinado.EnviarParaVerificacao("etag").IsSuccess.Should().BeTrue();
        assinado.RegistrarVerificado(2048, new string('e', 64), instante, assinado.ChaveDefinitivaPrevista, true).Should().BeTrue();
    }
}
