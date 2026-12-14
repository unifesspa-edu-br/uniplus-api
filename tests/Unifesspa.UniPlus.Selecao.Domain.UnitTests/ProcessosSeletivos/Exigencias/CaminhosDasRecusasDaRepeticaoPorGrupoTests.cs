namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Exigencias;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaRepeticaoPorGrupo;

/// <summary>
/// Na gravação, a recusa da repetição por grupo aponta o grupo da regra no caminho dela no pedido; na publicação, aponta a exigência
/// pela posição dela no documento. As regras saem na ordem, cada uma com todas as causas (ADR-0023, ADR-0125).
/// </summary>
public sealed class CaminhosDasRecusasDaRepeticaoPorGrupoTests
{
    private const string Campo = ".grupoDoFormularioParaRepeticao";
    private const string GrupoQueOProcessoNaoTem = "PESSOAS_JURIDICAS";
    private const string GrupoInexistente = "RegraDeComprovacao.GrupoParaRepeticaoNaoDeclarado";

    private static RegraDeComprovacao RegraDeDocumento(
        Guid fase, int ordem, string? repetePeloGrupo = null, PapelDoFormularioDeTeste papel = PapelDoFormularioDeTeste.Inscricao) =>
        RegraDeComprovacao.CriarRegraDeDocumento(
            ApoioDaRepeticaoPorGrupo.Documento(fase, papel), ordem, grupoDoFormularioParaRepeticao: repetePeloGrupo).Value!;

