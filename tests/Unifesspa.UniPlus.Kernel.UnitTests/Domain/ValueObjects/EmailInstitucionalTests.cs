namespace Unifesspa.UniPlus.Kernel.UnitTests.Domain.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

public sealed class EmailInstitucionalTests
{
    [Theory(DisplayName = "O e-mail é institucional quando o que vem depois do último «@» é um dos domínios")]
    [InlineData("pessoa@instituicao.test", true)]
    [InlineData("pessoa@outro.test", false)]
    [InlineData("pessoa@sub.instituicao.test", false)]
    [InlineData("instituicao.test@outro.test", false)]
    [InlineData("instituicao.test", false)]
    [InlineData("@instituicao.test", false)]
    [InlineData("pessoa@outro@instituicao.test", false)]
    public void Pertence_PeloDominioDoEmail(string email, bool esperado) =>
        EmailInstitucional.Pertence(email, new SoUmDominio()).Should().Be(esperado);

    private sealed class SoUmDominio : IDominiosInstitucionais
    {
        public bool Contem(string dominio) => dominio == "instituicao.test";
    }
}
