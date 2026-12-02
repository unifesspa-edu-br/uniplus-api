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

    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(true, false, 1)]
    [InlineData(true, true, 2)]
    public void Distribuir_PartesAlteradas_CriaUmaCorrecaoPorParte(bool alteraPrimeiro, bool alteraOutro, int quantidade)
    {
        FormularioDaInscricao enviado = Completo();
        CorrecoesDaInscricao correcoes = Colecao([]);
        Dictionary<string, JsonElement> respostas = new(enviado.Preenchimento.Respostas);
        if (alteraPrimeiro) respostas["A"] = JsonSerializer.SerializeToElement(10);
        if (alteraOutro) respostas["B"] = JsonSerializer.SerializeToElement(20);
        FormularioDaInscricao editado = enviado.ComPreenchimento(enviado.Preenchimento.ComRespostas(respostas));
        correcoes.Distribuir(editado, enviado);
        correcoes.Novas.Should().HaveCount(quantidade);
        correcoes.Sobre(enviado).Should().Be(editado);
        correcoes.Alteradas.Should().BeEmpty();
    }

    [Fact]
    public void Distribuir_CorrecaoExistente_AtualizaParteEPreservaEnviado()
    {
        FormularioDaInscricao enviado = Completo();
        CorrecaoPendente correcao = CorrecaoPendente.Criar(InscricaoId, PrimeiroId, enviado.ParteDoFormulario("INSCRICAO", true));
        CorrecoesDaInscricao correcoes = Colecao([correcao]);
        Dictionary<string, JsonElement> respostas = new(enviado.Preenchimento.Respostas) { ["A"] = JsonSerializer.SerializeToElement(10) };
        FormularioDaInscricao editado = enviado.ComPreenchimento(enviado.Preenchimento.ComRespostas(respostas));
        correcoes.Distribuir(editado, enviado);
        correcoes.Alteradas.Should().ContainSingle().Which.Should().BeSameAs(correcao);
        correcoes.Novas.Should().BeEmpty();
        correcoes.Sobre(enviado).Should().Be(editado);
        enviado.Preenchimento.Respostas["A"].GetInt32().Should().Be(1);
    }

    [Fact]
    public void Distribuir_DoisFormularios_OpcoesFicamSomenteNoFormularioDoCpf()
    {
        FormularioDaInscricao enviado = Completo();
        Dictionary<string, JsonElement> respostas = new(enviado.Preenchimento.Respostas) { ["A"] = JsonSerializer.SerializeToElement(10), ["B"] = JsonSerializer.SerializeToElement(20) };
        CorrecoesDaInscricao correcoes = Colecao([]);
        correcoes.Distribuir(enviado.ComPreenchimento(enviado.Preenchimento.ComRespostas(respostas)), enviado);
        correcoes.Novas.Single(c => c.PreenchimentoId == PrimeiroId).Formulario.Preenchimento.Opcoes.Should().Be(enviado.Preenchimento.Opcoes);
        correcoes.Novas.Single(c => c.PreenchimentoId == OutroId).Formulario.Preenchimento.Opcoes.Should().Be(OpcoesDeCursoDaInscricao.Reidratar(null, null));
    }

    private static readonly Guid InscricaoId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid PrimeiroId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    private static readonly Guid OutroId = Guid.Parse("20000000-0000-0000-0000-000000000003");

    private static CorrecoesDaInscricao Colecao(IEnumerable<CorrecaoPendente> existentes) => new(InscricaoId,
        new Dictionary<string, Guid> { ["INSCRICAO"] = PrimeiroId, ["OUTRO"] = OutroId }, existentes);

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
