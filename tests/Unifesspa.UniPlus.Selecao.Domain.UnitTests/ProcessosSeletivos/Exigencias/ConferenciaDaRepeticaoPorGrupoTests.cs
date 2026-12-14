namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Exigencias;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

/// <summary>
/// A exigência que repete por grupo nomeia um grupo coletado por algum formulário do processo, e todos os campos dele são conhecidos
/// no formulário que entrega a exigência, até a fase dela (UNI-REQ-0069, UNI-REQ-0146).
/// </summary>
public sealed class ConferenciaDaRepeticaoPorGrupoTests
{
    private static readonly IReadOnlySet<string> NenhumDado = new HashSet<string>(StringComparer.Ordinal);

    private const string Campo = ".grupoDoFormularioParaRepeticao";
    private const string DadoDaBanca = "resultado_da_banca";
    private const string OutroDadoDaBanca = "parecer_da_banca";

    private readonly FaseCronograma _inscricao = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
    private readonly FaseCronograma _habilitacao = FaseDeTeste.Criar(3, "HABILITACAO", organizadaEmChamadas: false);
    private readonly FormularioDeclarado _daInscricao;
    private readonly FormularioDeclarado _daHabilitacao;

    public ConferenciaDaRepeticaoPorGrupoTests()
    {
        _daInscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        _daHabilitacao = ColetaDeTeste.Obrigatorio("HABILITACAO", _habilitacao);
    }

    private static GrupoDoGrafo Grupo(string codigo, int ordem, params string[] campos) =>
        new(codigo, ordem, null, [], [.. campos.Select(static (campo, indice) => new ItemDoGrafo(campo, indice + 1, null, []))]);

    private ConhecimentoDosDados Conhecimento(params ColetaDoFormulario[] coletas) =>
        new(
            coletas,
            new CatalogoDosDadosCitados(
                new Dictionary<string, string> { [DadoDaBanca] = "HABILITACAO", [OutroDadoDaBanca] = "HABILITACAO" }, [], new Dictionary<string, IReadOnlyCollection<string>>()),
            [_inscricao, _habilitacao]);

    private ColetaDoFormulario Inscricao(params GrupoDoGrafo[] grupos) => new(_daInscricao, [], grupos, [], []);

    private ColetaDoFormulario Habilitacao(params GrupoDoGrafo[] grupos) => new(_daHabilitacao, [], grupos, [], []);

    private RepeticaoDaExigencia NaInscricao(int posicao, string grupo) => new($"documentosExigidos.regrasDeComprovacao[{posicao}]", grupo, _daInscricao.Codigo, _inscricao.Id);

    private RepeticaoDaExigencia NaHabilitacao(int posicao, string grupo) => new($"documentosExigidos.regrasDeComprovacao[{posicao}]", grupo, _daHabilitacao.Codigo, _habilitacao.Id);

    private static List<(string? Campo, string Codigo)> Causas(IEnumerable<FieldError> causas) =>
        [.. causas.Select(static causa => (causa.Field, causa.Error.Code))];

    [Fact(DisplayName = "O grupo coletado no formulário que entrega a exigência é aceito")]
    public void GrupoDoProprioFormulario_Aceita()
    {
        ConhecimentoDosDados conhecimento = Conhecimento(Inscricao(Grupo("composicao", 1, "nome_do_membro", "renda_do_membro")));

        ConferenciaDaRepeticaoPorGrupo.Conferir(conhecimento, [NaInscricao(0, "composicao")]).Should().BeEmpty();
    }

    [Fact(DisplayName = "O grupo coletado em formulário já alcançado é aceito")]
    public void GrupoDeFormularioAlcancado_Aceita()
    {
        ConhecimentoDosDados conhecimento = Conhecimento(Inscricao(Grupo("composicao", 1, "nome_do_membro")), Habilitacao());

        ConferenciaDaRepeticaoPorGrupo.Conferir(conhecimento, [NaHabilitacao(0, "composicao")]).Should().BeEmpty();
    }

    [Fact(DisplayName = "O grupo que nenhum formulário coleta é recusado no campo da repetição, sem as demais causas")]
    public void GrupoInexistente_RecusaSoEssaCausa()
    {
        ConhecimentoDosDados conhecimento = Conhecimento(Inscricao(Grupo("composicao", 1, "nome_do_membro")));

        Causas(ConferenciaDaRepeticaoPorGrupo.Conferir(conhecimento, [NaInscricao(0, "pessoas_juridicas")])).Should().Equal(
            ("documentosExigidos.regrasDeComprovacao[0]" + Campo, ValidadorRepeticaoPorGrupo.GrupoInexistente));
    }

