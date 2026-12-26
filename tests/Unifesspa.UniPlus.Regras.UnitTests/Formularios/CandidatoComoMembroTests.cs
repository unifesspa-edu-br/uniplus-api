namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>O grupo que inclui o próprio candidato identifica a ocorrência dele pelo parentesco (UNI-REQ-0146).</summary>
public sealed class CandidatoComoMembroTests
{
    private const string Parentesco = CandidatoComoMembro.DadoParentesco;

    [Theory]
    [InlineData("valido", null)]
    [InlineData("minimoZero", "ocorrencias.minimo")]
    [InlineData("minimoNaoDeclarado", null)]
    [InlineData("semParentesco", "subitens")]
    [InlineData("parentescoOpcional", "subitens[0]")]
    [InlineData("parentescoComExibicao", "subitens[0]")]
    [InlineData("opcoesSemOCandidato", "subitens[0].regras.restricoes")]
    [InlineData("opcoesDasRespostas", "subitens[0].regras.restricoes")]
    public void Conferir_GrupoQueIncluiOCandidato_RecusaOQueNaoIdentificaAOcorrenciaDele(string caso, string? campoRecusado)
    {
        (int? minimo, Subitem[] subitens) = Caso(caso);

        List<FieldError> erros = CandidatoComoMembro.Conferir(
            minimo, [.. subitens.Select(static s => (s.DadoCodigo, s.TemExibicao, s.Obrigatoriedade, s.Restricoes))]);

        erros.Select(static e => e.Field).Should().Equal(campoRecusado is null ? [] : [campoRecusado]);
        erros.Should().AllSatisfy(static e => e.Error.Code.Should().Be(GrupoFormularioErrorCodes.CandidatoComoMembroIncompleto));
    }

    [Theory(DisplayName = "A ocorrência é do candidato só quando o parentesco é o próprio candidato")]
    [InlineData("PROPRIO_CANDIDATO", true)]
    [InlineData("MAE", false)]
    public void EhDoCandidato_PeloParentesco(string parentesco, bool esperado)
    {
        Dictionary<string, System.Text.Json.JsonElement> respostas = new() { [Parentesco] = System.Text.Json.JsonSerializer.SerializeToElement(parentesco) };

        CandidatoComoMembro.EhDoCandidato(respostas).Should().Be(esperado);
        CandidatoComoMembro.EhDoCandidato(new Dictionary<string, System.Text.Json.JsonElement>()).Should().BeFalse("sem parentesco não há como saber");
    }

    [Fact]
    public void EhDoCandidato_DadoAvaliado_SoComOParentescoResolvido()
    {
        CandidatoComoMembro.EhDoCandidato(Avaliado(Resolvido(CandidatoComoMembro.ProprioCandidato))).Should().BeTrue();
        CandidatoComoMembro.EhDoCandidato(Avaliado(Resolvido("PAI_OU_MAE"))).Should().BeFalse();
        CandidatoComoMembro.EhDoCandidato(Avaliado(DadoResolvido.NaoInformado())).Should().BeFalse();
        CandidatoComoMembro.EhDoCandidato(new Dictionary<string, DadoResolvido>()).Should().BeFalse("sem parentesco não há como saber");
    }

    private static DadoResolvido Resolvido(string parentesco) =>
        DadoResolvido.Resolvido(System.Text.Json.JsonSerializer.SerializeToElement(parentesco));

    private static Dictionary<string, DadoResolvido> Avaliado(DadoResolvido parentesco) => new() { [Parentesco] = parentesco };

    private static (int? Minimo, Subitem[] Subitens) Caso(string caso)
    {
        Subitem parentesco = new(Parentesco, false, Obrigatoriedade.Sempre, []);
        return caso switch
        {
            "minimoZero" => (0, [parentesco]),
            "minimoNaoDeclarado" => (null, [parentesco]),
            "semParentesco" => (1, [new Subitem("SEM_RENDA_MEMBRO_FAMILIA", false, Obrigatoriedade.Sempre, [])]),
            "parentescoOpcional" => (1, [parentesco with { Obrigatoriedade = Obrigatoriedade.Nunca }]),
            "parentescoComExibicao" => (1, [parentesco with { TemExibicao = true }]),
            "opcoesSemOCandidato" => (1, [parentesco with { Restricoes = [Opcoes("PAI_OU_MAE")] }]),
            "opcoesDasRespostas" => (1, [parentesco with { Restricoes = [new OpcoesDasRespostas(["PARENTESCOS_DECLARADOS"])] }]),
            _ => (1, [parentesco with { Restricoes = [Opcoes(CandidatoComoMembro.ProprioCandidato, "PAI_OU_MAE")] }]),
        };
    }

    private static OpcoesPermitidas Opcoes(params string[] valores) => new([new OpcoesCondicionadas(null, valores)]);

    private sealed record Subitem(string DadoCodigo, bool TemExibicao, Obrigatoriedade Obrigatoriedade, IReadOnlyList<RestricaoValor> Restricoes);
}
