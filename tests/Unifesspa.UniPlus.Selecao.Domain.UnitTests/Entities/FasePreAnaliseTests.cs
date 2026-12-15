namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class FasePreAnaliseTests
{
    private static Result<FaseCronograma> Criar(string? chave) => FaseCronograma.Criar(
        ChaveLocal.Criar("fase").Value,
        new ModeloDeFase("FASE_TESTE", 1).Origem(),
        new DecisoesDeCronogramaDaFase(1, null, null, null) { EtapaDePreAnaliseChave = chave },
        new PublicacoesDaFase([], null), []);

    [Theory]
    [InlineData(null)]
    [InlineData("conferencia")]
    public void Criar_ChaveOpcional_Conserva(string? chave) => Criar(chave).Value!.EtapaDePreAnaliseChave.Should().Be(chave);

    [Fact]
    public void Criar_ChaveComMaisDe64Caracteres_RecusaFormato()
    {
        FieldError erro = Criar(new string('a', 65)).Errors.Should().ContainSingle().Subject;
        erro.Field.Should().Be("etapaDePreAnaliseChave");
        erro.Error.Code.Should().Be(ChaveLocal.CodigoDeErro);
    }
}
