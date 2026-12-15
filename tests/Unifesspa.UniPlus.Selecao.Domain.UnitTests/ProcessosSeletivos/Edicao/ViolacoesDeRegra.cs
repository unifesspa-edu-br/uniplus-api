namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Para cada operação de escrita que tem regra de negócio, a chamada que a viola, o código
/// da recusa e a dimensão que a recusa não pode mexer. As operações sem regra declaram o motivo.
/// </summary>
internal sealed record ViolacaoDeRegra(
    Func<ProcessoSeletivo, Result> Chamar,
    string Codigo,
    Func<ProcessoSeletivo, object?[]> Dimensao,
    Action<ProcessoSeletivo>? Preparar = null)
{
    internal static readonly IReadOnlyDictionary<string, string> SemRegra = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [nameof(ProcessoSeletivo.DefinirConfiguracaoDivulgacao)] = "aceita qualquer divulgação, inclusive a ausente, que é o padrão minimizado",
        [nameof(ProcessoSeletivo.DefinirTaxaInscricao)] = "a fábrica da taxa valida a forma e a ausência é um estado declarável",
        [nameof(ProcessoSeletivo.DefinirCascataRemanejamento)] = "a fábrica da cascata valida a forma e a cobertura é conferida na publicação",
        [nameof(ProcessoSeletivo.DefinirLocalidade)] = "a atribuição é incondicional: a localidade já vem validada pela fábrica",
        [nameof(ProcessoSeletivo.DefinirIdentificadorLegivel)] = "o identificador é livre no rascunho; a imutabilidade depois da publicação é conferida na retificação",
    };

    internal static readonly IReadOnlyDictionary<string, ViolacaoDeRegra> PorOperacao = new Dictionary<string, ViolacaoDeRegra>(StringComparer.Ordinal)
    {
        [nameof(ProcessoSeletivo.DefinirOpcoesDoDado)] = new(
            p => p.DefinirOpcoesDoDado(
                "DADO_DE_TESTE", [new OpcaoNoDocumento(0, "B", "B")], null, 0,
                new DadoDoCatalogoParaOpcoes(OpcoesVemDoProcesso: true, AceitaVariosValores: true, [], "Nome do dado"), CatalogoDeLeiautesDoInep.Padrao),
            OpcoesDoDadoErrorCodes.QuantidadeMaximaInvalida,
            static p => [.. p.OpcoesDeclaradas, .. p.LimitesDeEscolhas]),
        [nameof(ProcessoSeletivo.DefinirEtapas)] = new(
            p => p.DefinirEtapas([EtapaSoEliminatoria()], new([])),
            "ProcessoSeletivo.NenhumaEtapaComponeNota",
            static p => [.. p.Etapas]),
        [nameof(ProcessoSeletivo.DefinirAtendimentoEspecializado)] = new(
            p => p.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar([], [], []).Value!),
            "ProcessoSeletivo.CondicaoAtendimentoReferenciadaPorExigenciaViva",
            static p => [p.AtendimentoEspecializado],
            Preparar: ExigenciaQueCitaACondicaoPcd),
        [nameof(ProcessoSeletivo.DefinirDistribuicaoVagas)] = new(
            p => p.DefinirDistribuicaoVagas([], DadosDeModalidadeDeTeste.DoCatalogo),
            "ProcessoSeletivo.DistribuicaoVagasVazia",
            static p => [.. p.DistribuicaoVagas]),
        [nameof(ProcessoSeletivo.DefinirOpcoesDeCurso)] = new(
            p => p.DefinirOpcoesDeCurso(new(3, false)),
            ProcessoSeletivoErrorCodes.OpcoesDeCursoInvalido,
            static p => [p.OpcoesDeCurso.Numero]),
        [nameof(ProcessoSeletivo.DefinirFada)] = new(
            p => p.DefinirFada(aplica: true, configuracao: null),
            ProcessoSeletivoErrorCodes.FadaAplicaSemConfiguracao,
            static p => [p.AplicaFada, p.Fada]),
        [nameof(ProcessoSeletivo.DefinirCriteriosDesempate)] = new(
            p => p.DefinirCriteriosDesempate([CriterioMaiorIdade(1), CriterioMaiorIdade(1)]),
            "ProcessoSeletivo.OrdemDesempateDuplicada",
            static p => [.. p.CriteriosDesempate]),
        [nameof(ProcessoSeletivo.DefinirClassificacao)] = new(
            p => p.DefinirClassificacao(ClassificacaoQueEliminaPorEtapaInexistente()),
            "ProcessoSeletivo.EtapaRefEliminacaoInexistente",
            static p => [p.Classificacao]),
        [nameof(ProcessoSeletivo.DefinirFormulario)] = new(
            p =>
            {
                FormularioProcesso formulario = p.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!;
                return p.DefinirFormulario(PapelDoFormularioDeTeste.Inscricao, Guid.CreateVersion7(), formulario.Titulo, [.. formulario.Paginas]);
            },
            "FormularioProcesso.FaseForaDoCronograma",
            static p => [.. p.Formularios.SelectMany(static f => (object?[])[f.Codigo, f.FaseId, f.Titulo, .. f.Paginas])]),
        [nameof(ProcessoSeletivo.DefinirTermosDoFormulario)] = new(
            p => p.DefinirTermosDoFormulario(PapelDoFormularioDeTeste.Habilitacao, []),
            FormularioProcessoErrorCodes.NaoEncontrado,
            static p => [.. p.TermosExigidos]),
        [nameof(ProcessoSeletivo.DefinirCronogramaFases)] = new(
            p => p.DefinirCronogramaFases([ProcessoConformeFactory.FaseConforme(), ProcessoConformeFactory.FaseConforme()], [], new([])),
            "ProcessoSeletivo.OrdemFaseDuplicada",
            static p => [.. p.CronogramaFases]),
        [nameof(ProcessoSeletivo.DefinirDocumentosExigidos)] = new(
            p => p.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(Exigencia(Guid.CreateVersion7()), 0).Value!]),
            "DocumentoExigido.FaseNaoPertenceAoProcesso",
            static p => [.. p.RegrasDeComprovacao]),
        [nameof(ProcessoSeletivo.DefinirDadosColetados)] = new(
            p => p.DefinirDadosColetados(PapelDoFormularioDeTeste.Habilitacao, []),
            FormularioProcessoErrorCodes.NaoEncontrado,
            static p => [.. p.Campos]),
        [nameof(ProcessoSeletivo.DefinirRegrasDerivacao)] = new(
            p => p.DefinirRegrasDerivacao([Derivado("D1"), Derivado("D1")]),
            "ConfiguracaoDerivacaoDado.CodigoDadoDuplicado",
            static p => [.. p.RegrasDerivacao]),
        [nameof(ProcessoSeletivo.DefinirReferenciaTemporalDados)] = new(
            p => p.DefinirReferenciaTemporalDados(ReferenciaTemporalDados.Criar(ReferenciaTipo.FimFase, null, Guid.CreateVersion7()).Value!),
            "ReferenciaTemporalDados.FaseNaoPertenceAoProcesso",
            static p => [p.ReferenciaTemporalDados]),
        [nameof(ProcessoSeletivo.DefinirAlgoritmoContagemPrazo)] = new(
            p => p.DefinirAlgoritmoContagemPrazo(null!),
            "ProcessoSeletivo.AlgoritmoContagemPrazoNaoDeclarado",
            static p => [p.AlgoritmoContagemPrazo]),
    };

    private static EtapaProcesso EtapaSoEliminatoria() => EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
        new IdentificacaoDaEtapa(Nome: "Entrevista", Carater: CaraterEtapa.Eliminatoria, TipoEtapa: TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "PROVA_OBJETIVA", "Prova Objetiva", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!, Ordem: 1, FaseCodigo: null),
        new DeclaracaoDaAvaliacaoDaEtapa(Peso: null, NotaMinima: 5m, NotaMaxima: 10m, PassoDoLancamento: null, FormaDeAvaliacao: FormaDeAvaliacao.Objetiva, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;

    private static CriterioDesempate CriterioMaiorIdade(int ordem) => CriterioDesempate.Criar(
        ordem,
        ReferenciaRegra.De(RegraDeDesempate.MaiorIdade.Codigo(), "v1", new string('f', 64)),
        new ParametrosDesempateMaiorIdade()).Value!;

    // A regra de eliminação cita uma etapa que o processo não tem.
    private static ConfiguracaoClassificacao ClassificacaoQueEliminaPorEtapaInexistente() => ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
    {
        RegraCalculo = ReferenciaRegra.De(RegraDeCalculoDaNota.MediaPonderada.Codigo(), "v1", new string('a', 64)),
        RegraArredondamento = ReferenciaRegra.De(RegraDeArredondamentoDaNota.Truncar.Codigo(), "v1", new string('b', 64)),
        CasasArredondamento = 2,
        RegraOrdemAlocacao = ReferenciaRegra.De(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), "v1", new string('c', 64)),
        RegrasEliminacao = [
            RegraEliminacao.Criar(
                ReferenciaRegra.De(RegraDeEliminacaoPorCalculo.NotaMinimaNaEtapa.Codigo(), "v1", new string('d', 64)),
                new ParametrosEliminacaoPorNotaMinimaNaEtapa(Guid.CreateVersion7(), 4m)).Value!,
        ],
        EscalaNotaFinal = 100m,
    }).Value!;

    private static ConfiguracaoDerivacaoDado Derivado(string codigo) =>
        ConfiguracaoDerivacaoDado.Criar(codigo, [RegraDerivacaoConfigurada.Criar(0, "AC", []).Value!]).Value!;

    private static DocumentoExigido Exigencia(Guid faseId, params CondicaoGatilho[] condicoes) => new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "LAUDO_MEDICO", "Laudo médico", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(faseId, null, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao)))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(condicoes.Length == 0 ? Aplicabilidade.Geral : Aplicabilidade.Condicional, condicoes))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, [DocumentoExigidoBaseLegal.Criar("Lei 12.711/2012, art. 3º", TipoAbrangencia.InternaEdital, StatusBaseLegal.Resolvido, null).Value!]))
            .ComRequisitos(new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, new PrazoDeEmissaoBuilder().SemPrazo().Construir(), new ValidadeDoDocumentoBuilder().NaoExige().Construir()))
            .ComDados(null)
            .Criar().Value!;

    // Uma exigência viva cita a condição de atendimento PCD: redefinir a oferta sem ela deixaria a condição sem como se satisfazer.
    private static void ExigenciaQueCitaACondicaoPcd(ProcessoSeletivo processo)
    {
        processo.DefinirAtendimentoEspecializado(
            AtendimentoEspecializado.Criar([CondicaoOfertada.Criar(Guid.CreateVersion7(), "PCD", "Pessoa com deficiência")], [], []).Value!).IsSuccess.Should().BeTrue();

        CondicaoGatilho condicao = CondicaoGatilho.Criar(0, "CONDICAO_ATENDIMENTO", Operador.Igual, JsonSerializer.SerializeToElement("PCD")).Value!;
        processo.DefinirDocumentosExigidos(
            [RegraDeComprovacao.CriarRegraDeDocumento(Exigencia(processo.CronogramaFases[0].Id, condicao), 0).Value!]).IsSuccess.Should().BeTrue();
    }
}
