namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed class PreferenciaDoNomeTests
{
    [Fact]
    public void DesejaNomeSocial_RespostasNulas_LancaArgumentNullException() =>
        Assert.Throws<ArgumentNullException>(() => PreferenciaDoNome.DesejaNomeSocial(null!));

    [Fact]
    public void NomeDeExibicao_PreferenciaVerdadeiraESocialPreenchido_DevolveSocial() =>
        PreferenciaDoNome.NomeDeExibicao(Nomes("Maria Teste Silva", "Pessoa Teste Silva", true)).Should().Be("Pessoa Teste Silva");

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void NomeDeExibicao_PreferenciaVerdadeiraESocialVazio_DevolveCivil(string? social) =>
        PreferenciaDoNome.NomeDeExibicao(Nomes("Maria Teste Silva", social, true)).Should().Be("Maria Teste Silva");

    [Fact]
    public void NomeDeExibicao_PreferenciaFalsaESocialPreenchido_DevolveCivil() =>
        PreferenciaDoNome.NomeDeExibicao(Nomes("Maria Teste Silva", "Pessoa Teste Silva", false)).Should().Be("Maria Teste Silva");

    [Fact]
    public void NomeDeExibicao_CivilComEspacosNasPontas_RemoveEspacos() =>
        PreferenciaDoNome.NomeDeExibicao(Nomes("  Maria Teste Silva  ", null, false)).Should().Be("Maria Teste Silva");

    [Fact]
    public void NomeDeExibicao_SocialComEspacosNasPontas_RemoveEspacos() =>
        PreferenciaDoNome.NomeDeExibicao(Nomes(null, "  Pessoa Teste Silva  ", true)).Should().Be("Pessoa Teste Silva");

    [Fact]
    public void NomeDeExibicao_ApenasCivilInformado_DevolveCivil() =>
        PreferenciaDoNome.NomeDeExibicao(Nomes("Maria Teste Silva", null, true)).Should().Be("Maria Teste Silva");

    [Theory]
    [InlineData(null, null)]
    [InlineData(" ", " ")]
    public void NomeDeExibicao_NenhumNomeInformado_DevolveNulo(string? civil, string? social) =>
        PreferenciaDoNome.NomeDeExibicao(Nomes(civil, social, true)).Should().BeNull();

    [Fact]
    public void NomeDeExibicao_SocialSemPreferenciaECivilAusente_DevolveNulo() =>
        PreferenciaDoNome.NomeDeExibicao(Nomes(null, "Pessoa Teste Silva", false)).Should().BeNull();

    [Fact]
    public void DesejaNomeSocial_RespostaVerdadeira_DevolveVerdadeiro() =>
        PreferenciaDoNome.DesejaNomeSocial(Resposta("true")).Should().BeTrue();

    [Fact]
    public void DesejaNomeSocial_RespostaFalsa_DevolveFalso() =>
        PreferenciaDoNome.DesejaNomeSocial(Resposta("false")).Should().BeFalse();

    [Fact]
    public void DesejaNomeSocial_RespostaAusente_DevolveFalso() =>
        PreferenciaDoNome.DesejaNomeSocial(new Dictionary<string, JsonElement>()).Should().BeFalse();

    [Fact]
    public void DesejaNomeSocial_RespostaTexto_DevolveFalso() =>
        PreferenciaDoNome.DesejaNomeSocial(Resposta("\"sim\"")).Should().BeFalse();

    [Fact]
    public void DesejaNomeSocial_RespostaNula_DevolveFalso() =>
        PreferenciaDoNome.DesejaNomeSocial(Resposta("null")).Should().BeFalse();

    [Fact]
    public void Nomes_RespostasDeTexto_PreservamEspacos()
    {
        Dictionary<string, JsonElement> respostas = Nomes("  Maria Teste Silva  ", " Pessoa Teste Silva ", true);
        PreferenciaDoNome.NomeCivil(respostas).Should().Be("  Maria Teste Silva  ");
        PreferenciaDoNome.NomeSocial(respostas).Should().Be(" Pessoa Teste Silva ");
    }

    [Fact]
    public void Nomes_RespostasDeOutrosTipos_DevolvemNulo()
    {
        Dictionary<string, JsonElement> respostas = new()
        {
            [ConjuntoBasicoDaInscricao.Nome] = JsonSerializer.SerializeToElement(42),
            [ConjuntoBasicoDaInscricao.NomeSocial] = JsonSerializer.SerializeToElement(true),
        };
        PreferenciaDoNome.NomeCivil(respostas).Should().BeNull();
        PreferenciaDoNome.NomeSocial(respostas).Should().BeNull();
        PreferenciaDoNome.NomeDeExibicao(respostas).Should().BeNull();
    }

    [Fact]
    public void DadosDoNome_Lista_ContemOsTresDados() =>
        PreferenciaDoNome.DadosDoNome.Should().BeEquivalentTo(new[]
        { ConjuntoBasicoDaInscricao.Nome, ConjuntoBasicoDaInscricao.DesejaNomeSocial, ConjuntoBasicoDaInscricao.NomeSocial });

    private static Dictionary<string, JsonElement> Nomes(string? civil, string? social, bool deseja) => new()
    {
        [ConjuntoBasicoDaInscricao.Nome] = JsonSerializer.SerializeToElement(civil),
        [ConjuntoBasicoDaInscricao.NomeSocial] = JsonSerializer.SerializeToElement(social),
        [ConjuntoBasicoDaInscricao.DesejaNomeSocial] = JsonSerializer.SerializeToElement(deseja),
    };

    private static Dictionary<string, JsonElement> Resposta(string json) =>
        new() { [ConjuntoBasicoDaInscricao.DesejaNomeSocial] = JsonSerializer.Deserialize<JsonElement>(json) };
}
