namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>As coleções das entidades do módulo, expostas no contexto único para consultas, repositórios e testes.</summary>
public static class SelecaoDbSets
{
    extension(UniPlusDbContext contexto)
    {
        public DbSet<ProcessoSeletivo> ProcessosSeletivos => contexto.Set<ProcessoSeletivo>();

        public DbSet<EtapaProcesso> EtapasProcesso => contexto.Set<EtapaProcesso>();

        public DbSet<AtendimentoEspecializado> AtendimentosEspecializados => contexto.Set<AtendimentoEspecializado>();

        public DbSet<ConfiguracaoDistribuicaoVagas> ConfiguracoesDistribuicaoVagas => contexto.Set<ConfiguracaoDistribuicaoVagas>();

        public DbSet<ModalidadeSelecionada> ModalidadesSelecionadas => contexto.Set<ModalidadeSelecionada>();

        public DbSet<VagaOfertada> VagasOfertadas => contexto.Set<VagaOfertada>();

        public DbSet<ConfiguracaoDoFada> ConfiguracoesDoFada => contexto.Set<ConfiguracaoDoFada>();

        public DbSet<CriterioDesempate> CriteriosDesempate => contexto.Set<CriterioDesempate>();

        public DbSet<ConfiguracaoCascataRemanejamento> ConfiguracoesCascataRemanejamento => contexto.Set<ConfiguracaoCascataRemanejamento>();

        public DbSet<PreenchimentoDasVagas> PreenchimentosDasVagas => contexto.Set<PreenchimentoDasVagas>();

        public DbSet<PosicaoDaOrdemDeOcupacao> PosicoesDaOrdemDeOcupacao => contexto.Set<PosicaoDaOrdemDeOcupacao>();

        public DbSet<LinhaDeRemanejamento> LinhasDeRemanejamento => contexto.Set<LinhaDeRemanejamento>();

        public DbSet<DestinoDaVagaRemanejada> DestinosDaVagaRemanejada => contexto.Set<DestinoDaVagaRemanejada>();

        public DbSet<DestinoRemanejamento> DestinosRemanejamento => contexto.Set<DestinoRemanejamento>();

        public DbSet<ConfiguracaoClassificacao> ConfiguracoesClassificacao => contexto.Set<ConfiguracaoClassificacao>();

        public DbSet<RegraEliminacao> RegrasEliminacao => contexto.Set<RegraEliminacao>();

        public DbSet<GrupoPesoAreaEnemCongelado> GruposPesoAreaEnemCongelados => contexto.Set<GrupoPesoAreaEnemCongelado>();

        public DbSet<AreaPesoAreaEnemCongelada> AreasPesoAreaEnemCongeladas => contexto.Set<AreaPesoAreaEnemCongelada>();

        public DbSet<FaseCronograma> FasesCronograma => contexto.Set<FaseCronograma>();

        public DbSet<RegraRecursoFase> RegrasRecursoFase => contexto.Set<RegraRecursoFase>();

        public DbSet<BancaRequerida> BancasRequeridas => contexto.Set<BancaRequerida>();

        /// <summary>Regras tipadas e versionadas, seed-governadas e append-only: a única escrita é o seed da migration, e a leitura passa por <c>IRegraCatalogoReader</c>.</summary>
        public DbSet<RegraCatalogo> RolDeRegras => contexto.Set<RegraCatalogo>();

        public DbSet<MotivoDeDecisao> MotivosDeDecisao => contexto.Set<MotivoDeDecisao>();

        public DbSet<MotivoDeDecisaoDoProcesso> MotivosDeDecisaoDoProcesso => contexto.Set<MotivoDeDecisaoDoProcesso>();

        public DbSet<ObrigatoriedadeLegal> ObrigatoriedadesLegais => contexto.Set<ObrigatoriedadeLegal>();

        /// <summary>Append-only; a linha entra na mesma transação do save da regra, pelo <c>ObrigatoriedadeLegalHistoricoInterceptor</c>.</summary>
        public DbSet<ObrigatoriedadeLegalHistorico> ObrigatoriedadeLegalHistorico => contexto.Set<ObrigatoriedadeLegalHistorico>();

        public DbSet<DocumentoAPublicar> DocumentosAPublicar => contexto.Set<DocumentoAPublicar>();

        public DbSet<AtoDoProcesso> AtosDoProcesso => contexto.Set<AtoDoProcesso>();

