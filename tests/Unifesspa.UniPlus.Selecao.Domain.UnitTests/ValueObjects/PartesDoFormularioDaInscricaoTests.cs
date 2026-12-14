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
    [Fact]
    public void SomenteDosFormularios_DuasCorrecoes_AplicaSomenteASelecionadaComAMesmaInstancia()
    {
        FormularioDaInscricao enviado = Completo();
        CorrecoesDaInscricao correcoes = Colecao([]);
        correcoes.DoFormulario("INSCRICAO", enviado);
        correcoes.DoFormulario("OUTRO", enviado);
        CorrecoesDaInscricao selecao = correcoes.SomenteDosFormularios(["INSCRICAO"]);
        selecao.Todas.Should().ContainSingle().Which.Should().BeSameAs(correcoes.Novas.Single(c => c.PreenchimentoId == PrimeiroId));
        selecao.Novas.Should().BeEmpty();
        selecao.Alteradas.Should().BeEmpty();
    }

    [Fact]
    public void SomenteDosFormularios_SemCorrecao_NaoCriaCorrecao()
    {
        CorrecoesDaInscricao correcoes = Colecao([]);
        CorrecoesDaInscricao selecao = correcoes.SomenteDosFormularios(["OUTRO"]);
        selecao.Todas.Should().BeEmpty();
        selecao.Novas.Should().BeEmpty();
        selecao.RecebeCorrecao("OUTRO").Should().BeTrue();
        correcoes.Todas.Should().BeEmpty();
    }

    [Fact]
    public void SomenteDosFormularios_CodigoDesconhecido_Recusa()
    {
        CorrecoesDaInscricao correcoes = Colecao([]);
        Action selecionar = () => correcoes.SomenteDosFormularios(["AUSENTE"]);
        selecionar.Should().Throw<ArgumentException>().WithMessage("*AUSENTE*inscrição*");
    }

    [Fact]
    public void RecebeCorrecao_FormularioEnviado_IdentificaPreenchimento()
    {
        CorrecoesDaInscricao correcoes = Colecao([]);
        correcoes.RecebeCorrecao("INSCRICAO").Should().BeTrue();
        correcoes.RecebeCorrecao("AUSENTE").Should().BeFalse();
    }

    [Fact]
    public void DoFormulario_SemCorrecao_CriaComParteEnviadaUmaUnicaVez()
    {
        FormularioDaInscricao enviado = Completo();
        CorrecoesDaInscricao correcoes = Colecao([]);
        CorrecaoPendente criada = correcoes.DoFormulario("INSCRICAO", enviado);
        criada.Formulario.Should().Be(enviado.ParteDoFormulario("INSCRICAO", true));
        correcoes.DoFormulario("INSCRICAO", enviado).Should().BeSameAs(criada);
        correcoes.Novas.Should().ContainSingle().Which.Should().BeSameAs(criada);
    }

    [Fact]
    public void DoFormulario_CorrecaoExistente_RetornaSemCriarOutra()
    {
        FormularioDaInscricao enviado = Completo();
        CorrecaoPendente existente = CorrecaoPendente.Criar(InscricaoId, OutroId, enviado.ParteDoFormulario("OUTRO", false));
        CorrecoesDaInscricao correcoes = Colecao([existente]);
        correcoes.DoFormulario("OUTRO", enviado).Should().BeSameAs(existente);
        correcoes.Novas.Should().BeEmpty();
    }

    [Fact]
    public void MarcarRetirada_CorrecaoExistenteEMarcacaoRepetida_RegistraUmaAlteracao()
    {
        FormularioDaInscricao enviado = Completo();
        CorrecaoPendente correcao = CorrecaoPendente.Criar(InscricaoId, PrimeiroId, enviado.ParteDoFormulario("INSCRICAO", true));
        CorrecoesDaInscricao correcoes = Colecao([correcao]);
        Guid arquivoId = Guid.NewGuid();
        correcoes.MarcarRetirada("INSCRICAO", arquivoId, enviado);
        correcoes.MarcarRetirada("INSCRICAO", arquivoId, enviado);
        correcao.ArquivosRetirados.Should().ContainSingle().Which.Should().Be(arquivoId);
        correcoes.Alteradas.Should().ContainSingle().Which.Should().BeSameAs(correcao);
        correcoes.Novas.Should().BeEmpty();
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

    private static readonly Guid InscricaoId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid PrimeiroId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    private static readonly Guid OutroId = Guid.Parse("20000000-0000-0000-0000-000000000003");

    private static CorrecoesDaInscricao Colecao(IEnumerable<CorrecaoPendente> existentes) => new(InscricaoId,
        new Dictionary<string, Guid> { ["INSCRICAO"] = PrimeiroId, ["OUTRO"] = OutroId }, existentes);

    private static Dictionary<string, JsonElement> Respostas() => new()
    {
        [ConjuntoBasicoDaInscricao.Cpf] = JsonSerializer.SerializeToElement("valor"),
        ["A"] = JsonSerializer.SerializeToElement(1),
        ["B"] = JsonSerializer.SerializeToElement(2)
    };

    private static FormularioDaInscricao Completo()
    {
        FormularioDaInscricao original = NovaInscricao().Formulario;
        Dictionary<string, JsonElement> respostas = Respostas();
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new() { ["G"] = [new("membro-1", new Dictionary<string, JsonElement> { ["A"] = JsonSerializer.SerializeToElement(1) })], ["H"] = [] };
        AceiteDeTermo[] aceites = [new("INSCRICAO", "T", Guid.Empty, "hash"), new("OUTRO", "T", Guid.Empty, "hash")];
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(Guid.Parse("10000000-0000-0000-0000-000000000001"), Guid.Parse("10000000-0000-0000-0000-000000000002")), respostas, grupos, aceites);
        FormulariosDasRespostas mapa = new(new Dictionary<string, string> { [ConjuntoBasicoDaInscricao.Cpf] = "INSCRICAO", ["A"] = "INSCRICAO", ["B"] = "OUTRO" },
            new Dictionary<string, string> { ["G"] = "INSCRICAO", ["H"] = "OUTRO" }, new Dictionary<string, string> { ["INSCRICAO"] = "INSCRICAO", ["OUTRO"] = "INSCRICAO" });
        return FormularioDaInscricao.Reidratar(original.VersaoFormularioId, preenchimento,
            new Dictionary<string, JsonElement> { ["D"] = JsonSerializer.SerializeToElement(3) },
            new Dictionary<string, DefinicaoDaResposta> { ["A"] = new(TipoDoValorDeResposta.Texto, false, false) }, mapa);
    }
}
