namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

public sealed class BancasRetiradasNoDocumentoPreparadoTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DoProcesso_BancaAusenteOuPresente_DevolveSomenteARetirada(bool presente)
    {
        CenarioDoDocumentoDeRetificacaoQueRetiraBanca cenario = new();
        DocumentoDaRetificacao documento = cenario.PrepararDocumento(presente);
        documento.BancasRetiradas.Select(item => item.Id).Should().BeEquivalentTo(presente ? [] : new[] { cenario.Banca.Id });
    }
}