        public DbSet<PrazoDeRecurso> PrazosDeRecurso => contexto.Set<PrazoDeRecurso>();

        public DbSet<DefinicaoDaFormaDeEncaminhamento> FormasDeEncaminhamento => contexto.Set<DefinicaoDaFormaDeEncaminhamento>();

        public DbSet<CadastroDaBanca> CadastrosDasBancas => contexto.Set<CadastroDaBanca>();

        public DbSet<PeriodoDeTrabalhoDaBanca> PeriodosDeTrabalhoDasBancas => contexto.Set<PeriodoDeTrabalhoDaBanca>();

        /// <summary>Só inclusão: vale a definição de maior número de cada análise.</summary>
        public DbSet<DefinicaoDosParametrosDaEntrevista> DefinicoesDosParametrosDaEntrevista => contexto.Set<DefinicaoDosParametrosDaEntrevista>();

        /// <summary>Só inclusão: as mudanças do cadastro das bancas, gravadas com ele.</summary>
        public DbSet<AlteracaoDaBanca> AlteracoesDasBancas => contexto.Set<AlteracaoDaBanca>();

        public DbSet<EscolhaDaListaDeConferencia> EscolhasDaListaDeConferencia => contexto.Set<EscolhaDaListaDeConferencia>();

        public DbSet<RecursoApresentado> RecursosApresentados => contexto.Set<RecursoApresentado>();

        public DbSet<DecisaoContestadaNoRecurso> DecisoesRecorridas => contexto.Set<DecisaoContestadaNoRecurso>();

        public DbSet<VersaoDoRecurso> VersoesDoRecurso => contexto.Set<VersaoDoRecurso>();

        public DbSet<JulgamentoDeRecurso> JulgamentosDeRecurso => contexto.Set<JulgamentoDeRecurso>();

        public DbSet<RecursoDoJulgamento> RecursosDoJulgamento => contexto.Set<RecursoDoJulgamento>();

        public DbSet<EncaminhamentoDoRecurso> EncaminhamentosDoRecurso => contexto.Set<EncaminhamentoDoRecurso>();

        public DbSet<PropostaDoJulgamento> PropostasDoJulgamento => contexto.Set<PropostaDoJulgamento>();

        public DbSet<VotoDoJulgamento> VotosDoJulgamento => contexto.Set<VotoDoJulgamento>();

        public DbSet<VotacaoDoJulgamento> VotacoesDoJulgamento => contexto.Set<VotacaoDoJulgamento>();

        public DbSet<AtribuicaoDoJulgamento> AtribuicoesDoJulgamento => contexto.Set<AtribuicaoDoJulgamento>();

        public DbSet<DevolucaoDaProposta> DevolucoesDaProposta => contexto.Set<DevolucaoDaProposta>();

        public DbSet<DecisaoDeRecurso> DecisoesDeRecurso => contexto.Set<DecisaoDeRecurso>();

        public DbSet<DocumentoReenviadoNoRecurso> DocumentosReenviadosNoRecurso => contexto.Set<DocumentoReenviadoNoRecurso>();

        public DbSet<ReexameDeDocumento> ReexamesDeDocumento => contexto.Set<ReexameDeDocumento>();

        public DbSet<ApresentacaoDeDocumento> ApresentacoesDeDocumento => contexto.Set<ApresentacaoDeDocumento>();

        public DbSet<ArquivoAApagar> ArquivosAApagar => contexto.Set<ArquivoAApagar>();

        public DbSet<ConfirmacaoDoEmailDaBanca> ConfirmacoesDoEmailDaBanca => contexto.Set<ConfirmacaoDoEmailDaBanca>();

        public DbSet<ArquivoDaApresentacao> ArquivosDaApresentacao => contexto.Set<ArquivoDaApresentacao>();


        /// <summary>Persistida pelo <c>IProcessoSeletivoRepository</c> por fora da raiz do processo; referencia o ato que a criou por valor, sem chave estrangeira.</summary>
        public DbSet<VersaoConfiguracao> VersoesConfiguracao => contexto.Set<VersaoConfiguracao>();

        /// <summary>A existência da linha é a publicidade do certame.</summary>
        public DbSet<CertameDivulgado> CertamesDivulgados => contexto.Set<CertameDivulgado>();

        /// <summary>O processo antes da primeira publicação; a publicação o consome e a exclusão apaga a linha.</summary>
        public DbSet<RascunhoDeProcessoSeletivo> RascunhosDeProcessosSeletivos => contexto.Set<RascunhoDeProcessoSeletivo>();

