namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class NumeroDaCinDoTitularTests
{
    private const string Documento = ConjuntoBasicoDaInscricao.ItemComOpcoesConfiguraveis;
    private const string Numero = ConjuntoBasicoDaInscricao.CinNumero;

    [Theory]
    [InlineData(null)]
    [InlineData("outro número")]
    [InlineData("mal formado")]
    public void Aplicar_CinNoCorpo_CopiaCpfDaConta(string? informado)
    {
        Dictionary<string, JsonElement> corpo = Respostas((Documento, "CIN"));
        if (informado is not null) corpo[Numero] = JsonSerializer.SerializeToElement(informado);
        Dictionary<string, JsonElement> resultado = Aplicar(corpo, [], true);
        resultado[Numero].GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Valor);
        Aplicar(resultado, [], true)[Numero].GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Valor);
    }

    [Fact]
    public void Aplicar_OutroCpfEnviado_CopiaCpfDaConta()
    {
        Dictionary<string, JsonElement> corpo = Respostas((Documento, "CIN"), (Numero, PersonasDeTeste.KevinCarvalho.Valor));
        Aplicar(corpo, [], true)[Numero].GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Valor);
    }

    [Fact]
    public void Aplicar_DocumentoDiferenteDeCin_RemoveNumeroDoCorpo()
    {
        Dictionary<string, JsonElement> resultado = Aplicar(Respostas((Documento, "CNH"), (Numero, "valor")), [], true);
        resultado.Should().NotContainKey(Numero);
    }

    [Fact]
    public void Aplicar_VersaoSemNumero_RemoveNumeroDoCorpo()
    {
        Dictionary<string, JsonElement> resultado = Aplicar(Respostas((Documento, "CIN"), (Numero, "valor")), [], false);
        resultado.Should().NotContainKey(Numero);
    }

    [Fact]
    public void Aplicar_CinGravadaSemDocumentoNoCorpo_CopiaCpfDaConta()
    {
        Dictionary<string, JsonElement> resultado = Aplicar([], Respostas((Documento, "CIN")), true);
        resultado[Numero].GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Valor);
    }

    [Fact]
    public void Aplicar_TrocaCinPorCnh_RemoveNumeroDoCorpo()
    {
        Dictionary<string, JsonElement> resultado = Aplicar(Respostas((Documento, "CNH"), (Numero, "valor")), Respostas((Documento, "CIN")), true);
        resultado.Should().NotContainKey(Numero);
    }

    private static Dictionary<string, JsonElement> Aplicar(Dictionary<string, JsonElement> corpo, Dictionary<string, JsonElement> gravadas, bool admite)
    {
        Dictionary<string, DefinicaoDaResposta> definicoes = [];
        if (admite) definicoes[Numero] = DefinicaoDaResposta.De(TipoDeCampo.Texto, DefinicaoDaResposta.ClassificacaoIdentificador, dadoCodigo: Numero);
        RespostasAdmitidas admitidas = RespostasAdmitidasDeTeste.ComFormularioDoCpf() with { Definicoes = definicoes };
        TitularDaInscricao titular = TitularDaInscricao.Reidratar(PersonasDeTeste.FernandaDrumond, "conta", "emissor");
        return NumeroDaCinDoTitular.Aplicar(corpo, gravadas, admitidas, titular);
    }

    private static Dictionary<string, JsonElement> Respostas(params (string Codigo, string Valor)[] pares) =>
        pares.ToDictionary(static p => p.Codigo, static p => JsonSerializer.SerializeToElement(p.Valor), StringComparer.Ordinal);
}
