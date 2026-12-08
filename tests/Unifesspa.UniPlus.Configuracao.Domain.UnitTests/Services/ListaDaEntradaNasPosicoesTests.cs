namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ListaDaEntradaNasPosicoesTests
{
    [Fact]
    public void NasPosicoes_ListasComLacunas_PreservaOrdemECodigos()
    {
        DomainError erro = new("Teste.Recusa", "Recusa de teste.");
        FieldError[] recusas = [new("itens[0].codigo", erro), new("grupos[0]", erro), new(null, erro)];

        IEnumerable<FieldError> traduzidas = ListaDaEntrada.NasPosicoes(recusas, new("itens", [2]), new("grupos", [3]));

        traduzidas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[2].codigo", "Teste.Recusa"), ("grupos[3]", "Teste.Recusa"), (null, "Teste.Recusa"));
    }
}
