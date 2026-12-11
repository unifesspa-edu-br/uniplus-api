namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PreenchimentoDoComprovanteTests
{
    [Fact]
    public void PreenchimentoParaOComprovante_SeparaCifradasEOmiteCpfECin()
    {
        FormularioDaInscricao formulario = Formulario();

        PreenchimentoDoCandidato comprovante = formulario.PreenchimentoParaOComprovante();

        comprovante.Respostas.Keys.Should().BeEquivalentTo("ESCOLHA");
        comprovante.RespostasSensiveis.Keys.Should().BeEquivalentTo("NOME", "RG_NUMERO", "IDENTIDADE_GENERO");
        comprovante.RespostasSensiveis.Values.Select(static v => v.GetString()).Should().NotContain(PersonasDeTeste.FernandaDrumond.Valor);
        comprovante.Grupos["FAMILIA"].Single().Respostas.Keys.Should().BeEquivalentTo("ESCOLHA");
    }

    private static FormularioDaInscricao Formulario()
    {
        Dictionary<string, DefinicaoDaResposta> definicoes = Definicoes();
        Dictionary<string, JsonElement> respostas = Respostas();
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), respostas,
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal) { ["FAMILIA"] = [new("1", respostas)] }, []);
        return FormularioDaInscricao.Reidratar(Guid.CreateVersion7(), preenchimento, new Dictionary<string, JsonElement>(), definicoes, FormulariosDasRespostas.Vazio);
    }

    private static Dictionary<string, DefinicaoDaResposta> Definicoes() => new(StringComparer.Ordinal)
    {
        ["CPF"] = new(TipoDoValorDeResposta.Texto, false, true),
        ["OUTRO_CPF"] = new(TipoDoValorDeResposta.Texto, false, true, "CPF"),
        ["CIN_NUMERO"] = new(TipoDoValorDeResposta.Texto, false, true),
        ["NOME"] = new(TipoDoValorDeResposta.Texto, false, true),
        ["RG_NUMERO"] = new(TipoDoValorDeResposta.Texto, false, true),
        ["IDENTIDADE_GENERO"] = new(TipoDoValorDeResposta.Texto, false, false, CifraIndividual: true),
        ["ESCOLHA"] = new(TipoDoValorDeResposta.Texto, false, false),
    };

    private static Dictionary<string, JsonElement> Respostas() => new(StringComparer.Ordinal)
    {
        ["CPF"] = JsonSerializer.SerializeToElement(PersonasDeTeste.FernandaDrumond.Valor),
        ["OUTRO_CPF"] = JsonSerializer.SerializeToElement(PersonasDeTeste.FernandaDrumond.Valor),
        ["CIN_NUMERO"] = JsonSerializer.SerializeToElement(PersonasDeTeste.FernandaDrumond.Valor),
        ["NOME"] = JsonSerializer.SerializeToElement("Fernanda Drumond"),
        ["RG_NUMERO"] = JsonSerializer.SerializeToElement("RG de teste"),
        ["IDENTIDADE_GENERO"] = JsonSerializer.SerializeToElement("PESSOA_CIS"),
        ["ESCOLHA"] = JsonSerializer.SerializeToElement("SIM"),
        ["SEM_DEFINICAO"] = JsonSerializer.SerializeToElement("valor"),
    };
}
