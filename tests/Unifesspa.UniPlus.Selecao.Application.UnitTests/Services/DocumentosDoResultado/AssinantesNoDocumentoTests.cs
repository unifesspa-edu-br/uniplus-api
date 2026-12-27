namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AssinantesNoDocumentoTests
{
    [Theory(DisplayName = "O local e a data saem por extenso, e só o primeiro dia do mês é ordinal")]
    [InlineData(2027, 1, 1, "Marabá/PA, 1º de janeiro de 2027")]
    [InlineData(2026, 3, 9, "Marabá/PA, 9 de março de 2026")]
    [InlineData(2026, 12, 31, "Marabá/PA, 31 de dezembro de 2026")]
    public void LocalEData_CadaDia_PorExtenso(int ano, int mes, int dia, string esperado) =>
        AssinantesNoDocumento.LocalEData(ConfiguracaoPublicadaDeTeste.Localidade, new DateOnly(ano, mes, dia)).Should().Be(esperado);

    [Fact(DisplayName = "A data é o dia do pedido no fuso da instituição, e os nomes são os gravados no pedido, na ordem da lista")]
    public void Do_PedidoDepoisDaMeiaNoiteEmUtc_UsaODiaDaInstituicao()
    {
        DateTimeOffset pedidoEm = new(2027, 1, 23, 1, 0, 0, TimeSpan.Zero);

        string localEData = AssinantesNoDocumento
            .LocalEData(ConfiguracaoPublicadaDeTeste.Localidade, pedidoEm, new ResolvedorFusoDeTeste()).Value!;
        AssinantesDoDocumento assinantes = AssinantesNoDocumento.Do(localEData, OrigemDeTeste.Assinantes);

        assinantes.LocalEData.Should().Be("Marabá/PA, 22 de janeiro de 2027");
        assinantes.Nomes.Should().Equal("Pessoa Fictícia Um", "Pessoa Fictícia Três");
    }
}
