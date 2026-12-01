namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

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
}
