namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

public sealed class AvisoDaSessaoOptionsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Disponivel_EnderecoAusente_FicaIndisponivel(string? endereco) =>
        new AvisoDaSessaoOptions { EnderecoDosAgendamentos = endereco! }.Disponivel.Should().BeFalse();

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData("/meus-agendamentos", false)]
    [InlineData("https://uniplus.test/meus-agendamentos?origem=email", false)]
    [InlineData("https://uniplus.test/meus-agendamentos", true)]
    public void ConfiguracaoValida_EnderecoInformadoOuAusente_ConfereRegra(string? endereco, bool valida) =>
        new AvisoDaSessaoOptions { EnderecoDosAgendamentos = endereco! }.ConfiguracaoValida.Should().Be(valida);

    [Theory(DisplayName = "O endereço absoluto http ou https, sem parâmetros nem fragmento, é aceito")]
    [InlineData("https://uniplus.test/portal/meus-agendamentos")]
    [InlineData("http://localhost:4202/meus-agendamentos")]
    public void Valido_EnderecoAbsoluto_Aceita(string endereco) =>
        new AvisoDaSessaoOptions { EnderecoDosAgendamentos = endereco }.Valido.Should().BeTrue();

    [Theory(DisplayName = "O endereço ausente, relativo, de outro esquema, com parâmetros ou com fragmento é recusado")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("meus-agendamentos")]
    [InlineData("/portal/meus-agendamentos")]
    [InlineData("ftp://uniplus.test/meus-agendamentos")]
    [InlineData("https://uniplus.test/meus-agendamentos?origem=email")]
    [InlineData("https://uniplus.test/meus-agendamentos#sessao")]
    [InlineData("https://meet.google.com/abc-defg-hij")]
    [InlineData("https://MEET.GOOGLE.COM./abc-defg-hij")]
    [InlineData("https://conta@uniplus.test/meus-agendamentos")]
    public void Valido_EnderecoFaltandoOuForaDaRegra_Recusa(string endereco) =>
        new AvisoDaSessaoOptions { EnderecoDosAgendamentos = endereco }.Valido.Should().BeFalse();
}
