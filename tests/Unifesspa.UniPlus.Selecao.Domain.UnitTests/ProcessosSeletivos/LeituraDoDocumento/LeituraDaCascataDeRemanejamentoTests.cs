namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.VagasDoDocumentoDeTeste;

public sealed class LeituraDaCascataDeRemanejamentoTests
{
    private static CascataLida Ler(CascataNoDocumento? cascata) => LeituraDaCascataDeRemanejamento.Ler(cascata, Cadastros());

    [Fact(DisplayName = "O bloco ausente não tem cascata nem recusa")]
    public void BlocoAusente_NaoTemCascataNemRecusa()
    {
        CascataLida lida = Ler(null);

        lida.Cascata.Should().BeNull();
        lida.Recusadas.Should().BeEmpty();
    }

}
