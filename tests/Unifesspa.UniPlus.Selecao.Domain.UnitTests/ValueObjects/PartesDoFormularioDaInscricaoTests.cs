namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.InscricaoDeTeste;

public sealed class PartesDoFormularioDaInscricaoTests
{
    [Theory]
    [InlineData("INSCRICAO", true)]
    [InlineData("OUTRO", false)]
    public void ComParte_ParteOriginal_RetornaFormularioIgual(string codigo, bool levaAsOpcoes)
    {
        FormularioDaInscricao formulario = Completo();
        formulario.ComParte(formulario.ParteDoFormulario(codigo, levaAsOpcoes), codigo).Should().Be(formulario);
    }

    [Fact]
    public void ParteDoFormulario_DadosEGruposDeOutroFormulario_ExcluiOutros()
    {
        FormularioDaInscricao parte = Completo().ParteDoFormulario("INSCRICAO", true);
        parte.Preenchimento.Respostas.Keys.Should().BeEquivalentTo(ConjuntoBasicoDaInscricao.Cpf, "A");
        parte.Preenchimento.Grupos.Keys.Should().Equal("G");
        parte.Derivados.Should().BeEmpty();
        parte.DefinicoesDasRespostas.Should().ContainKey("A");
        parte.FormulariosDasRespostas.FormularioDoDado("B").Should().Be("OUTRO");
    }

    [Fact]
    public void ParteDoFormulario_Opcoes_SomenteQuandoEscolhido()
    {
        FormularioDaInscricao formulario = Completo();
        formulario.ParteDoFormulario("INSCRICAO", true).Preenchimento.Opcoes.Should().Be(formulario.Preenchimento.Opcoes);
        formulario.ParteDoFormulario("OUTRO", false).Preenchimento.Opcoes.Should().Be(OpcoesDeCursoDaInscricao.Reidratar(null, null));
    }

    [Fact]
    public void ParteDoFormulario_Aceites_FiltraPeloCodigoDoFormulario()
    {
        Completo().ParteDoFormulario("OUTRO", false).Preenchimento.Aceites.Should().ContainSingle()
            .Which.FormularioCodigo.Should().Be("OUTRO");
    }

    [Fact]
    public void ComParte_DadoRetirado_RemoveSomenteEsseDado()
    {
        FormularioDaInscricao formulario = Completo();
        FormularioDaInscricao parte = formulario.ParteDoFormulario("INSCRICAO", true);
        parte = parte.ComPreenchimento(parte.Preenchimento.ComRespostas(new Dictionary<string, JsonElement>()));
        FormularioDaInscricao resultado = formulario.ComParte(parte, "INSCRICAO");
        resultado.Preenchimento.Respostas.Keys.Should().Equal("B");
        resultado.Preenchimento.Grupos.Keys.Should().BeEquivalentTo("G", "H");
    }

    private static FormularioDaInscricao Completo()
    {
        FormularioDaInscricao original = NovaInscricao().Formulario;
        Dictionary<string, JsonElement> respostas = new() { [ConjuntoBasicoDaInscricao.Cpf] = JsonSerializer.SerializeToElement("valor"),
            ["A"] = JsonSerializer.SerializeToElement(1), ["B"] = JsonSerializer.SerializeToElement(2) };
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new() { ["G"] = [], ["H"] = [] };
        AceiteDeTermo[] aceites = [new("INSCRICAO", "T", Guid.Empty, "hash"), new("OUTRO", "T", Guid.Empty, "hash")];
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(Guid.Parse("10000000-0000-0000-0000-000000000001"), Guid.Parse("10000000-0000-0000-0000-000000000002")), respostas, grupos, aceites);
        FormulariosDasRespostas mapa = new(new Dictionary<string, string> { [ConjuntoBasicoDaInscricao.Cpf] = "INSCRICAO", ["A"] = "INSCRICAO", ["B"] = "OUTRO" },
            new Dictionary<string, string> { ["G"] = "INSCRICAO", ["H"] = "OUTRO" }, []);
        return FormularioDaInscricao.Reidratar(original.VersaoFormularioId, preenchimento,
            new Dictionary<string, JsonElement> { ["D"] = JsonSerializer.SerializeToElement(3) },
            new Dictionary<string, DefinicaoDaResposta> { ["A"] = new(TipoDoValorDeResposta.Texto, false, false) }, mapa);
    }
}
