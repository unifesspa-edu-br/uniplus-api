namespace Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;

public sealed class PartesDoAtoDaConcessaoTests
{
    [Fact(DisplayName = "O ato sem quem age é recusado ao ser montado, antes de chegar à trilha")]
    public void AtoDoAgente_SemAgente_Lanca()
    {
        Action montar = () => _ = new AtoDoAgente(null!, DateTimeOffset.UnixEpoch);

        montar.Should().Throw<ArgumentNullException>().WithParameterName("Agente");
    }

    [Fact(DisplayName = "O titular sem a pessoa é recusado ao ser montado")]
    public void TitularDaConcessao_SemPessoa_Lanca()
    {
        Action montar = () => _ = new TitularDaConcessao(null!, "leandro.viana@uniplus-test.local");

        montar.Should().Throw<ArgumentNullException>().WithParameterName("Pessoa");
    }

    [Theory(DisplayName = "O titular sem e-mail ou com e-mail inválido é recusado ao ser montado, sem repetir o valor")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("leandro.viana")]
    public void TitularDaConcessao_SemEmailValido_Lanca(string? email)
    {
        Action montar = () => _ = new TitularDaConcessao(new Identidade("https://idp.test/realms/unifesspa", "leandro.viana"), email!);

        ArgumentException recusa = montar.Should().Throw<ArgumentException>().WithParameterName("Email").Which;
        if (!string.IsNullOrWhiteSpace(email))
        {
            recusa.Message.Should().NotContain(email);
        }
    }

    [Fact(DisplayName = "O titular guarda o e-mail em minúsculas e sem espaços nas pontas")]
    public void TitularDaConcessao_NormalizaEmail() =>
        new TitularDaConcessao(new Identidade("https://idp.test/realms/unifesspa", "leandro.viana"), " Leandro.Viana@UNIPLUS-test.local ")
            .Email.Should().Be("leandro.viana@uniplus-test.local");
}
