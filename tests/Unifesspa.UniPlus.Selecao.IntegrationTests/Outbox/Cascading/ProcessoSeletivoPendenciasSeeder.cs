namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using AwesomeAssertions;

using Domain.Entities;
using Domain.Enums;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoProcessoConformeSemeado;

/// <summary>
/// Variantes de <see cref="ProcessoSeletivoPublicavelSeeder"/> — cada método isola UM defeito
/// estrutural específico, para provar via HTTP que
/// <c>Extensions["pendencias"]</c> aparece em toda recusa 422 com checklist vermelho, não só
/// quando o erro é <c>ProcessoSeletivo.ConformidadeInsuficiente</c>.
/// </summary>
internal static class ProcessoSeletivoPendenciasSeeder
{
    /// <summary>
    /// Igual a <see cref="ProcessoSeletivoPublicavelSeeder.SemearAsync"/>, exceto que a única
    /// fase do cronograma NÃO coleta inscrição — com <c>OrigemCandidatos.InscricaoPropria</c>,
    /// isso deixa vermelho só "Cronograma: inscrição própria tem fase que coleta inscrição" e
    /// <c>Publicar</c> recusa com <c>ProcessoSeletivo.InscricaoPropriaSemFaseDeColeta</c>.
    /// </summary>
    public static async Task<(ProcessoSeletivo Processo, DocumentoAPublicar Documento)> SemearComCronogramaNaoConformeAsync(
        UniPlusDbContext db, string nome)
    {
        ProcessoSeletivo processo = ProcessoBaseConforme(db, nome);

        DefinirCronogramaEEtapaDaFase(processo, [FaseDeResultadoFinal(db, coletaInscricao: false)]);

        return await PersistirComDocumentoConfirmadoAsync(db, processo);
    }

    /// <summary>
    /// Igual à base, exceto que a fase do cronograma está sem unidade responsável — vermelho só
    /// em "Cronograma: toda fase tem a unidade responsável definida"; <c>Publicar</c> recusa com
    /// <c>ProcessoSeletivo.FaseSemUnidadeResponsavel</c>.
    /// </summary>
    public static async Task<(ProcessoSeletivo Processo, DocumentoAPublicar Documento)> SemearComFaseSemUnidadeResponsavelAsync(
        UniPlusDbContext db, string nome)
    {
        ProcessoSeletivo processo = ProcessoBaseConforme(db, nome);

        FaseCronograma faseSemUnidade = FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(
                origemId: Guid.CreateVersion7(), codigo: "RESULTADO_FINAL", origemData: OrigemDataFase.NoEdital, agrupaEtapas: true, permitePedidoDeReenvio: false, coletaInscricao: true,
                coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(
                Ordem: 1, Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero),
                UnidadeResponsavel: null),
            PublicacoesDaHomologacao(db),
            bancasRequeridas: [BancasDeTeste.DaHomologacaoDasInscricoesDaFase(), BancasDeTeste.DeRecursosDaFase()]).Value!;
        DefinirCronogramaEEtapaDaFase(processo, [faseSemUnidade]);