        public DbSet<ConclusaoDeFaseRecord> ConclusoesDeFase => contexto.Set<ConclusaoDeFaseRecord>();

        public DbSet<PreenchimentoDoFormularioRecord> PreenchimentosDoFormulario => contexto.Set<PreenchimentoDoFormularioRecord>();

        public DbSet<CorrecaoPendenteRecord> CorrecoesPendentes => contexto.Set<CorrecaoPendenteRecord>();

        public DbSet<ApresentacaoDaCorrecaoPendente> ApresentacoesDaCorrecaoPendente => contexto.Set<ApresentacaoDaCorrecaoPendente>();

        public DbSet<InscricaoRecord> Inscricoes => contexto.Set<InscricaoRecord>();

        public DbSet<RespostaDaInscricaoRecord> RespostasDaInscricao => contexto.Set<RespostaDaInscricaoRecord>();

        public DbSet<EnderecoDaInscricaoRecord> EnderecosDaInscricao => contexto.Set<EnderecoDaInscricaoRecord>();

        public DbSet<OcorrenciaDeGrupoDaInscricaoRecord> OcorrenciasDeGrupoDaInscricao => contexto.Set<OcorrenciaDeGrupoDaInscricaoRecord>();

        public DbSet<AceiteDaInscricaoRecord> AceitesDaInscricao => contexto.Set<AceiteDaInscricaoRecord>();

        public DbSet<ComprovanteInscricao> ComprovantesInscricao => contexto.Set<ComprovanteInscricao>();

        public DbSet<LoteDeNotasDoEnem> LotesDeNotasDoEnem => contexto.Set<LoteDeNotasDoEnem>();

        public DbSet<InscritoDoLoteDeNotas> InscritosDoLoteDeNotas => contexto.Set<InscritoDoLoteDeNotas>();

        public DbSet<LancamentoDeNota> LancamentosDeNota => contexto.Set<LancamentoDeNota>();

        public DbSet<AvaliacaoDaEtapa> AvaliacoesDaEtapa => contexto.Set<AvaliacaoDaEtapa>();

        public DbSet<OcorrenciaDoLoteDeNotas> OcorrenciasDoLoteDeNotas => contexto.Set<OcorrenciaDoLoteDeNotas>();

        public DbSet<LinhaDoConflitoDoRetorno> LinhasDoConflitoDoRetorno => contexto.Set<LinhaDoConflitoDoRetorno>();

        public DbSet<NotaDaLinhaDoConflito> NotasDaLinhaDoConflito => contexto.Set<NotaDaLinhaDoConflito>();

        public DbSet<AvaliacaoDoConflito> AvaliacoesDoConflito => contexto.Set<AvaliacaoDoConflito>();

        public DbSet<DecisaoDoConflitoDoInep> DecisoesDoConflitoDoInep => contexto.Set<DecisaoDoConflitoDoInep>();

        public DbSet<DecisaoDaHomologacaoDaInscricao> DecisoesDaHomologacao => contexto.Set<DecisaoDaHomologacaoDaInscricao>();

        public DbSet<ConfirmacaoDaImportacaoDasNotas> ConfirmacoesDaImportacaoDasNotas => contexto.Set<ConfirmacaoDaImportacaoDasNotas>();

        public DbSet<CalculoDaClassificacao> CalculosDaClassificacao => contexto.Set<CalculoDaClassificacao>();

        public DbSet<OfertaDoCalculo> OfertasDoCalculo => contexto.Set<OfertaDoCalculo>();

        public DbSet<VagasDaOfertaNoCalculo> VagasDasOfertasNoCalculo => contexto.Set<VagasDaOfertaNoCalculo>();

        public DbSet<ParticipacaoNoCalculo> ParticipacoesNoCalculo => contexto.Set<ParticipacaoNoCalculo>();

        public DbSet<EdicaoComparadaNaNota> EdicoesComparadasNaNota => contexto.Set<EdicaoComparadaNaNota>();

        public DbSet<EliminacaoNaEdicaoComparada> EliminacoesNasEdicoesComparadas => contexto.Set<EliminacaoNaEdicaoComparada>();

        public DbSet<ClassificadoNaVaga> ClassificadosNasVagas => contexto.Set<ClassificadoNaVaga>();

