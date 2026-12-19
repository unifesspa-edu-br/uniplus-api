namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaConformidadeDoCronograma;

/// <summary>
/// Cobertura do gate de publicação para as pendências do cronograma que só afloram no
/// congelamento (<c>ProcessoSeletivo.PendenciaDoCronograma</c>):
/// piso mínimo derivado da origem dos candidatos (CA-11), indistinguibilidade por tipo
/// (CA-12), vagas sem fase que produz resultado (CA-13), a direção lazy da
/// bicondicional fase×etapa (CA-14) e o divisor da média sob fórmula local (CA-15).
/// </summary>
public sealed class ConformidadeCronogramaTests
{
    private static void DefinirOfertaComPreenchimento(ProcessoSeletivo processo)
    {
        processo.DefinirDistribuicaoVagas([Distribuicao(40)], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        ProcessoConformeFactory.DefinirPreenchimento(processo);
    }

    private static Result<FaseCronograma> Fase(
        int ordem,
        string codigo,
        bool agrupaEtapas = false,
        bool produzResultado = false,
        bool coletaInscricao = false,
        bool coletaSolicitacaoIsencao = false) =>
        FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(origemId: Guid.CreateVersion7(), codigo: codigo, origemData: OrigemDataFase.NaExecucao, agrupaEtapas: agrupaEtapas, permitePedidoDeReenvio: false, coletaInscricao: coletaInscricao, coletaSolicitacaoIsencao: coletaSolicitacaoIsencao),
            new DecisoesDeCronogramaDaFase(Ordem: ordem, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: produzResultado ? [ProdutoDaFase.Criar(codigo, PapelDaPublicacaoPrevista.Definitivo)] : [], RegraRecurso: null),
            bancasRequeridas: []);


    [Fact(DisplayName = "CA-11: origem InscricaoPropria sem NENHUMA fase que colete inscrição reprova a publicação")]
    public void InscricaoPropria_SemFaseDeColeta_Reprova()
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("PS", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        processo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar([], [RecursoOfertado.Criar(Guid.CreateVersion7(), "LEDOR", "Ledor")], []).Value!);
        DefinirOfertaComPreenchimento(processo);
        processo.DefinirClassificacao(ClassificacaoImportada());
        processo.DefinirCronogramaFases(
            [Fase(1, "RESULTADO_FINAL", produzResultado: true).Value!], [], new([]));
        DeclararNaoCobra(processo);