        return await PersistirComDocumentoConfirmadoAsync(db, processo);
    }

    internal static async Task<(ProcessoSeletivo Processo, DocumentoAPublicar Documento)> SemearComPreenchimentoAusenteAsync(
        UniPlusDbContext db, string nome)
    {
        ConfiguracaoDistribuicaoVagas oferta = DistribuicaoAmplaPadrao(db);
        ProcessoSeletivo processo = ProcessoBaseConforme(db, nome, distribuicao: [oferta]);
        DefinirCronogramaEEtapaDaFase(processo, [FaseDeResultadoFinal(db, coletaInscricao: true)]);
        return await PersistirComDocumentoConfirmadoAsync(db, processo);
    }

    /// <summary>Declara o par federal e depois acrescenta uma oferta com modalidade não declarada.</summary>
    public static async Task<(ProcessoSeletivo Processo, DocumentoAPublicar Documento)> SemearComPreenchimentoNaoConformeAsync(
        UniPlusDbContext db, string nome)
    {
        ConfiguracaoDistribuicaoVagas federal = Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ProcessoSeletivoPublicacaoSeeder.OfertaFederalCompleta();
        ProcessoSeletivo processo = ProcessoBaseConforme(db, nome, distribuicao: [federal]);
        PreenchimentoFederalDeTeste.DeclararConformeDistribuicao(processo);
        Result alteracao = processo.DefinirDistribuicaoVagas([federal, DistribuicaoAdicional(db)], DadosDeModalidadeDeTeste.DoCatalogo);
        alteracao.IsSuccess.Should().BeTrue(alteracao.Error?.Message);
        DefinirCronogramaEEtapaDaFase(processo, [FaseDeResultadoFinal(db, coletaInscricao: true)]);
        return await PersistirComDocumentoConfirmadoAsync(db, processo);
    }

    /// <summary>
    /// Igual à base, mais uma exigência documental CONDICIONAL sem nenhuma condição de
    /// gatilho — vermelho em "Exigência documental: sem CONDICIONAL vazia que determina
    /// resultado"; <c>Publicar</c> recusa com
    /// <c>DocumentoExigido.CondicionalVaziaDeterminaResultado</c>.
    /// </summary>
    public static async Task<(ProcessoSeletivo Processo, DocumentoAPublicar Documento)> SemearComPreCanonicalizacaoNaoConformeAsync(
        UniPlusDbContext db, string nome)
    {
        ProcessoSeletivo processo = ProcessoBaseConforme(db, nome);
        DefinirCronogramaEEtapaDaFase(processo, [FaseDeResultadoFinal(db, coletaInscricao: true)]);

        ExigirCertidaoComCondicionalVazia(processo);

        return await PersistirComDocumentoConfirmadoAsync(db, processo);
    }

    /// <summary>
    /// O atendimento especializado fica pendente porque é cobrado quando há prova presencial
    /// e nenhum item de atendimento foi ofertado.
    /// </summary>
    /// <param name="documentoConfirmado">
    /// Quando <see langword="false"/>, o documento fica pendente (nunca confirmado): a
    /// publicação recusa por <c>ProcessoSeletivo.DocumentoNaoConfirmado</c> — um erro
    /// completamente alheio à conformidade estrutural — antes de alcançar o gate de
    /// conformidade. Usado para provar que <c>pendencias</c> aparece mesmo quando o 422 não
    /// tem nada a ver com o item vermelho (CA-06).
    /// </param>
    public static async Task<(ProcessoSeletivo Processo, DocumentoAPublicar Documento)> SemearComCadastroProprioNaoConformeAsync(
        UniPlusDbContext db, string nome, bool documentoConfirmado = true)
    {
        ProcessoSeletivo processo = ProcessoBaseConforme(db, nome, definirAtendimentoEspecializado: false);
        processo.DefinirProvaPresencial(true, [], 100).IsSuccess.Should().BeTrue();
        DefinirCronogramaEEtapaDaFase(processo, [FaseDeResultadoFinal(db, coletaInscricao: true)]);

        return documentoConfirmado
            ? await PersistirComDocumentoConfirmadoAsync(db, processo)
            : await PersistirComDocumentoPendenteAsync(db, processo);
    }

    internal static ConfiguracaoDistribuicaoVagas DistribuicaoAdicional(UniPlusDbContext db)
    {
        ModalidadeSelecionada ampla = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { RegraDeAplicabilidade = ModalidadeSeed.Itens.Single(item => item.Codigo == "AC").RegraDeAplicabilidade }, 8).Value!;
        ModalidadeSelecionada adicional = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC_PCD", NaturezaLegalModalidade.AcaoAfirmativa, ComposicaoVagasModalidade.RetiradaDeOutraModalidade) with { ComposicaoOrigemCodigo = "AC", RegraRemanejamento = RegraRemanejamentoModalidade.DestinoUnico, RemanejamentoDestino = "AC", RegraDeAplicabilidade = ModalidadeSeed.Itens.Single(item => item.Codigo == "AC_PCD").RegraDeAplicabilidade }, 2).Value!;
        Result<ConfiguracaoDistribuicaoVagas> resultado = ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 10, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = RegraDoCatalogo(db, RegraDeDistribuicaoDeVagas.Institucional.Codigo()), Modalidades = [ampla, adicional] },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Pedagogia });
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    private static void ExigirCertidaoComCondicionalVazia(ProcessoSeletivo processo)
    {
        DocumentoExigido exigencia = CertidaoComCondicionalVazia(processo.CronogramaFases.Single().Id);
        Result exigenciaResult = processo.DefinirDocumentosExigidosNosFormulariosMinimos(
            [RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!]);
        exigenciaResult.IsSuccess.Should().BeTrue(exigenciaResult.Error?.Message);
    }

    private static DocumentoExigido CertidaoComCondicionalVazia(Guid faseId)
    {
        DocumentoExigidoBaseLegal baseLegal = DocumentoExigidoBaseLegal.Criar(
            "Lei 12.711/2012, art. 3º", TipoAbrangencia.InternaEdital, StatusBaseLegal.Resolvido, null).Value!;
        return DocumentoExigido.Reidratar(
            Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("exigencia_certidao_reservista").Value!,
            Guid.CreateVersion7(),
            new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(TipoDocumentoSeed.Itens[0].Id, "CERTIDAO_RESERVISTA", "Certidão de reservista", "MILITAR", ProtecaoDoDocumentoDeTeste.Pessoal),
                new MomentoDaExigencia(faseId, null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)),
                new AplicabilidadeDaExigencia(Aplicabilidade.Condicional, []),
                new IndeferimentoDoDocumento(true, null, [baseLegal]),
                RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(true, null).Value!),
                null));
    }
}
