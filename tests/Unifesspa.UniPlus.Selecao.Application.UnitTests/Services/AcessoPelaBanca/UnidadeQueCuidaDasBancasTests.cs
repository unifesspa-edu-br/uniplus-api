namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class UnidadeQueCuidaDasBancasTests
{
    private readonly Guid _fase = Guid.CreateVersion7();
    private readonly Guid _daFase = Guid.CreateVersion7();
    private readonly Guid _declarada = Guid.CreateVersion7();

    [Fact(DisplayName = "A unidade que a etapa declara cuida das bancas dela, na mesma fase")]
    public void Da_ComDeclaracao_ValeADeclarada() =>
        UnidadeQueCuidaDasBancas.Da(_fase, _daFase, _declarada).Should().Be(new UnidadeDaFase(_fase, _declarada));

    [Fact(DisplayName = "Sem declaração na etapa, a unidade da fase cuida das bancas")]
    public void Da_SemDeclaracao_ValeADaFase() =>
        UnidadeQueCuidaDasBancas.Da(_fase, _daFase, null).Should().Be(new UnidadeDaFase(_fase, _daFase));

    [Fact(DisplayName = "A declaração da etapa vale mesmo quando a fase não tem unidade")]
    public void Da_FaseSemUnidadeComDeclaracao_ValeADeclarada() =>
        UnidadeQueCuidaDasBancas.Da(_fase, null, _declarada).Should().Be(new UnidadeDaFase(_fase, _declarada));

    [Fact(DisplayName = "Sem unidade na etapa e na fase, ninguém cuida das bancas")]
    public void Da_SemUnidadeAlguma_Nulo() =>
        UnidadeQueCuidaDasBancas.Da(_fase, null, null).Should().BeNull();
}
