namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Reflection;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Desempate;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioConformidadePublicabilidadeEstrutural;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDasCotasFederaisNaConformidade;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosDocumentosExigidosDoProcessoSeletivo;

public sealed class ConformidadePublicabilidadeEstruturalCascataEReferenciaTemporalTests
{
    // ══════════════════════════════════════════════════════════════════════════════════════
    // PendenciaPreCanonicalizacao — doze razões
    // ══════════════════════════════════════════════════════════════════════════════════════

    [Fact(DisplayName = "Pré-canonicalização: exigência CONDICIONAL vazia que determina resultado — item vermelho e Publicar recusa com CondicionalVaziaDeterminaResultado")]
    public void PreCanon_CondicionalVaziaDeterminaResultado()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        ExigirDocumentos(processo, DocumentoCondicional(FaseDoResultado(processo), "CERTIDAO_RESERVISTA", "Certidão de reservista", "MILITAR"));

        AfirmarPendenciaUnicaERecusa(processo, "exigencia_condicional_vazia_determina_resultado", "DocumentoExigido.CondicionalVaziaDeterminaResultado");
    }

    [Fact(DisplayName = "Pré-canonicalização: o formulário passou para outra fase que a da exigência — o item da exigência fica vermelho e a pendência recusa com ExigenciaEmFormularioDeOutraFase")]
    public void PreCanon_FormularioPassouParaOutraFaseQueADaExigencia()
    {
        ProcessoSeletivo processo = ProcessoConformeComDuasFasesDeIsencao();
        Guid faseDaExigencia = processo.CronogramaFases.Single(static f => f.Ordem == 1).Id;
        DefinirFormularioDeIsencaoNaFase(processo, faseDaExigencia);
        ExigirDocumentos(processo, DocumentoGeral(faseDaExigencia, obrigatorio: false, consequencia: null, papel: PapelDoFormularioDeTeste.IsencaoTaxa));

        DefinirFormularioDeIsencaoNaFase(processo, processo.CronogramaFases.Single(static f => f.Ordem == 2).Id);

        Item(processo, "exigencia_no_formulario_da_sua_fase").Ok.Should().BeFalse();
        PendenciasDasExigencias.PendenciasDoFormularioDasExigencias(processo.Declaracao()).Should().ContainSingle().Subject.Error.Code
            .Should().Be(FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioDeOutraFase);
    }

    private static ProcessoSeletivo ProcessoConformeComDuasFasesDeIsencao()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        Guid origem = processo.CronogramaFases.Single().TipoFaseOrigemId;
        processo.DefinirCronogramaFases(
            [FaseBase(coletaSolicitacaoIsencao: true, tipoFaseOrigemId: origem), FaseQueResponde(2, "SOLICITACAO_ISENCAO_COMPLEMENTAR", inscricao: false, isencao: true)], [], new([]))
            .IsSuccess.Should().BeTrue();
        return processo;
    }

    private static void DefinirFormularioDeIsencaoNaFase(ProcessoSeletivo processo, Guid faseId)
    {
        Result definido = processo.DefinirFormulario(FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.IsencaoTaxa, faseId), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.IsencaoTaxa), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio);
        definido.IsSuccess.Should().BeTrue(definido.Error?.Message);
    }

    [Fact(DisplayName = "Pré-canonicalização: exigência não pode retirar acréscimo que não é oferecido")]
    public void PreCanon_ExigenciaAcrescimoNaoOferecido()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        ExigirDocumentos(processo, DocumentoGeral(FaseDoResultado(processo), obrigatorio: true, "RETIRA_O_ACRESCIMO", [BaseLegalResolvida()]));
        // Sem DefinirFada — nenhum acréscimo oferecido para retirar.

        AfirmarPendenciaUnicaERecusa(processo, "exigencia_acrescimo_nao_oferecido", "ConsequenciasDoDescumprimento.AcrescimoNaoOferecido");
    }

    [Fact]
    public void PreCanon_ExigenciaQueAlcancaTodasAsModalidades_RecusaNoPainelENaPublicacao()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        ExigirDocumentos(processo, DocumentoGeral(FaseDoResultado(processo), obrigatorio: true, "RETIRA_A_MODALIDADE", [BaseLegalResolvida()]));
        AfirmarPendenciaUnicaERecusa(processo, "exigencia_sem_modalidade_em_questao", "ConsequenciasDoDescumprimento.SemModalidadeEmQuestao");
    }

    [Fact]
    public void PreCanon_GrupoQueAlcancaTodasAsModalidades_RecusaNoPainelENaPublicacao()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        ExigirGrupoDeQuantidadeMinimaComDocumento(processo, "RETIRA_A_MODALIDADE");
        AfirmarPendenciaUnicaERecusa(processo, "grupo_sem_modalidade_em_questao", "ConsequenciasDoDescumprimento.SemModalidadeEmQuestao");
    }

    [Fact(DisplayName = "Pré-canonicalização: consequência da exigência deve ser coerente com a ação da vaga")]
    public void PreCanon_ExigenciaConsequenciaIncoerenteComAcaoDaVaga()
    {
        ProcessoSeletivo processo = ProcessoConforme([DistribuicaoAmpla(10, acaoQuandoIndeferido: "RETIRA_A_MODALIDADE")]);
        ExigirDocumentos(processo, DocumentoGeral(FaseDoResultado(processo), obrigatorio: true, "ELIMINA_DO_PROCESSO", [BaseLegalResolvida()]));

        AfirmarPendenciaUnicaERecusa(processo, "exigencia_consequencia_incoerente_com_acao_da_vaga", "DocumentoExigido.ConsequenciaIncoerenteComAcaoDaVaga");
    }

    [Fact(DisplayName = "Pré-canonicalização: grupo não pode retirar acréscimo que não é oferecido")]
    public void PreCanon_GrupoAcrescimoNaoOferecido()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        ExigirGrupoDeQuantidadeMinimaComDocumento(processo, "RETIRA_O_ACRESCIMO");

        AfirmarPendenciaUnicaERecusa(processo, "grupo_acrescimo_nao_oferecido", "ConsequenciasDoDescumprimento.AcrescimoNaoOferecido");
    }

    [Fact(DisplayName = "A recusa de acréscimo não oferecido explica o grupo sem expor seu identificador")]
    public void PreCanon_GrupoSemVantagem_MensagemExplicaRecusa()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        ExigirGrupoDeQuantidadeMinimaComDocumento(processo, "RETIRA_O_ACRESCIMO");

        Result<VersaoConfiguracao> resultado = Publicar(processo);

        resultado.Error!.Message.Should().Be("O grupo determina retirar o acréscimo, mas o Fator de Atenuação das Desigualdades de Acesso não é oferecido.");
    }

    [Fact(DisplayName = "Pré-canonicalização: consequência do grupo deve ser coerente com a ação da vaga")]
    public void PreCanon_GrupoConsequenciaIncoerenteComAcaoDaVaga()
    {
        ProcessoSeletivo processo = ProcessoConforme([DistribuicaoAmpla(10, acaoQuandoIndeferido: "RETIRA_A_MODALIDADE")]);
        ExigirGrupoDeQuantidadeMinimaComDocumento(processo, "ELIMINA_DO_PROCESSO");

        AfirmarPendenciaUnicaERecusa(processo, "grupo_consequencia_incoerente_com_acao_da_vaga", "RegraDeComprovacao.ConsequenciaIncoerenteComAcaoDaVaga");
    }

    [Fact(DisplayName = "Pré-canonicalização: gatilho por FAIXA_ETARIA sem referência temporal configurada — item vermelho e Publicar recusa com ReferenciaTemporalDadosAusente")]
    public void PreCanon_ReferenciaTemporalDadosAusente()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        ExigirDocumentos(processo, DocumentoCondicional(FaseDoResultado(processo), "DECLARACAO_MAIORIDADE", "Declaração de maioridade", "PESSOAL", GatilhoFaixaEtaria()));
        // Nenhuma ReferenciaTemporalDados configurada.

        AfirmarPendenciaUnicaERecusa(processo, "referencia_temporal_ausente_com_gatilho_etario", "ProcessoSeletivo.ReferenciaTemporalDadosAusente");
    }

    private static ConfiguracaoDistribuicaoVagas OfertaComCascataForaDoRegimeFederal()
    {
        ConfiguracaoDistribuicaoVagas oferta = ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada
            {
                VagasOfertadasBase = 10,
                PercentualDaReservaLegal = 1m,
                RegraDeDistribuicao = Regra(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), 'a'),
                Modalidades = [
                Modalidade("AC", NaturezaLegalModalidade.Ampla, null, 8),
                Modalidade("LB_PPI", NaturezaLegalModalidade.CotaReservada, RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento, 2),
            ]
            },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;
        return oferta;
    }

}
