namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ApresentacaoNoEditalTests
{
    [Fact]
    public void DefinirApresentacaoNoEdital_AnexoPendente_GuardaOrdemENome()
    {
        DocumentoAPublicar documento = Criar(FinalidadeDoDocumento.AnexoDoEdital);

        documento.NomeNoEdital.Should().Be("arquivo.pdf");
        documento.DefinirApresentacaoNoEdital(1, "  Quadro de vagas  ");

        documento.ApresentacaoNoEdital.Should().Be(new ApresentacaoNoEdital(1, "Quadro de vagas.pdf"));
        documento.NomeNoEdital.Should().Be("Quadro de vagas.pdf");
    }

    private static DocumentoAPublicar Criar(FinalidadeDoDocumento finalidade) => DocumentoAPublicar.IniciarPendente(
        Guid.CreateVersion7(), finalidade, "arquivo", TiposDeMidiaDeArquivo.Pdf, new FakeTimeProvider(), TimeSpan.FromMinutes(15)).Value!;
}
