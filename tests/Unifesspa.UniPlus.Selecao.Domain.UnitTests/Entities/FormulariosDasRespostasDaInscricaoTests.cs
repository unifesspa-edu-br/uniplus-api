namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static InscricaoDeTeste;

public sealed class FormulariosDasRespostasDaInscricaoTests
{
    private static FormulariosDasRespostas Formularios() => new(
        new Dictionary<string, string> { ["NOME"] = "INSCRICAO" }, [],
        new Dictionary<string, string> { ["INSCRICAO"] = "inscricao" });

    [Fact]
    public void Criar_DicionarioAlteradoDepois_PreservaOsFormularios()
    {
        Dictionary<string, string> dados = new() { ["NOME"] = "INSCRICAO" };
        FormulariosDasRespostas formularios = new(dados, [], []);
        dados["NOME"] = "OUTRO";
        formularios.FormularioDoDado("NOME").Should().Be("INSCRICAO");
    }

    [Fact]
    public void AdotarVersao_VersaoNova_GuardaFormulariosDasRespostas()
    {
        Inscricao inscricao = NovaInscricao();
        FormulariosDasRespostas formularios = Formularios();
        inscricao.AdotarVersao(VersaoRetificada, Admitidas with { Formularios = formularios }).IsSuccess.Should().BeTrue();
        inscricao.Formulario.FormulariosDasRespostas.Should().Be(formularios);
    }

    [Fact]
    public void AdotarVersao_FormularioRetirado_RegistraCodigoRetirado()
    {
        Inscricao inscricao = NovaInscricao();
        SalvarOpcoes(inscricao, null, null, Admitidas with { Formularios = Formularios() }).IsSuccess.Should().BeTrue();
        inscricao.AdotarVersao(VersaoRetificada, Admitidas).IsSuccess.Should().BeTrue();
        inscricao.Formulario.FormulariosDasRespostas.Retirados.Should().Equal("INSCRICAO");
    }

    [Fact]
    public void AdotarVersao_VariasVersoes_MantemRetiradosQueNaoVoltaram()
    {
        Inscricao inscricao = NovaInscricao();
        SalvarOpcoes(inscricao, null, null, Admitidas with { Formularios = Formularios() }).IsSuccess.Should().BeTrue();
        inscricao.AdotarVersao(VersaoRetificada, Admitidas).IsSuccess.Should().BeTrue();
        inscricao.AdotarVersao(Guid.NewGuid(), Admitidas).IsSuccess.Should().BeTrue();
        inscricao.Formulario.FormulariosDasRespostas.Retirados.Should().Equal("INSCRICAO");
        inscricao.AdotarVersao(Guid.NewGuid(), Admitidas with { Formularios = Formularios() }).IsSuccess.Should().BeTrue();
        inscricao.Formulario.FormulariosDasRespostas.Retirados.Should().BeEmpty();
    }

    [Fact]
    public void Salvar_RespostasAdmitidas_GuardaFormulariosDasRespostas()
    {
        Inscricao inscricao = NovaInscricao();
        FormulariosDasRespostas formularios = Formularios();
        SalvarOpcoes(inscricao, null, null, Admitidas with { Formularios = formularios }).IsSuccess.Should().BeTrue();
        inscricao.Formulario.FormulariosDasRespostas.Should().Be(formularios);
    }

    [Fact]
    public void ComFormulariosDasRespostas_CalculadoGravadoQueAVersaoNaoDeclara_ContinuaNoFormularioQueOGravou()
    {
        FormularioDaInscricao gravado = ComFaixaEtariaGravada(new Dictionary<string, JsonElement> { ["FAIXA_ETARIA"] = JsonSerializer.SerializeToElement(30) });

        FormularioDaInscricao novo = gravado.ComFormulariosDasRespostas(Formularios());

        novo.FormulariosDasRespostas.FormularioDoDado("FAIXA_ETARIA").Should().Be("INSCRICAO");
        novo.FormulariosDasRespostas.FormularioDoDado("NOME").Should().Be("INSCRICAO");
    }

    [Fact]
    public void ComFormulariosDasRespostas_CalculadoQueNaoFicouGravado_NaoGanhaFormulario()
    {
        FormularioDaInscricao gravado = ComFaixaEtariaGravada(new Dictionary<string, JsonElement>());

        FormularioDaInscricao novo = gravado.ComFormulariosDasRespostas(Formularios());

        novo.FormulariosDasRespostas.FormularioDoDado("FAIXA_ETARIA").Should().BeNull();
    }

    private static FormularioDaInscricao ComFaixaEtariaGravada(Dictionary<string, JsonElement> derivados) => FormularioDaInscricao.Reidratar(
        Guid.CreateVersion7(),
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
        derivados, new Dictionary<string, DefinicaoDaResposta>(),
        new FormulariosDasRespostas(new Dictionary<string, string> { ["NOME"] = "INSCRICAO", ["FAIXA_ETARIA"] = "INSCRICAO" }, [],
            new Dictionary<string, string> { ["INSCRICAO"] = "inscricao" }));
}