    [Fact(DisplayName = "O grupo coletado só em formulário que a exigência não alcança é recusado")]
    public void GrupoNaoAlcancado_Recusa()
    {
        ConhecimentoDosDados conhecimento = Conhecimento(Inscricao(), Habilitacao(Grupo("composicao", 1, "nome_do_membro")));

        Causas(ConferenciaDaRepeticaoPorGrupo.Conferir(conhecimento, [NaInscricao(0, "composicao")])).Should().Equal(
            ("documentosExigidos.regrasDeComprovacao[0]" + Campo, ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior));
    }

    [Fact(DisplayName = "O campo do grupo que só fica conhecido em fase posterior é recusado, mesmo que nenhuma condição o cite")]
    public void CampoDeFasePosterior_Recusa()
    {
        ConhecimentoDosDados conhecimento = Conhecimento(Inscricao(Grupo("avaliados", 1, "nome_do_avaliado", DadoDaBanca)));

        Causas(ConferenciaDaRepeticaoPorGrupo.Conferir(conhecimento, [NaInscricao(0, "avaliados")])).Should().Equal(
            ("documentosExigidos.regrasDeComprovacao[0]" + Campo, ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior));
    }

    [Fact(DisplayName = "Dois campos recusados dão duas causas, na ordem dos campos, e a mensagem nomeia o campo")]
    public void DoisCamposRecusados_DuasCausasNaOrdemDosCampos()
    {
        ConhecimentoDosDados conhecimento = Conhecimento(Inscricao(Grupo("avaliados", 1, OutroDadoDaBanca, "nome_do_avaliado", DadoDaBanca)));

        IReadOnlyList<FieldError> causas = ConferenciaDaRepeticaoPorGrupo.Conferir(conhecimento, [NaInscricao(0, "avaliados")]);

        causas.Should().HaveCount(2);
        causas[0].Error.Message.Should().Contain($"'{OutroDadoDaBanca}'");
        causas[1].Error.Message.Should().Contain($"'{DadoDaBanca}'");
    }

    [Fact(DisplayName = "Quatro exigências dão as causas das três recusadas, na ordem delas, e nenhuma para a que vale")]
    public void QuatroExigencias_AcumulaAsCausasNaOrdemDasExigencias()
    {
        ConhecimentoDosDados conhecimento = Conhecimento(
            Inscricao(Grupo("avaliados", 1, DadoDaBanca), Grupo("composicao", 2, "nome_do_membro")),
            Habilitacao(Grupo("habilitados", 1, "nome_do_habilitado")));

        IReadOnlyList<RepeticaoDaExigencia> repeticoes =
            [NaInscricao(0, "pessoas_juridicas"), NaInscricao(1, "habilitados"), NaInscricao(2, "avaliados"), NaHabilitacao(3, "composicao")];

        Causas(ConferenciaDaRepeticaoPorGrupo.Conferir(conhecimento, repeticoes)).Should().Equal(
            ("documentosExigidos.regrasDeComprovacao[0]" + Campo, ValidadorRepeticaoPorGrupo.GrupoInexistente),
            ("documentosExigidos.regrasDeComprovacao[1]" + Campo, ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior),
            ("documentosExigidos.regrasDeComprovacao[2]" + Campo, ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior));
    }

    [Fact(DisplayName = "A condição da exigência e o grupo que citam o mesmo dado posterior dão duas causas, em campos diferentes")]
    public void GatilhoEGrupoCitandoOMesmoDadoPosterior_DuasCausas()
    {
        ConhecimentoDosDados conhecimento = Conhecimento(Inscricao(Grupo("avaliados", 1, DadoDaBanca)));

        IReadOnlyList<FieldError> doGatilho = ConferenciaDosGatilhosDasExigencias.Conferir(
            conhecimento, [new GatilhoDaExigencia(
                0, _daInscricao.Codigo, _inscricao.Id, [CondicaoGatilho.Criar(0, DadoDaBanca, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!], "avaliados")], NenhumDado);
        IReadOnlyList<FieldError> doGrupo = ConferenciaDaRepeticaoPorGrupo.Conferir(conhecimento, [NaInscricao(0, "avaliados")]);

        Causas([.. doGatilho, .. doGrupo]).Should().Equal(
            ("documentosExigidos.exigencias[0].condicoes[0][0].codigoDoDado", ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior),
            ("documentosExigidos.regrasDeComprovacao[0]" + Campo, ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior));
    }

    [Fact(DisplayName = "A exigência cujo formulário o processo não tem na fase dela só recebe a recusa do grupo inexistente")]
    public void ExigenciaSemFormularioNaFase_NaoRecebeRecusaDeCampo()
    {
        ConhecimentoDosDados conhecimento = Conhecimento(Inscricao(Grupo("avaliados", 1, DadoDaBanca)));

        ConferenciaDaRepeticaoPorGrupo.Conferir(conhecimento, [NaHabilitacao(0, "avaliados")]).Should().BeEmpty();
    }
}
