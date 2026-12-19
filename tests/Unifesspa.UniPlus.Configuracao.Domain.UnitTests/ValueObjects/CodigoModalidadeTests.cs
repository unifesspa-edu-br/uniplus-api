namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

public sealed class CodigoModalidadeTests
{
    [Theory(DisplayName = "Os 12 códigos do catálogo legal fixo são reconhecidos como protegidos")]
    [InlineData("AC")]
    [InlineData("AC_PCD")]
    [InlineData("LB_PPI")]
    [InlineData("LB_Q")]
    [InlineData("LB_PCD")]
    [InlineData("LB_EP")]
    [InlineData("LI_PPI")]
    [InlineData("LI_Q")]
    [InlineData("LI_PCD")]
    [InlineData("LI_EP")]
    [InlineData("AC_I")]
    [InlineData("AC_Q")]
    public void EhLegalFixa_CodigoDoCatalogo_Verdadeiro(string codigo)
    {
        CodigoModalidade vo = CodigoModalidade.Criar(codigo).Value!;

        vo.EhLegalFixa.Should().BeTrue();
    }

    [Theory(DisplayName = "Código institucional não é protegido")]
    [InlineData("PCD_PURO")]
    [InlineData("PSIQ_INDIGENA")]
    [InlineData("PSVR_AMPLA")]
    [InlineData("SUP")]
    [InlineData("LB")]
    [InlineData("LB_PPI2")]
    public void EhLegalFixa_CodigoInstitucional_Falso(string codigo)
    {
        CodigoModalidade vo = CodigoModalidade.Criar(codigo).Value!;

        vo.EhLegalFixa.Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Criar_SemCodigo_RecusaComoObrigatorio(string? codigo) =>
        CodigoModalidade.Criar(codigo).Error!.Code.Should().Be(ModalidadeErrorCodes.CodigoObrigatorio);

    [Fact]
    public void Criar_CodigoAcimaDoLimite_Recusa() =>
        CodigoModalidade.Criar(new string('A', 61)).Error!.Code.Should().Be(ModalidadeErrorCodes.CodigoFormatoInvalido);

    [Theory]
    [InlineData("lb_ppi")]
    [InlineData("1X")]
    [InlineData("_X")]
    [InlineData(" X ")]
    [InlineData("A__B")]
    public void Criar_FormatoInvalido_Recusa(string codigo) =>
        CodigoModalidade.Criar(codigo).IsFailure.Should().BeTrue();

    [Fact]
    public void Criar_UmaLetra_Aceita() => CodigoModalidade.Criar("A").IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "O catálogo legal fixo tem exatamente doze códigos")]
    public void CodigosLegaisFixos_TemDozeItens() =>
        CodigoModalidade.CodigosLegaisFixos.Should().HaveCount(12,
            "as oito modalidades da Lei 12.711/2012, a ampla concorrência, a reserva de "
            + "pessoa com deficiência e as duas vagas por acréscimo do PSIQ");

}
