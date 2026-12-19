namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ConferenciaDaConfiguracao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.HomologacaoDasInscricoes.CondicoesDeHomologacaoParaTestes;

/// <summary>
/// A completude exige a fase que homologa as inscrições na importação externa, e o painel
/// mostra, em cada item da homologação, o mesmo veredicto da conferência.
/// </summary>
public sealed class CausasQueImpedemCongelarTests
{
    private const string ItemDaFase = "cronograma_homologacao_das_inscricoes_exigida";
    private const string ItemDoCiclo = "cronograma_homologacao_das_inscricoes_com_ciclo_recursal";
    private const string ItemDoInep = "cronograma_homologacao_das_inscricoes_com_confirmacao_do_inep";

    private static readonly DateTimeOffset Abertura = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static FaseCronograma FaseDeColeta(RegraDeHomologacaoDasInscricoes? regra, IReadOnlyList<BancaRequerida>? bancas = null) => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "INSCRICAO", OrigemDataFase.NoEdital, agrupaEtapas: true, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, Abertura, Abertura.AddDays(30), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        regra is not null ? HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa() with { RegraDeHomologacao = regra } : new PublicacoesDaFase(
            [ProdutoDaFase.Criar(HomologacaoDasInscricoesDeTeste.ResultadoDaFase, PapelDaPublicacaoPrevista.Definitivo)],
            RegraRecurso: null,
            null,
            null),
        bancasRequeridas: bancas ?? (regra is null ? [] : [BancasDeTeste.DaHomologacaoDasInscricoesDaFase(), BancasDeTeste.DeRecursosDaFase()])).Value!;

    private static FaseCronograma FaseSemColeta() => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "RESULTADO_FINAL", OrigemDataFase.NaExecucao, agrupaEtapas: true, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([ProdutoDaFase.Criar(HomologacaoDasInscricoesDeTeste.ResultadoDaFase, PapelDaPublicacaoPrevista.Definitivo)], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    private static string[] Codigos(ProcessoSeletivo processo) =>
        [.. ConfiguracaoAptaACongelar.Conferir(processo.Id, processo.Declaracao(), CadastrosDeTeste.Para(processo)).Errors.Select(static causa => causa.Error.Code)];

    private static IReadOnlyList<FieldError> CausasDaCompletude(ProcessoSeletivo processo)
    {
        ContextoDaConferencia contexto = ContextoDaConferencia.De(processo.Declaracao(), CadastrosDeTeste.Para(processo));

        return [.. CausasQueImpedemCongelar.Assuntos.Single(static assunto => assunto.Nome == NomeDoAssunto.Completude).Causas(contexto)];
    }

    private static string[] VermelhosDaHomologacao(ProcessoSeletivo processo) =>
        [.. ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Where(static item => !item.Ok && (item.Codigo is ItemDaFase or ItemDoCiclo or ItemDoInep))
            .Select(static item => item.Codigo)];

    [Fact(DisplayName = "A falta da fase de coleta é recusada na inscrição própria")]
    public void Completude_SemColeta_Recusa()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: FaseSemColeta());

        string[] codigos = Codigos(processo);

        codigos.Should().Contain("ProcessoSeletivo.InscricaoPropriaSemFaseDeColeta");
    }

    [Fact(DisplayName = "As declarações das fases são recusadas antes da completude, e a completude antes da cobertura dos motivos")]
    public void Assuntos_DeclaracaoDepoisCompletudeDepoisCobertura()
    {
        CenarioDeCongelamentoPorAssunto cenario = CenarioDeCongelamentoPorAssunto.Para("Publicar");
        cenario.Quebrar(new HashSet<string> { NomeDoAssunto.MotivosDeDecisao, NomeDoAssunto.Completude, NomeDoAssunto.Declaracoes });

        string[] comCausa = [.. cenario.CausasPorAssunto().Where(static doAssunto => doAssunto.Causas.Count > 0).Select(static doAssunto => doAssunto.Assunto)];

        comCausa.Should().Equal(NomeDoAssunto.Declaracoes, NomeDoAssunto.Completude, NomeDoAssunto.MotivosDeDecisao);
    }

    [Fact(DisplayName = "Na inscrição própria sem homologação o painel e a completude aceitam a ausência")]
    public void Paridade_FaseQueHomologaAusente()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: FaseDeColeta(regra: null));

        VermelhosDaHomologacao(processo).Should().BeEmpty();
        CausasDaCompletude(processo).Should().BeEmpty();
        Codigos(processo).Should().BeEmpty();
    }

    [Fact(DisplayName = "Inscrição própria com nota do ENEM pode ser publicada sem homologação")]
    public void Publicabilidade_ComNotaDoEnemESemHomologacao_Aceita()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: FaseDeColeta(null));
        processo.DefinirClassificacao(ApoioDoDesempatePorAreaEnem.ClassificacaoEnem()).IsSuccess.Should().BeTrue();
        ConfiguracaoDistribuicaoVagas oferta = ApoioConformidadePublicabilidadeEstrutural.OfertaAmpla(40, ApoioConformidadePublicabilidadeEstrutural.GrupoTecnologica);
        processo.DefinirDistribuicaoVagas([oferta], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        EtapaProcesso etapa = (new ModeloDeEtapa("Nota do ENEM") { FaseCodigo = "INSCRICAO" }).DoEnem().Criar();
        etapa.DefinirBancas([BancaDaEtapa.Criar(ChaveLocal.Criar("importacao").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.ImportacaoDasNotasDoInep), BancasDeTeste.Regra())]);
        processo.DefinirEtapas([etapa], new([])).IsSuccess.Should().BeTrue();
        DeclararModalidadeDaBanca(processo);
        processo.DefinirOpcoesDoDado("EDICOES_DO_ENEM", [new(0, "2026", "2026")], null, 1, new(true, true, [], "Nome do dado"), CatalogoDeLeiautesDoInep.Padrao).IsSuccess.Should().BeTrue();
        processo.DefinirItens([ApoioDoEnemComCalculoLocal.CampoDaEdicaoDoEnem()]).IsSuccess.Should().BeTrue();

        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Where(static item => !item.Ok).Select(static item => item.Codigo).Should().BeEmpty();
        CausasQueImpedemCongelar.De(ContextoDaConferencia.De(processo.Declaracao(), CadastrosDeTeste.Para(processo))).Should().BeEmpty();
    }

    [Fact(DisplayName = "Na importação externa sem a janela de recurso, o painel pende o item do ciclo e a completude traz a causa do ciclo")]
    public void Paridade_CicloDaImportacaoExterna()
    {
        ProcessoSeletivo processo = ApoioConformidadePublicabilidadeEstrutural.ProcessoConforme();
        processo.RemoverFormulario(CodigoDoFormulario.Criar(ApoioConformidadePublicabilidadeEstrutural.FormularioDoRecurso).Value!, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio).IsSuccess.Should().BeTrue();
        FormularioDeTeste.TrocarCronograma(processo, [FaseSemCiclo()]).IsSuccess.Should().BeTrue();

        VermelhosDaHomologacao(processo).Should().Equal(ItemDoCiclo);
        CausasDaCompletude(processo).Select(static causa => (causa.Field, causa.Error.Code)).Should().Equal(
            ("fases[0].produtos", HomologacaoDasInscricoesErrorCodes.ResultadoPreliminarAusente),
            ("fases[0].regraRecurso", HomologacaoDasInscricoesErrorCodes.RegraDeRecursoAusente));
    }

    private static FaseCronograma FaseSemCiclo() => FaseCronograma.Criar(
        Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "RESULTADO_FINAL", OrigemDataFase.NaExecucao,
            agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa(
            [ProdutoDaFase.Criar(HomologacaoDasInscricoesDeTeste.ResultadoDaFase, PapelDaPublicacaoPrevista.Definitivo)]),
        [BancasDeTeste.DaHomologacaoDasInscricoesDaFase()]).Value!;

    [Fact(DisplayName = "Com a nota do ENEM, a confirmação do INEP é opcional")]
    public void Paridade_ConfirmacaoDoInep()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(
            fase: FaseDeColeta(RegraDeHomologacaoDasInscricoes.Declarar(HomologacaoDasInscricoesDeTeste.ResultadoDaFase, [])));
        processo.DefinirClassificacao(ApoioDoDesempatePorAreaEnem.ClassificacaoEnem()).IsSuccess.Should().BeTrue();
        ApoioDoDesempatePorAreaEnem.DeclararEtapaDeNotaDoEnem(processo);

        VermelhosDaHomologacao(processo).Should().BeEmpty();
        CausasDaCompletude(processo).Select(static causa => causa.Error.Code)
            .Should().Equal("ProcessoSeletivo.EtapaSemFaseDeclarada");
    }

    [Fact(DisplayName = "O processo com a fase que homologa as inscrições tem os três itens da homologação conformes e nenhuma causa de completude")]
    public void Paridade_ProcessoConforme()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();

        VermelhosDaHomologacao(processo).Should().BeEmpty();
        CausasDaCompletude(processo).Should().BeEmpty();
    }
    [Fact]
    public void De_BancaAmbiguaEHomologacaoSemBanca_AcumulaAsCausas()
    {
        ContextoDaConferencia contexto = CriarContextoComBancaAmbiguaEHomologacaoSemBanca();

        string[] codigos = [.. CausasQueImpedemCongelar.De(contexto).Select(static causa => causa.Error.Code)];
        codigos.Should().ContainInOrder(ProcessoSeletivoErrorCodes.HomologacaoDasInscricoesSemBanca, ProcessoSeletivoErrorCodes.BancaDaConsultaDoInepAmbigua);
    }

    private static ContextoDaConferencia CriarContextoComBancaAmbiguaEHomologacaoSemBanca()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        ContextoDaConferencia contexto = ContextoDaConferencia.De(processo.Declaracao(), CadastrosDeTeste.Para(processo));
        RegraDeHomologacaoDasInscricoes regra = RegraDeHomologacaoDasInscricoes.Declarar("RESULTADO", [Alternativa(ConfirmacaoDoInep(2026, "SEM_RESULTADO_INEP"))]);
        ModeloDeFase fase = new ModeloDeFase("HOMOLOGACAO", 1).Homologando(regra) with { Produtos = [ModeloDeFase.Definitivo("RESULTADO")] };
        ModeloDeFase ambigua = new("NOTA", 2) { Bancas = [BancaDeImportacao("primeira"), BancaDeImportacao("segunda")] };
        ConfiguracaoDeclarada configuracao = contexto.Configuracao.ComConferenciasDasBancas(
            new([.. ambigua.Bancas.Select(static banca => new ConferenciaDaBancaDeclarada(banca.Chave, null, []))]), null);
        return contexto with
        {
            Configuracao = configuracao,
            Cronograma = CenarioDeProcesso.Fases(fase, ambigua),
            Etapas = CenarioDeProcesso.Etapas(new ModeloDeEtapa("ENEM") { FaseCodigo = "NOTA", NotaDoEnem = true })
        };

    }

    [Theory]
    [InlineData(null)]
    [InlineData("primeira")]
    public void De_BancasSoNaEtapa_ConfereIndicacaoDoProduto(string? indicada)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        RegraDeHomologacaoDasInscricoes regra = RegraDeHomologacaoDasInscricoes.Declarar("RESULTADO", [Alternativa(ConfirmacaoDoInep(2026, "SEM_RESULTADO_INEP"))]);
        ModeloDeFase fase = new ModeloDeFase("HOMOLOGACAO", 2).Homologando(regra) with
        { AgrupaEtapas = true, Produtos = [ProdutoDaFase.Criar("RESULTADO", PapelDaPublicacaoPrevista.Definitivo, indicada)] };
        ModeloDeEtapa etapa = new("Prova") { FaseCodigo = "HOMOLOGACAO", Bancas = [BancaNaEtapa("primeira"), BancaNaEtapa("segunda")] };
        ConfiguracaoDeclarada configuracao = processo.Declaracao().ComPartesIncluidas([fase.Criar()], [etapa.Criar()])
            .ComConferenciasDasBancas(null, new([.. etapa.Bancas.Select(static banca => new ConferenciaDaBancaDeclarada(banca.Chave, null, []))]));
        ContextoDaConferencia contexto = ContextoDaConferencia.De(configuracao, CadastrosDeTeste.Para(processo));

        string[] codigos = [.. CausasQueImpedemCongelar.De(contexto).Select(static causa => causa.Error.Code)];
        codigos.Should().NotContain(ProcessoSeletivoErrorCodes.HomologacaoDasInscricoesSemBanca);
        codigos.Should().NotContain(ProcessoSeletivoErrorCodes.BancaDaConsultaDoInepAmbigua);
        if (indicada is null) codigos.Should().NotContain("publicacao_prevista.banca_fora_do_contexto");
        else codigos.Should().Contain("publicacao_prevista.banca_fora_do_contexto");
    }

    private static void DeclararModalidadeDaBanca(ProcessoSeletivo processo)
    {
        IdentidadeDaBanca identidade = processo.IdentidadesDasBancas.Single();
        identidade.ConciliarDeclaracao(new(identidade.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.CreateVersion7())], []));
    }

    private static BancaDaEtapa BancaNaEtapa(string chave) => BancaDaEtapa.Criar(ChaveLocal.Criar(chave).Value,
        TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.HomologacaoDasInscricoes), BancasDeTeste.Regra());

    private static BancaRequerida BancaDeImportacao(string chave) => BancaRequerida.Criar(ChaveLocal.Criar(chave).Value,
        TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.ImportacaoDasNotasDoInep), [], BancasDeTeste.Regra());

    private static BancaRequerida Banca(string chave) => BancaRequerida.Criar(ChaveLocal.Criar(chave).Value,
        TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.HomologacaoDasInscricoes), [], BancasDeTeste.Regra());

}
