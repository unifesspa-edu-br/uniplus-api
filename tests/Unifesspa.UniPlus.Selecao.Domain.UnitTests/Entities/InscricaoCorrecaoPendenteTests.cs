namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.InscricaoDeTeste;

public sealed class InscricaoCorrecaoPendenteTests
{
    [Fact]
    public void SalvarNaCorrecao_CanceladaComPrecondicaoEFormularioInvalidos_RecusaCancelamentoPrimeiro()
    {
        Inscricao inscricao = InscricaoEnviadaComFormularios();
        inscricao.Cancelar(null, "conta-1", Instante(), PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();
        CorrecoesDaInscricao correcoes = CriarCorrecoes(inscricao);
        Result resultado = inscricao.SalvarNaCorrecao(correcoes, Invalido(), AdmitidasPara(inscricao), PrecondicaoIfMatch.Ausente);
        resultado.Error!.Code.Should().Be(InscricaoErrorCodes.InscricaoCancelada);
    }

    [Fact]
    public void SalvarNaCorrecao_PrecondicaoObsoletaEFormularioInvalido_RecusaSemAlterarEstado()
    {
        Inscricao inscricao = InscricaoEnviadaComFormularios();
        CorrecoesDaInscricao correcoes = CriarCorrecoes(inscricao);
        Salvar(inscricao, correcoes, Respostas(("RG_NUMERO", "123456"))).IsSuccess.Should().BeTrue();
        CorrecaoPendente correcao = correcoes.Novas.First(c => c.Formulario.Preenchimento.Respostas.ContainsKey("RG_NUMERO"));
        FormularioDaInscricao anterior = correcao.Formulario;
        int revisao = inscricao.Revisao;
        Result resultado = inscricao.SalvarNaCorrecao(correcoes, Invalido(), AdmitidasPara(inscricao), PrecondicaoIfMatch.DeTags(["\"obsoleta\""]));
        resultado.Error!.Code.Should().Be(InscricaoErrorCodes.PrecondicaoFalhou);
        correcao.Formulario.Should().BeSameAs(anterior);
        inscricao.Revisao.Should().Be(revisao);
    }

    [Fact]
    public void SalvarNaCorrecao_RecusasIndependentes_AcumulaComoNoRascunho()
    {
        Inscricao rascunho = NovaInscricao();
        Inscricao inscricao = InscricaoEnviadaComFormularios();
        CorrecoesDaInscricao correcoes = CriarCorrecoes(inscricao);
        FormularioDaInscricao anterior = correcoes.Sobre(inscricao.Formulario);
        int revisao = inscricao.Revisao;
        Result esperado = rascunho.Salvar(Invalido(), Admitidas, PrecondicaoIfMatch.DeTags([rascunho.ETag]));
        Result resultado = inscricao.SalvarNaCorrecao(correcoes, Invalido(), AdmitidasPara(inscricao), PrecondicaoIfMatch.DeTags([inscricao.ETag]));
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            esperado.Errors.Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message)));
        resultado.Errors.Should().HaveCount(3);
        correcoes.Sobre(inscricao.Formulario).Should().BeEquivalentTo(anterior);
        inscricao.Revisao.Should().Be(revisao);
    }

    [Fact]
    public void SalvarNaCorrecao_GravacoesValidas_PreservamAusenteEFormularioEnviadoEAvancamUmaVezCada()
    {
        Inscricao inscricao = InscricaoEnviadaComFormularios();
        CorrecoesDaInscricao correcoes = CriarCorrecoes(inscricao);
        FormularioDaInscricao enviado = inscricao.Formulario;
        int revisao = inscricao.Revisao;
        Salvar(inscricao, correcoes, Respostas(("RG_NUMERO", "123456"))).IsSuccess.Should().BeTrue();
        inscricao.Revisao.Should().Be(revisao + 1);
        Salvar(inscricao, correcoes, new Dictionary<string, JsonElement>()).IsSuccess.Should().BeTrue();
        inscricao.Revisao.Should().Be(revisao + 2);
        correcoes.Sobre(inscricao.Formulario).Preenchimento.Respostas["RG_NUMERO"].GetString().Should().Be("123456");
        inscricao.Formulario.Should().BeSameAs(enviado);
        inscricao.Formulario.Preenchimento.Respostas.Should().NotContainKey("RG_NUMERO");
    }

    [Fact]
    public void ComAsCorrecoes_FormularioAlterado_DevolveVisaoSemAlterarOriginal()
    {
        Inscricao inscricao = InscricaoEnviadaComFormularios();
        CorrecoesDaInscricao correcoes = CriarCorrecoes(inscricao);
        Salvar(inscricao, correcoes, Respostas(("RG_NUMERO", "123456"))).IsSuccess.Should().BeTrue();
        FormularioDaInscricao enviado = inscricao.Formulario;
        Inscricao visao = inscricao.ComAsCorrecoes(correcoes);
        visao.Should().NotBeSameAs(inscricao);
        visao.Formulario.Should().BeEquivalentTo(correcoes.Sobre(inscricao.Formulario));
        visao.Id.Should().Be(inscricao.Id);
        visao.Revisao.Should().Be(inscricao.Revisao);
        inscricao.Formulario.Should().BeSameAs(enviado);
        inscricao.Formulario.Preenchimento.Respostas.Should().NotContainKey("RG_NUMERO");
    }

    [Fact]
    public void SalvarNaCorrecao_Rascunho_LancaExcecaoClara()
    {
        Inscricao inscricao = NovaInscricao();
        Action salvar = () => inscricao.SalvarNaCorrecao(CriarCorrecoes(inscricao), Invalido(), Admitidas, PrecondicaoIfMatch.Ausente);
        salvar.Should().Throw<InvalidOperationException>().WithMessage("*rascunho*");
    }

    [Fact]
    public void SalvarNaCorrecao_DoisFormularios_AtualizaDuasCorrecoesEAvancaUmaRevisao()
    {
        Inscricao inscricao = InscricaoEnviadaComFormularios();
        CorrecoesDaInscricao correcoes = CriarCorrecoes(inscricao);
        int revisao = inscricao.Revisao;
        Result resultado = Salvar(inscricao, correcoes, Respostas(("RG_NUMERO", "123456"), ("TELEFONE", "11999999999")));
        resultado.IsSuccess.Should().BeTrue();
        correcoes.Novas.Should().HaveCount(2);
        correcoes.Novas.Should().Contain(c => c.Formulario.Preenchimento.Respostas.ContainsKey("RG_NUMERO"));
        correcoes.Novas.Should().Contain(c => c.Formulario.Preenchimento.Respostas.ContainsKey("TELEFONE"));
        inscricao.Revisao.Should().Be(revisao + 1);
    }

    [Fact]
    public void Submeter_CorrecaoPendenteComIndicacao_EmiteNovoComprovante()
    {
        Inscricao inscricao = InscricaoEnviadaComFormularios();
        CorrecoesDaInscricao correcoes = CriarCorrecoes(inscricao);
        RespostasAdmitidas admitidas = AdmitidasPara(inscricao) with { OpcoesDeCurso = new(1, true) };
        PreenchimentoDoCandidato pedido = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, null, OfertaDoProcesso), Respostas(), SemGrupos(), SemAceites());
        inscricao.SalvarNaCorrecao(correcoes, pedido, admitidas, PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();
        Inscricao visao = inscricao.ComAsCorrecoes(correcoes);
        Result<ComprovanteInscricao> resultado = visao.Submeter("000123", visao.Formulario.Preenchimento, admitidas,
            Apuracao(FormularioDeTeste.AvaliacaoSemOcultos), PrecondicaoIfMatch.DeTags([visao.ETag]), Instante());
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.OfertaCursoListaDeEsperaId.Should().Be(OfertaDoProcesso);
        resultado.Value.IntegridadeConfere().Should().BeTrue();
    }

    private static Inscricao InscricaoEnviadaComFormularios()
    {
        Inscricao inscricao = NovaInscricaoEnviada();
        FormularioDaInscricao formulario = inscricao.Formulario;
        FormulariosDasRespostas formularios = new(new Dictionary<string, string>
        {
            ["CPF"] = "PRIMEIRO",
            ["RG_NUMERO"] = "PRIMEIRO",
            ["TELEFONE"] = "SEGUNDO",
        }, [], new Dictionary<string, string> { ["PRIMEIRO"] = "INSCRICAO", ["SEGUNDO"] = "INSCRICAO" });
        FormularioDaInscricao enviado = FormularioDaInscricao.Reidratar(formulario.VersaoFormularioId, formulario.Preenchimento,
            formulario.Derivados, formulario.DefinicoesDasRespostas, formularios);
        return Inscricao.Reidratar(inscricao.Id, inscricao.ProcessoSeletivoId, inscricao.Titular, inscricao.Estado, enviado,
            inscricao.Revisao, new DatasDeGravacaoDaInscricao(inscricao.CreatedAt, inscricao.UpdatedAt));
    }

    private static CorrecoesDaInscricao CriarCorrecoes(Inscricao inscricao) => new(inscricao.Id,
        new Dictionary<string, Guid> { ["PRIMEIRO"] = Guid.NewGuid(), ["SEGUNDO"] = Guid.NewGuid() }, []);

    private static RespostasAdmitidas AdmitidasPara(Inscricao inscricao) =>
        Admitidas with { Formularios = inscricao.Formulario.FormulariosDasRespostas };

    private static Result Salvar(Inscricao inscricao, CorrecoesDaInscricao correcoes, Dictionary<string, JsonElement> respostas) =>
        inscricao.SalvarNaCorrecao(correcoes, Recebido(respostas, SemGrupos(), SemAceites()), AdmitidasPara(inscricao), PrecondicaoIfMatch.DeTags([inscricao.ETag]));

    private static PreenchimentoDoCandidato Invalido() => PreenchimentoDoCandidato.ParaValidacao(
        OpcoesDeCursoDaInscricao.Reidratar(Guid.Empty, null),
        new Dictionary<string, JsonElement> { ["INEXISTENTE"] = JsonSerializer.SerializeToElement("valor"), ["DESEJA_NOME_SOCIAL"] = JsonSerializer.SerializeToElement("inválido") },
        SemGrupos(), SemAceites());
}
