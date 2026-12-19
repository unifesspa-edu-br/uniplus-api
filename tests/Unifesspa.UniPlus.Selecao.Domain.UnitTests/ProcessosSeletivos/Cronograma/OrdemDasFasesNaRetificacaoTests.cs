namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

public sealed class OrdemDasFasesNaRetificacaoTests
{
    public static TheoryData<int?[], int[]> Exemplos => new()
    {
        { [1, null, 3, 4], [1, 2, 3, 4] },
        { [1, 2, null], [1, 2, 3] },
        { [1, null, 2, 3], [1, 2, 3, 4] },
        { [null, 1, 2], [1, 2, 3] },
        { [1, null, null, 2, 5], [1, 2, 3, 4, 5] },
        { [2, null, 6], [2, 3, 6] },
        { [], [] },
        { [null], [1] },
    };

    [Theory]
    [MemberData(nameof(Exemplos))]
    public void Calcular_FasesNaOrdemDoDocumento_AtribuiAsOrdens(int?[] entrada, int[] esperada)
    {
        OrdemDasFasesNaRetificacao.Calcular(entrada).Should().Equal(esperada);
    }

    [Fact]
    public void Calcular_OrdensExistentesNaoCrescentes_RetornaNulo()
    {
        OrdemDasFasesNaRetificacao.Calcular([2, null, 1]).Should().BeNull();
    }
}
