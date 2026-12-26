namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PreenchimentoDoComprovanteTests
{
    private static readonly string CpfDaMae = PersonasDeTeste.KevinCarvalho.Valor;
    private static readonly string CpfDoIrmao = PersonasDeTeste.ErickIsaacRamos.Valor;

    [Fact]
    public void PreenchimentoParaOComprovante_SeparaCifradasEOmiteCpfECin()
    {
        FormularioDaInscricao formulario = Formulario(Definicoes(), Respostas(), ("FAMILIA", [new("1", Respostas())]));

        PreenchimentoDoCandidato comprovante = formulario.PreenchimentoParaOComprovante();

        comprovante.Respostas.Keys.Should().BeEquivalentTo("ESCOLHA");
        comprovante.RespostasSensiveis.Keys.Where(static c => !CodigoDoDadoNaOcorrencia.EhDeOcorrencia(c))
            .Should().BeEquivalentTo("NOME", "RG_NUMERO", "IDENTIDADE_GENERO");
        comprovante.Grupos["FAMILIA"].Single().Respostas.Keys.Should().BeEquivalentTo("ESCOLHA");
    }

    [Fact(DisplayName = "Cada número de documento de ocorrência vai à área cifrada com o grupo, a ocorrência e o dado, sem sobrescrever")]
    public void PreenchimentoParaOComprovante_DoisFamiliaresComOMesmoDado_GuardaOsDois()
    {
        FormularioDaInscricao formulario = Formulario(("FAMILIA", [Membro("mae", "PAI_OU_MAE", CpfDaMae), Membro("irmao", "IRMAO", CpfDoIrmao)]));

        PreenchimentoDoCandidato comprovante = formulario.PreenchimentoParaOComprovante();

        Cifrados(comprovante).Should().BeEquivalentTo([("FAMILIA/mae/CPF_DO_MEMBRO", CpfDaMae), ("FAMILIA/irmao/CPF_DO_MEMBRO", CpfDoIrmao)]);
        comprovante.Grupos["FAMILIA"].Should().OnlyContain(static m => m.Respostas.Count == 1 && m.Respostas.ContainsKey("PARENTESCO_MEMBRO_FAMILIA"));
    }

    [Theory(DisplayName = "O CPF de grupo é cifrado qualquer que seja a classificação, pelo formato ou pelo código do dado")]
    [InlineData("CPF_DO_MEMBRO", "CPF", false)]
    [InlineData("CPF_DO_MEMBRO", "CPF", true)]
    [InlineData("CPF", null, false)]
    public void PreenchimentoParaOComprovante_CpfDeGrupo_ReconhecidoTambemPeloFormato(string dado, string? formato, bool identificador)
    {
        Dictionary<string, DefinicaoDaResposta> definicoes = Definicoes();
        definicoes[dado] = new(TipoDoValorDeResposta.Texto, false, identificador, formato);
        FormularioDaInscricao formulario = Formulario(definicoes, [], ("FAMILIA", [new("mae", Valores((dado, CpfDaMae)))]));

        PreenchimentoDoCandidato comprovante = formulario.PreenchimentoParaOComprovante();

        Cifrados(comprovante).Should().Equal(($"FAMILIA/mae/{dado}", CpfDaMae));
        comprovante.Grupos["FAMILIA"].Single().Respostas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Na ocorrência da própria pessoa, nem o CPF nem o número da CIN são guardados; os outros números são")]
    public void PreenchimentoParaOComprovante_OcorrenciaDaPropriaPessoa_NaoGuardaOCpf()
    {
        OcorrenciaDeGrupoInscricao propria = new("eu", Valores(("PARENTESCO_MEMBRO_FAMILIA", "PROPRIO_CANDIDATO"),
            ("CPF_DO_MEMBRO", PersonasDeTeste.FernandaDrumond.Valor), ("CIN_NUMERO", PersonasDeTeste.FernandaDrumond.Valor), ("RG_NUMERO", "RG de teste")));

        PreenchimentoDoCandidato comprovante = Formulario(("FAMILIA", [propria])).PreenchimentoParaOComprovante();

        Cifrados(comprovante).Should().Equal(("FAMILIA/eu/RG_NUMERO", "RG de teste"));
        comprovante.Grupos["FAMILIA"].Single().Respostas.Keys.Should().Equal("PARENTESCO_MEMBRO_FAMILIA");
    }

    [Fact(DisplayName = "Ocorrências que diferem só por maiúsculas, ou iguais em grupos diferentes, não se misturam")]
    public void PreenchimentoParaOComprovante_IdentificadoresParecidos_NaoSeMisturam()
    {
        FormularioDaInscricao formulario = Formulario(
            ("FAMILIA", [Membro("a", "IRMAO", CpfDaMae), Membro("A", "IRMAO", CpfDoIrmao)]),
            ("DEPENDENTES", [Membro("a", "FILHO", PersonasDeTeste.FernandaDrumond.Valor)]));

        PreenchimentoDoCandidato comprovante = formulario.PreenchimentoParaOComprovante();

        Cifrados(comprovante).Should().BeEquivalentTo(
        [
            ("FAMILIA/a/CPF_DO_MEMBRO", CpfDaMae), ("FAMILIA/A/CPF_DO_MEMBRO", CpfDoIrmao),
            ("DEPENDENTES/a/CPF_DO_MEMBRO", PersonasDeTeste.FernandaDrumond.Valor),
        ]);
    }

    private static OcorrenciaDeGrupoInscricao Membro(string id, string parentesco, string cpf) =>
        new(id, Valores(("PARENTESCO_MEMBRO_FAMILIA", parentesco), ("CPF_DO_MEMBRO", cpf)));

    private static IEnumerable<(string, string?)> Cifrados(PreenchimentoDoCandidato comprovante) =>
        comprovante.RespostasSensiveis.Select(static r => (r.Key, r.Value.GetString()));

    private static Dictionary<string, JsonElement> Valores(params (string Dado, string Valor)[] valores) =>
        valores.ToDictionary(static v => v.Dado, static v => JsonSerializer.SerializeToElement(v.Valor), StringComparer.Ordinal);

    private static FormularioDaInscricao Formulario(params (string Grupo, OcorrenciaDeGrupoInscricao[] Ocorrencias)[] grupos) =>
        Formulario(Definicoes(), [], grupos);

    private static FormularioDaInscricao Formulario(Dictionary<string, DefinicaoDaResposta> definicoes, Dictionary<string, JsonElement> respostas,
        params (string Grupo, OcorrenciaDeGrupoInscricao[] Ocorrencias)[] grupos)
    {
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), respostas,
            grupos.ToDictionary(static g => g.Grupo, static g => (IReadOnlyList<OcorrenciaDeGrupoInscricao>)g.Ocorrencias, StringComparer.Ordinal), []);
        return FormularioDaInscricao.Reidratar(Guid.CreateVersion7(), preenchimento, new Dictionary<string, JsonElement>(), definicoes, FormulariosDasRespostas.Vazio);
    }

    private static Dictionary<string, DefinicaoDaResposta> Definicoes() => new(StringComparer.Ordinal)
    {
        ["CPF"] = new(TipoDoValorDeResposta.Texto, false, true),
        ["OUTRO_CPF"] = new(TipoDoValorDeResposta.Texto, false, true, "CPF"),
        ["CIN_NUMERO"] = new(TipoDoValorDeResposta.Texto, false, true),
        ["NOME"] = new(TipoDoValorDeResposta.Texto, false, true),
        ["RG_NUMERO"] = new(TipoDoValorDeResposta.Texto, false, true),
        ["CPF_DO_MEMBRO"] = new(TipoDoValorDeResposta.Texto, false, true, "CPF"),
        ["PARENTESCO_MEMBRO_FAMILIA"] = new(TipoDoValorDeResposta.Texto, false, false),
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