        public DbSet<ColocacaoNaListaDoCalculo> ColocacoesNaListaDoCalculo => contexto.Set<ColocacaoNaListaDoCalculo>();

        public DbSet<InscricaoNoCalculo> InscricoesNoCalculo => contexto.Set<InscricaoNoCalculo>();

        public DbSet<EncaminhamentoDaConvocacao> EncaminhamentosDaConvocacao => contexto.Set<EncaminhamentoDaConvocacao>();

        public DbSet<AvaliacaoDaConvocacao> AvaliacoesDaConvocacao => contexto.Set<AvaliacaoDaConvocacao>();

        public DbSet<AtribuicaoDaAvaliacao> AtribuicoesDaAvaliacao => contexto.Set<AtribuicaoDaAvaliacao>();

        public DbSet<ParecerDaBanca> PareceresDaBanca => contexto.Set<ParecerDaBanca>();

        public DbSet<ItemDoParecer> ItensDoParecer => contexto.Set<ItemDoParecer>();

        public DbSet<DevolucaoDaAvaliacao> DevolucoesDaAvaliacao => contexto.Set<DevolucaoDaAvaliacao>();

        public DbSet<ConclusaoDaPreAnalise> ConclusoesDaPreAnalise => contexto.Set<ConclusaoDaPreAnalise>();
        public DbSet<DocumentoDaPreAnalise> DocumentosDaPreAnalise => contexto.Set<DocumentoDaPreAnalise>();

        public DbSet<ReaberturaDaPreAnalise> ReaberturasDaPreAnalise => contexto.Set<ReaberturaDaPreAnalise>();

        public DbSet<ReenvioDaDecisaoSobreNota> ReenviosDaDecisaoSobreNota => contexto.Set<ReenvioDaDecisaoSobreNota>();

        public DbSet<PublicacaoDoCalculo> PublicacoesDoCalculo => contexto.Set<PublicacaoDoCalculo>();
        public DbSet<ResultadoDaAvaliacao> ResultadosDasAvaliacoes => contexto.Set<ResultadoDaAvaliacao>();

        public DbSet<ParecerDaClassificacao> PareceresDaClassificacao => contexto.Set<ParecerDaClassificacao>();

        public DbSet<ItemDescumpridoDoParecer> ItensDescumpridosDosPareceres => contexto.Set<ItemDescumpridoDoParecer>();

        public DbSet<ErroApontadoNoCalculo> ErrosApontadosNoCalculo => contexto.Set<ErroApontadoNoCalculo>();

        public DbSet<VotoDaAvaliacao> VotosDaAvaliacao => contexto.Set<VotoDaAvaliacao>();
        public DbSet<VotacaoDaAvaliacao> VotacoesDaAvaliacao => contexto.Set<VotacaoDaAvaliacao>();

        public DbSet<SessaoAgendada> SessoesDaBanca => contexto.Set<SessaoAgendada>();

        public DbSet<AlteracaoDaSessao> AlteracoesDaSessao => contexto.Set<AlteracaoDaSessao>();

        public DbSet<ParticipanteDaSessao> ParticipantesDaSessao => contexto.Set<ParticipanteDaSessao>();

        public DbSet<DocumentoDoResultado> DocumentosDoResultado => contexto.Set<DocumentoDoResultado>();

        public DbSet<ArquivoDoResultado> ArquivosDoResultado => contexto.Set<ArquivoDoResultado>();
        public DbSet<AssinanteDoResultado> AssinantesDoResultado => contexto.Set<AssinanteDoResultado>();

        public DbSet<PrazoDaManifestacaoDeInteresse> PrazosDaManifestacaoDeInteresse => contexto.Set<PrazoDaManifestacaoDeInteresse>();

        public DbSet<ManifestacaoDeInteresseRecebida> ManifestacoesDeInteresse => contexto.Set<ManifestacaoDeInteresseRecebida>();

        public DbSet<PresencaNaSessao> PresencasNaSessao => contexto.Set<PresencaNaSessao>();

        public DbSet<GeracaoDeEnvioAoInep> GeracoesDeEnvioAoInep => contexto.Set<GeracaoDeEnvioAoInep>();
        public DbSet<RecebimentoDeParteDoEnvio> RecebimentosDePartesDoEnvio => contexto.Set<RecebimentoDeParteDoEnvio>();

        public DbSet<InscricaoNaParteDoEnvio> InscricoesNasPartesDoEnvio => contexto.Set<InscricaoNaParteDoEnvio>();
    }
}
