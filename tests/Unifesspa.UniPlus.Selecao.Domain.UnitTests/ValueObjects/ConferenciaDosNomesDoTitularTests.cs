namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConferenciaDosNomesDoTitularTests
{
    private static RespostasAdmitidas Admitidas => new(
        new Dictionary<string, DefinicaoDaResposta> { [ConjuntoBasicoDaInscricao.NomeSocial] = new(TipoDoValorDeResposta.Texto, false, false) },
        new HashSet<string>(), new Dictionary<string, IReadOnlySet<string>>(), new HashSet<Guid>(),
        new Dictionary<TermoNoFormulario, TermoAdmitido>(), FormulariosDasRespostas.Vazio);

    private static Dictionary<string, JsonElement> Respostas(string? nome) => new()
    {
        [ConjuntoBasicoDaInscricao.DesejaNomeSocial] = JsonSerializer.SerializeToElement(true),
        [ConjuntoBasicoDaInscricao.NomeSocial] = JsonSerializer.SerializeToElement(nome),
    };

    [Fact]
    public void RecusasDoNomeSocial_SemNomeNaContaEDigitado_RecusaSomenteAoEnviar()
    {
        Dictionary<string, JsonElement> respostas = Respostas(null);
        ConferenciaDosNomesDoTitular.RecusasDoNomeSocialAoSalvar(respostas, Admitidas).Should().BeEmpty();
        ConferenciaDosNomesDoTitular.RecusasDoNomeSocialAoEnviar(respostas, Admitidas).Should().ContainSingle()
            .Which.Error.Code.Should().Be(InscricaoErrorCodes.NomeSocialAusenteNaConta);
    }

    [Fact]
    public void RecusasDoNomeSocial_NomeDiferenteDaConta_RecusaAoSalvarEEnviar()
    {
        Dictionary<string, JsonElement> respostas = Respostas("Nome diferente");
        RespostasAdmitidas admitidas = Admitidas with { NomeSocialDoLogin = "Nome da conta" };
        ConferenciaDosNomesDoTitular.RecusasDoNomeSocialAoSalvar(respostas, admitidas).Should().ContainSingle()
            .Which.Error.Code.Should().Be(InscricaoErrorCodes.NomeSocialDiferenteDaConta);
        ConferenciaDosNomesDoTitular.RecusasDoNomeSocialAoEnviar(respostas, admitidas).Should().ContainSingle()
            .Which.Error.Code.Should().Be(InscricaoErrorCodes.NomeSocialDiferenteDaConta);
    }

    [Fact]
    public void RecusasDoNomeSocial_NomeComEspacosExtras_Aceita()
    {
        Dictionary<string, JsonElement> respostas = Respostas(" Nome   da conta ");
        RespostasAdmitidas admitidas = Admitidas with { NomeSocialDoLogin = "Nome da conta" };
        ConferenciaDosNomesDoTitular.RecusasDoNomeSocialAoEnviar(respostas, admitidas).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Ariel")]
    [InlineData("  Ariel  ")]
    [InlineData("Ariel-Drumond")]
    public void RecusasDoNomeSocial_UmaPalavra_RecusaAoSalvarEEnviar(string nomeSocial)
    {
        ConferirRecusas(Respostas(nomeSocial), Admitidas with { NomeSocialDoLogin = nomeSocial },
            InscricaoErrorCodes.NomeSocialComUmaSoPalavra);
    }

    [Fact]
    public void RecusasDoNomeSocial_IgualAoCivilComCaixaDiferente_RecusaAoSalvarEEnviar()
    {
        ConferirRecusas(Respostas("  ARIEL   DRUMOND "), Admitidas with
        {
            NomeSocialDoLogin = "ARIEL DRUMOND",
            NomeCivilDoLogin = "Ariel Drumond",
        }, InscricaoErrorCodes.NomeSocialIgualAoNomeCivil);
    }

    [Theory]
    [InlineData("Ariel Drumond", "Ariél Drumond")]
    [InlineData("Ariel Drumond", "Fernanda Drumond")]
    public void RecusasDoNomeSocial_DiferenteDoCivil_Aceita(string nomeSocial, string nomeCivil)
    {
        ConferirRecusas(Respostas(nomeSocial), Admitidas with { NomeSocialDoLogin = nomeSocial, NomeCivilDoLogin = nomeCivil });
    }

    [Fact]
    public void RecusasDoNomeSocial_ValorNaoTextual_RecusaDiferencaSemLancarExcecao()
    {
        Dictionary<string, JsonElement> respostas = Respostas(null);
        respostas[ConjuntoBasicoDaInscricao.NomeSocial] = JsonSerializer.SerializeToElement(42);
        ConferirRecusas(respostas, Admitidas with { NomeSocialDoLogin = "Ariel Drumond", NomeCivilDoLogin = "Ariel Drumond" },
            InscricaoErrorCodes.NomeSocialDiferenteDaConta);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void RecusasDoNomeSocial_SemNomeCivil_ConfereUmaPalavra(string? nomeCivil)
    {
        ConferirRecusas(Respostas("Ariel"), Admitidas with { NomeSocialDoLogin = "Ariel", NomeCivilDoLogin = nomeCivil },
            InscricaoErrorCodes.NomeSocialComUmaSoPalavra);
    }

    [Fact]
    public void RecusasDoNomeSocial_NaoDesejaUsar_NaoRecusa()
    {
        Dictionary<string, JsonElement> respostas = Respostas("Ariel");
        respostas[ConjuntoBasicoDaInscricao.DesejaNomeSocial] = JsonSerializer.SerializeToElement(false);
        ConferirRecusas(respostas, Admitidas with { NomeCivilDoLogin = "Ariel" });
    }

    [Fact]
    public void RecusasDoNomeSocial_AusenteNaContaEUmaPalavra_AcumulaEmOrdem()
    {
        ConferirRecusas(Respostas("Ariel"), Admitidas,
            InscricaoErrorCodes.NomeSocialAusenteNaConta, InscricaoErrorCodes.NomeSocialComUmaSoPalavra);
    }

    [Fact]
    public void RecusasDoNomeSocial_DiferenteDaContaEUmaPalavra_AcumulaEmOrdem()
    {
        ConferirRecusas(Respostas("Ariel"), Admitidas with { NomeSocialDoLogin = "Outro Nome" },
            InscricaoErrorCodes.NomeSocialDiferenteDaConta, InscricaoErrorCodes.NomeSocialComUmaSoPalavra);
    }

    [Fact]
    public void RecusasDoNomeSocial_UmaPalavraIgualAoCivil_AcumulaEmOrdem()
    {
        ConferirRecusas(Respostas("Ariel"), Admitidas with { NomeSocialDoLogin = "Ariel", NomeCivilDoLogin = "ariel" },
            InscricaoErrorCodes.NomeSocialComUmaSoPalavra, InscricaoErrorCodes.NomeSocialIgualAoNomeCivil);
    }

    [Fact]
    public void RecusasDoNomeSocial_DiferenteDaContaUmaPalavraEIgualAoCivil_AcumulaAsTresEmOrdem()
    {
        ConferirRecusas(Respostas("Ariel"), Admitidas with { NomeSocialDoLogin = "Outro Nome", NomeCivilDoLogin = "ariel" },
            InscricaoErrorCodes.NomeSocialDiferenteDaConta, InscricaoErrorCodes.NomeSocialComUmaSoPalavra, InscricaoErrorCodes.NomeSocialIgualAoNomeCivil);
    }

    private static void ConferirRecusas(Dictionary<string, JsonElement> respostas, RespostasAdmitidas admitidas, params string[] codigos)
    {
        FieldError[] aoSalvar = ConferenciaDosNomesDoTitular.RecusasDoNomeSocialAoSalvar(respostas, admitidas).ToArray();
        FieldError[] aoEnviar = ConferenciaDosNomesDoTitular.RecusasDoNomeSocialAoEnviar(respostas, admitidas).ToArray();
        aoSalvar.Select(recusa => recusa.Error.Code).Should().Equal(codigos);
        aoEnviar.Select(recusa => recusa.Error.Code).Should().Equal(codigos);
        aoSalvar.Concat(aoEnviar).Should().OnlyContain(recusa => recusa.Field == ConjuntoBasicoDaInscricao.NomeSocial);
    }
}