    private static RegraDeComprovacao Grupo(int ordem, string? repetePeloGrupo, params RegraDeComprovacao[] itens) =>
        RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.TodosOsItens, null, null), ordem, [], itens, repetePeloGrupo).Value!;

    private static List<(string? Campo, string Codigo)> Recusas(Result resultado) =>
        [.. resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code))];

    [Fact(DisplayName = "As repetições saem na ordem do pedido, cada uma na posição da regra")]
    public void DefinirDocumentosExigidos_GrupoInexistenteECampoNaoAlcancado_NaOrdemDoPedido()
    {
        (ProcessoSeletivo processo, FaseCronograma inscricao, _) = Processo();

        Result resultado = processo.DefinirDocumentosExigidos(
        [
            RegraDeDocumento(inscricao.Id, 0, Composicao),
            RegraDeDocumento(inscricao.Id, 1),
            RegraDeDocumento(inscricao.Id, 2, GrupoQueOProcessoNaoTem),
        ]);

        Recusas(resultado).Should().Equal(
            ("regrasDeComprovacao[0]" + Campo, ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior),
            ("regrasDeComprovacao[2]" + Campo, GrupoInexistente));
    }

    [Fact(DisplayName = "A regra de grupo inexistente não esconde a recusa dos campos de outra regra")]
    public void DefinirDocumentosExigidos_GrupoInexistenteNumaRegra_NaoCortaAsDemais()
    {
        (ProcessoSeletivo processo, FaseCronograma inscricao, _) = Processo();

        Result resultado = processo.DefinirDocumentosExigidos([RegraDeDocumento(inscricao.Id, 0, GrupoQueOProcessoNaoTem), RegraDeDocumento(inscricao.Id, 1, Composicao)]);

        Recusas(resultado).Select(static recusa => recusa.Campo).Should().Equal("regrasDeComprovacao[0]" + Campo, "regrasDeComprovacao[1]" + Campo);
    }

    [Fact(DisplayName = "A repetição de um item de grupo aponta a posição do item dentro do grupo")]
    public void DefinirDocumentosExigidos_ItemDeGrupoComGrupoInexistente_ApontaOItem()
    {
        (ProcessoSeletivo processo, FaseCronograma inscricao, _) = Processo();

        Result resultado = processo.DefinirDocumentosExigidos(
            [Grupo(0, null, RegraDeDocumento(inscricao.Id, 0), RegraDeDocumento(inscricao.Id, 1, GrupoQueOProcessoNaoTem))]);

        Recusas(resultado).Should().Equal(("regrasDeComprovacao[0].itens[1]" + Campo, GrupoInexistente));
    }

    [Fact(DisplayName = "A repetição do próprio grupo de regras aponta a posição do grupo no pedido")]
    public void DefinirDocumentosExigidos_GrupoDeRegrasQueRepeteSemAlcance_ApontaOGrupo()
    {
        (ProcessoSeletivo processo, FaseCronograma inscricao, _) = Processo();

        Result resultado = processo.DefinirDocumentosExigidos([RegraDeDocumento(inscricao.Id, 0), Grupo(1, Composicao, RegraDeDocumento(inscricao.Id, 0))]);

        Recusas(resultado).Should().Equal(("regrasDeComprovacao[1]" + Campo, ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior));
    }

    private static (ProcessoSeletivo Processo, FaseCronograma Habilitacao) ProcessoComRegrasNaHabilitacao(params string?[] repeticoes)
    {
        (ProcessoSeletivo processo, _, FaseCronograma habilitacao) = Processo();
        RegraDeComprovacao[] regras = [.. repeticoes.Select((repete, ordem) => RegraDeDocumento(habilitacao.Id, ordem, repete, PapelDoFormularioDeTeste.Habilitacao))];
        processo.DefinirDocumentosExigidos(regras).IsSuccess.Should().BeTrue();
        return (processo, habilitacao);
    }

    private static void RetirarOGrupo(ProcessoSeletivo processo) =>
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Habilitacao, [], []).IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "Na publicação, a repetição pelo grupo retirado do formulário depois mantém o código de recusa")]
    public void Publicacao_GrupoRetiradoDepois_MantemOCodigo()
    {
        (ProcessoSeletivo processo, _) = ProcessoComRegrasNaHabilitacao(Composicao);
        CausasDaPublicacao(processo.Declaracao()).Should().BeEmpty();

        RetirarOGrupo(processo);

        CausasDaPublicacao(processo.Declaracao())
            .Should().ContainSingle().Which.Error.Code.Should().Be(GrupoInexistente);
    }

    [Fact(DisplayName = "Na publicação, cada repetição de grupo retirado sai uma vez, na posição da exigência")]
    public void Publicacao_VariasRegras_AcumulaComACausaDeCadaUma()
    {
        (ProcessoSeletivo processo, _) = ProcessoComRegrasNaHabilitacao(Composicao, null, Composicao);

        RetirarOGrupo(processo);

        Recusas(CausasDaPublicacao(processo.Declaracao())).Should().Equal(
            ("documentosExigidos.regrasDeComprovacao[0]" + Campo, GrupoInexistente),
            ("documentosExigidos.regrasDeComprovacao[2]" + Campo, GrupoInexistente));
    }

    [Fact(DisplayName = "Na publicação, o ponteiro da repetição usa a posição da regra no documento enviado, e não a canônica")]
    public void Publicacao_DocumentoForaDaOrdemCanonica_ApontaAPosicaoEnviada()
    {
        (ProcessoSeletivo processo, _) = ProcessoComRegrasNaHabilitacao(Composicao, Composicao);
        RetirarOGrupo(processo);
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        OrigemNoDocumento origem = OrigemNoDocumento.DaLista(
            "documentosExigidos.regrasDeComprovacao", [("B", 0), ("A", 1)], static itens => itens.OrderBy(static nome => nome, StringComparer.Ordinal), []);

        IReadOnlyList<FieldError> causas = CausasDaPublicacao(configuracao);

        causas.Select(causa => PonteiroNoDocumento.Converter(causa.Field, origem)).Should().Equal(
            "/documentosExigidos/regrasDeComprovacao/1/grupoDoFormularioParaRepeticao",
            "/documentosExigidos/regrasDeComprovacao/0/grupoDoFormularioParaRepeticao");
    }

    [Fact(DisplayName = "A publicação e o painel de conformidade dão as mesmas causas da repetição por grupo")]
    public void RepeticaoPorGrupo_PublicacaoEPainel_DaoAsMesmasCausas()
    {
        (ProcessoSeletivo processo, _) = ProcessoComRegrasNaHabilitacao(Composicao, Composicao);
        RetirarOGrupo(processo);
        ConfiguracaoDeclarada configuracao = processo.Declaracao();

        List<(string? Campo, string Codigo)> daPublicacao = [.. CondicoesParaRegistrarConfiguracao.Causas(configuracao, CadastrosDeTeste.Para(processo))
            .Where(static causa => causa.Error.Code == GrupoInexistente).Select(static causa => (causa.Field, causa.Error.Code))];

        daPublicacao.Should().Equal(Recusas(CausasDaPublicacao(configuracao)));
        daPublicacao.Should().HaveCount(2);
        ChecklistDeConformidade.AvaliarConformidade(configuracao, CadastrosDeTeste.Para(processo))
            .Should().Contain(static item => item.Codigo == "exigencia_repete_por_grupo_do_formulario" && !item.Ok);
    }

    [Fact(DisplayName = "Sem repetição recusada, o painel marca o item como cumprido")]
    public void RepeticaoPorGrupo_SemRecusa_PainelCumprido()
    {
        (ProcessoSeletivo processo, _) = ProcessoComRegrasNaHabilitacao(Composicao);

        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Should().Contain(static item => item.Codigo == "exigencia_repete_por_grupo_do_formulario" && item.Ok);
    }

    private static RegraDeComprovacao ItemNaHabilitacao(Guid habilitacao, int ordem, string? repete) =>
        RegraDeDocumento(habilitacao, ordem, repete, PapelDoFormularioDeTeste.Habilitacao);

    [Fact(DisplayName = "Na publicação, o item de grupo que repete por grupo retirado aponta a posição da exigência")]
    public void Publicacao_ItemDeGrupo_ApontaOItemNaRaiz()
    {
        (ProcessoSeletivo processo, _, FaseCronograma habilitacao) = Processo();
        processo.DefinirDocumentosExigidos([Grupo(0, null, ItemNaHabilitacao(habilitacao.Id, 0, Composicao))]).IsSuccess.Should().BeTrue();

        RetirarOGrupo(processo);

        Recusas(CausasDaPublicacao(processo.Declaracao())).Should().Equal(
            ("documentosExigidos.regrasDeComprovacao[0].itens[0]" + Campo, GrupoInexistente));
    }

    [Fact(DisplayName = "Na publicação, as exigências que repetem saem na ordem do documento, sem trocar posições")]
    public void Publicacao_ItensERaizes_SaemNaOrdemDoDocumento()
    {
        (ProcessoSeletivo processo, _, FaseCronograma habilitacao) = Processo();
        processo.DefinirDocumentosExigidos(
        [
            Grupo(0, null, ItemNaHabilitacao(habilitacao.Id, 0, Composicao), ItemNaHabilitacao(habilitacao.Id, 1, null), ItemNaHabilitacao(habilitacao.Id, 2, Composicao)),
            ItemNaHabilitacao(habilitacao.Id, 1, Composicao),
        ]).IsSuccess.Should().BeTrue();

        RetirarOGrupo(processo);

        Recusas(CausasDaPublicacao(processo.Declaracao())).Should().Equal(
            ("documentosExigidos.regrasDeComprovacao[0].itens[0]" + Campo, GrupoInexistente),
            ("documentosExigidos.regrasDeComprovacao[0].itens[2]" + Campo, GrupoInexistente),
            ("documentosExigidos.regrasDeComprovacao[1]" + Campo, GrupoInexistente));
    }

    [Fact(DisplayName = "O ponteiro entregue ao cliente mantém a posição da raiz e do item")]
    public void PonteiroNoDocumento_ItemDeGrupo_MantemAPosicao()
    {
        PonteiroNoDocumento.Converter("regrasDeComprovacao[1].itens[2]" + Campo, OrigemNoDocumento.Identidade)
            .Should().Be("/documentosExigidos/regrasDeComprovacao/1/itens/2/grupoDoFormularioParaRepeticao");
    }

    private static IReadOnlyList<FieldError> CausasDaPublicacao(ConfiguracaoDeclarada configuracao) =>
        ConferenciaDaRepeticaoPorGrupo.Conferir(
            ConhecimentoDosDados.Da(configuracao, CatalogoDosDadosCitados.Vazio), RepeticaoDaExigencia.DaConfiguracao(configuracao));

    private static List<(string? Campo, string Codigo)> Recusas(IReadOnlyList<FieldError> erros) =>
        [.. erros.Select(static erro => (erro.Field, erro.Error.Code))];

    [Fact(DisplayName = "O grupo coletado no formulário que entrega a exigência, ou em formulário já alcançado, é aceito")]
    public void DefinirDocumentosExigidos_GrupoAlcancado_Aceita()
    {
        (ProcessoSeletivo processo, FaseCronograma inscricao, FaseCronograma habilitacao) = Processo();

        Result resultado = processo.DefinirDocumentosExigidos(
            [RegraDeDocumento(habilitacao.Id, 0, Composicao, PapelDoFormularioDeTeste.Habilitacao), RegraDeDocumento(inscricao.Id, 1)]);

        resultado.IsSuccess.Should().BeTrue();
        CausasDaPublicacao(processo.Declaracao()).Should().BeEmpty();
    }
}
