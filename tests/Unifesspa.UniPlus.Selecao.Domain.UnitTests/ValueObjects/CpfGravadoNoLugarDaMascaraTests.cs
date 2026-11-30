namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class CpfGravadoNoLugarDaMascaraTests
{
    private static readonly DefinicaoDaResposta Cpf = new(TipoDoValorDeResposta.Texto, false, true, "CPF");
    private static readonly Dictionary<string, DefinicaoDaResposta> Definicoes = new(StringComparer.Ordinal)
    {
        ["DOCUMENTO"] = Cpf,
        ["LIVRE"] = new(TipoDoValorDeResposta.Texto, false, false, "LIVRE"),
    };

    private static JsonElement Texto(string? valor) => JsonSerializer.SerializeToElement(valor);
    private static Dictionary<string, JsonElement> Resposta(string campo, string? valor) => new(StringComparer.Ordinal) { [campo] = Texto(valor) };
    private static PreenchimentoDoCandidato Gravado(string? valor) => PreenchimentoDoCandidato.Criar(
        OpcoesDeCursoDaInscricao.Reidratar(null, null), Resposta("DOCUMENTO", valor),
        new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal)
        {
            ["FAMILIA"] = [new("membro", Resposta("DOCUMENTO", valor))],
        }, []);

    [Fact]
    public void Respostas_MascaraDoTitular_MantemGravado()
    {
        string cpf = PersonasDeTeste.FernandaDrumond.Valor;
        Gravado(cpf).RespostasComOCpfGravadoNoLugarDaMascara(Resposta("DOCUMENTO", PersonasDeTeste.FernandaDrumond.Mascarado), Definicoes)["DOCUMENTO"].GetString().Should().Be(cpf);
    }

    [Fact]
    public void RespostasDaOcorrencia_MesmaOcorrencia_MantemGravado()
    {
        string cpf = PersonasDeTeste.FernandaDrumond.Valor;
        Gravado(cpf).RespostasDaOcorrenciaComOCpfGravadoNoLugarDaMascara("FAMILIA", "membro", Resposta("DOCUMENTO", PersonasDeTeste.FernandaDrumond.Mascarado), Definicoes)["DOCUMENTO"].GetString().Should().Be(cpf);
    }

    [Theory]
    [InlineData("OUTRO", "membro")]
    [InlineData("FAMILIA", "novo")]
    public void RespostasDaOcorrencia_OutraOcorrencia_NaoSubstitui(string grupo, string id)
    {
        string mascara = PersonasDeTeste.FernandaDrumond.Mascarado;
        Gravado(PersonasDeTeste.FernandaDrumond.Valor).RespostasDaOcorrenciaComOCpfGravadoNoLugarDaMascara(grupo, id, Resposta("DOCUMENTO", mascara), Definicoes)["DOCUMENTO"].GetString().Should().Be(mascara);
    }

    [Fact]
    public void Respostas_MascaraDiferente_NaoSubstitui()
    {
        string mascara = PersonasDeTeste.KevinCarvalho.Mascarado;
        Gravado(PersonasDeTeste.FernandaDrumond.Valor).RespostasComOCpfGravadoNoLugarDaMascara(Resposta("DOCUMENTO", mascara), Definicoes)["DOCUMENTO"].GetString().Should().Be(mascara);
    }

    [Fact]
    public void Definicao_CodigoQualquerEFormatoCpf_ReconheceFormato()
    {
        Definicoes["DOCUMENTO"].EhCpf.Should().BeTrue();
        Definicoes["LIVRE"].EhCpf.Should().BeFalse();
        Definicoes["LIVRE"].EhAMascaraDoGravado(Texto(PersonasDeTeste.FernandaDrumond.Mascarado), Texto(PersonasDeTeste.FernandaDrumond.Valor)).Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalido")]
    public void Respostas_GravadoAusenteOuInvalido_NaoSubstitui(string? gravado)
    {
        string mascara = PersonasDeTeste.FernandaDrumond.Mascarado;
        PreenchimentoDoCandidato vazio = PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(StringComparer.Ordinal), new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal), []);
        vazio.RespostasComOCpfGravadoNoLugarDaMascara(Resposta("DOCUMENTO", mascara), Definicoes)["DOCUMENTO"].GetString().Should().Be(mascara);
        Gravado(gravado).RespostasComOCpfGravadoNoLugarDaMascara(Resposta("DOCUMENTO", mascara), Definicoes)["DOCUMENTO"].GetString().Should().Be(mascara);
    }

    [Fact]
    public void Respostas_CpfCompletoOuNull_NaoSubstitui()
    {
        PreenchimentoDoCandidato gravado = Gravado(PersonasDeTeste.FernandaDrumond.Valor);
        gravado.RespostasComOCpfGravadoNoLugarDaMascara(Resposta("DOCUMENTO", PersonasDeTeste.KevinCarvalho.Valor), Definicoes)["DOCUMENTO"].GetString().Should().Be(PersonasDeTeste.KevinCarvalho.Valor);
        gravado.RespostasComOCpfGravadoNoLugarDaMascara(Resposta("DOCUMENTO", null), Definicoes)["DOCUMENTO"].ValueKind.Should().Be(JsonValueKind.Null);
    }
}
