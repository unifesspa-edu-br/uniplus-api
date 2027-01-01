namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A espera por dado de fase posterior nomeia a exigência e, quando vale para só uma pessoa da família, a pessoa.</summary>
public sealed class ExigenciasQueAguardamDadosTests
{
    [Fact(DisplayName = "Nenhuma espera não espera nada")]
    public void Nenhuma_NaoEspera()
    {
        Guid exigencia = Guid.CreateVersion7();

        ExigenciasQueAguardamDados.Nenhuma.Aguarda(exigencia, null).Should().BeFalse();
        ExigenciasQueAguardamDados.Nenhuma.Aguarda(exigencia, "pessoa").Should().BeFalse();
    }

    [Fact(DisplayName = "A espera de todas vale para qualquer pessoa")]
    public void DeTodasAsPessoas_ValeParaQualquerPessoa()
    {
        Guid exigencia = Guid.CreateVersion7();
        ExigenciasQueAguardamDados esperas = ExigenciasQueAguardamDados.DeTodasAsPessoas([exigencia]);

        esperas.Aguarda(exigencia, null).Should().BeTrue();
        esperas.Aguarda(exigencia, "pessoa").Should().BeTrue();
        esperas.Aguarda(Guid.CreateVersion7(), null).Should().BeFalse();
    }

    [Fact(DisplayName = "A espera de uma pessoa vale só para ela")]
    public void De_ValeSoParaAPessoaInformada()
    {
        Guid exigencia = Guid.CreateVersion7();
        ExigenciasQueAguardamDados esperas = ExigenciasQueAguardamDados.De([(exigencia, "m1")]);

        esperas.Aguarda(exigencia, "m1").Should().BeTrue();
        esperas.Aguarda(exigencia, "m2").Should().BeFalse();
        esperas.Aguarda(exigencia, null).Should().BeFalse();
        esperas.Aguarda(Guid.CreateVersion7(), "m1").Should().BeFalse();
    }
}