        Result<VersaoConfiguracao> resultado = Publicar(processo);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.InscricaoPropriaSemFaseDeColeta");
    }

    public static IEnumerable<object[]> TiposDeProcessoDistintos =>
    [
        [TiposDeProcessoDeTeste.Sisu],
        [TiposDeProcessoDeTeste.IndigenaEQuilombola],
    ];

    [Theory(DisplayName = "CA-12: ImportacaoExterna publica sem inscrição/etapa/fórmula local — o veredicto NÃO muda com o tipo (indistinguibilidade)")]
    [MemberData(nameof(TiposDeProcessoDistintos))]
    public void ImportacaoExterna_MesmaConfiguracao_TiposDiferentes_MesmoVeredicto(TipoProcessoSnapshot tipo)
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("PS", tipo, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        processo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar([], [RecursoOfertado.Criar(Guid.CreateVersion7(), "LEDOR", "Ledor")], []).Value!);
        DefinirOfertaComPreenchimento(processo);
        processo.DefinirClassificacao(ClassificacaoImportada());
        FormularioDeTeste.TrocarCronograma(processo, [HomologacaoDasInscricoesDeTeste.FaseQueHomologaComRecurso(1, "RESULTADO_FINAL", formularioCodigo: ApoioConformidadePublicabilidadeEstrutural.FormularioDoRecurso)]);
        ApoioConformidadePublicabilidadeEstrutural.DeclararFormularioDoRecurso(processo, processo.CronogramaFases.Single());
        DeclararNaoCobra(processo);
        ContagemDePrazosDeTeste.DeclararConvencao(processo);

        Result<VersaoConfiguracao> resultado = Publicar(processo);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact(DisplayName = "CA-13: havendo vagas ofertadas e NENHUMA fase que produz resultado, a publicação é recusada")]
    public void ComVagas_SemFaseQueProduzResultado_Reprova()
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("PS", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        processo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar([], [RecursoOfertado.Criar(Guid.CreateVersion7(), "LEDOR", "Ledor")], []).Value!);
        DefinirOfertaComPreenchimento(processo);
        processo.DefinirClassificacao(ClassificacaoImportada());
        // Só a fase de matrícula — nenhuma produz resultado.
        processo.DefinirCronogramaFases([Fase(1, "MATRICULA").Value!], [], new([]));
        DeclararNaoCobra(processo);

        Result<VersaoConfiguracao> resultado = Publicar(processo);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.VagasSemFaseQueProduzResultado");
    }

    [Fact(DisplayName = "Etapa pontuada sem fase declarada reprova a publicação, citando a etapa")]
    public void Etapa_SemFaseDeclarada_Reprova()
    {
        Result<VersaoConfiguracao> resultado = Publicar(ProcessoComEtapaPontuadaSemFaseDeclarada());

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.EtapaSemFaseDeclarada");
        resultado.Error!.Message.Should().Contain("'Prova'");
    }

    private static ProcessoSeletivo ProcessoComEtapaPontuadaSemFaseDeclarada()
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("PS", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        processo.DefinirCronogramaFases([Fase(1, "RESULTADO_FINAL", produzResultado: true).Value!], [], new([]));
        processo.DefinirEtapas(
            [ApoioDaPublicacaoDoProcessoSeletivo.EtapaDaProvaObjetiva("Prova", CaraterEtapa.Classificatoria, 1m)], new([]));
        processo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar([], [RecursoOfertado.Criar(Guid.CreateVersion7(), "LEDOR", "Ledor")], []).Value!);
        DefinirOfertaComPreenchimento(processo);
        processo.DefinirClassificacao(ClassificacaoMediaPonderada());
        DeclararNaoCobra(processo);

        return processo;
    }

    [Fact(DisplayName = "CA-15 (regressão): processo SEM etapa, com CLASSIFICACAO_IMPORTADA, publica — hoje um processo sem etapa não publicava (o teste falha sem o fix)")]
    public void SemEtapa_ClassificacaoImportada_Publica()
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("PS SiSU", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        processo.DefinirEtapas([], new([])).IsSuccess.Should().BeTrue(
            "Story #851 §3.5: lista vazia é estado válido — um processo sem prova (SiSU) não tem etapa");
        processo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar([], [RecursoOfertado.Criar(Guid.CreateVersion7(), "LEDOR", "Ledor")], []).Value!);
        DefinirOfertaComPreenchimento(processo);
        processo.DefinirClassificacao(ClassificacaoImportada());
        FormularioDeTeste.TrocarCronograma(processo, [HomologacaoDasInscricoesDeTeste.FaseQueHomologaComRecurso(1, "RESULTADO_FINAL", formularioCodigo: ApoioConformidadePublicabilidadeEstrutural.FormularioDoRecurso)]);
        ApoioConformidadePublicabilidadeEstrutural.DeclararFormularioDoRecurso(processo, processo.CronogramaFases.Single());
        DeclararNaoCobra(processo);
        ContagemDePrazosDeTeste.DeclararConvencao(processo);

        Result<VersaoConfiguracao> resultado = Publicar(processo);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact(DisplayName = "CA-15: sob FORMULA_MEDIA_PONDERADA, divisor ZERO reprova a publicação (etapas só eliminatórias, sem peso)")]
    public void FormulaLocal_DivisorZero_Reprova()
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("PS", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        // Etapa eliminatória pura não compõe a nota (compor exige classificatória ou ambas, com peso):
        // o domínio recusa a lista já em DefinirEtapas, antes de a publicação chegar ao divisor zero.
        Result definirEtapas = processo.DefinirEtapas(
            [ApoioDaPublicacaoDoProcessoSeletivo.EtapaDaProvaObjetiva("Entrevista", CaraterEtapa.Eliminatoria, null, notaMinima: 5m)], new([]));
        definirEtapas.IsFailure.Should().BeTrue(
            "pré-condição: DefinirEtapas já recusa uma lista sem NENHUMA etapa que componha a nota — " +
            "prova que o guard estrutural do domínio intercepta o divisor zero antes mesmo do gate de publicação");
        definirEtapas.Error!.Code.Should().Be("ProcessoSeletivo.NenhumaEtapaComponeNota");
    }

    private static ConfiguracaoClassificacao ClassificacaoImportada() =>
        ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = Regra(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), 'b'),
            RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), 'c'),
        }).Value!;

    private static ConfiguracaoClassificacao ClassificacaoMediaPonderada() =>
        ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = Regra(RegraDeCalculoDaNota.MediaPonderada.Codigo(), 'b'),
            RegraArredondamento = Regra(RegraDeArredondamentoDaNota.Truncar.Codigo(), 'd'),
            CasasArredondamento = 2,
            RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), 'c'),
            EscalaNotaFinal = 100m,
        }).Value!;
}
