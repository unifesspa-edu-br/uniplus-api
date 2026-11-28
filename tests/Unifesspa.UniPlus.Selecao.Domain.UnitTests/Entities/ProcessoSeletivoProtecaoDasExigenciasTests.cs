namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A exigência que comprova um fato não pode usar tipo de documento menos protegido que o fato,
/// na classificação que o fato tem congelada no processo: o arquivo carrega o dado do fato.
/// </summary>
public sealed class ProcessoSeletivoProtecaoDasExigenciasTests
{
    private const string FatoSensivel = "TIPO_DEFICIENCIA";
    private const string FatoPessoal = "RENDA_PER_CAPITA";

    private static readonly FormatosPermitidos Qualquer = FormatosPermitidos.Criar(true, null).Value!;

    private static FaseCronograma Inscricao() => FaseCronograma.Criar(Unifesspa.UniPlus.Selecao.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "INSCRICAO", OrigemDataFase.NoEdital, agrupaEtapas: false, permiteComplementacao: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(
            1, Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [ProdutoDaFase.Criar("INSCRICAO", PapelDaPublicacaoPrevista.Definitivo)], EmiteParecerIndividual: false, RegraRecurso: null),
        bancasRequeridas: []).Value!;

    private static FatoColetado Fato(string codigo, int ordem, string classificacao) =>
        FatoColetadoDeTeste.Coletando(codigo, ordem).ComObrigatoriedade(Obrigatoriedade.Sempre).ComClassificacao(classificacao).Construir();

    private static DocumentoExigido Exigencia(
        Guid faseId, string tipo, ClassificacaoDeProtecao protecao, string[]? comprova = null, CondicaoGatilho[]? gatilho = null) =>
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), tipo, tipo, "SAUDE", ProtecaoDoDocumentoDeTeste.De(protecao)))
            .ComMomento(new MomentoDaExigencia(faseId, null, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao)))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(gatilho is { Length: > 0 } ? Aplicabilidade.Condicional : Aplicabilidade.Geral, gatilho ?? []))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, [], false))
            .ComRequisitos(new RequisitosDoDocumento(Qualquer, null, null, null, null))
            .ComFatos(comprova)
            .Criar().Value!;

    private static ProcessoSeletivo Processo(params Func<Guid, DocumentoExigido>[] exigencias)
    {
        FaseCronograma inscricao = Inscricao();
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: inscricao);
        processo.DefinirItens([Fato(FatoSensivel, 0, "SENSIVEL")]).IsSuccess.Should().BeTrue();
        processo.DefinirDocumentosExigidos(
            [.. exigencias.Select((e, i) => RegraDeComprovacao.CriarRegraDeDocumento(e(inscricao.Id), i).Value!)])
            .IsSuccess.Should().BeTrue();
        return processo;
    }

    /// <summary>O catálogo como a publicação o lê: a renda per capita é derivada, e nenhum formulário a coleta.</summary>
    private static readonly Dictionary<string, ClassificacaoDeProtecao> Catalogo = new(StringComparer.Ordinal)
    {
        [FatoSensivel] = ClassificacaoDeProtecao.Sensivel,
        [FatoPessoal] = ClassificacaoDeProtecao.Pessoal,
    };

    private static readonly ProtecaoVigenteDasExigencias ComCatalogo = new(Catalogo, new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>());

    private static DomainError? Pendencia(ProcessoSeletivo processo, ProtecaoVigenteDasExigencias? protecao = null) =>
        CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo, CadastrosDeTeste.Com(protecao: protecao, motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)));

    private static IEnumerable<string> VermelhosDoPainel(ProcessoSeletivo processo, ProtecaoVigenteDasExigencias? protecao) =>
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Com(protecao: protecao, motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)))
            .Where(i => !i.Ok).Select(i => i.Codigo);

    [Fact(DisplayName = "Exigência pessoal que comprova fato sensível é recusada, citando o tipo e o fato")]
    public void TipoPessoalComprovandoFatoSensivel_Recusa()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "ATESTADO_SIMPLES", ClassificacaoDeProtecao.Pessoal, [FatoSensivel]));

        DomainError? pendencia = Pendencia(processo);

        pendencia.Should().NotBeNull();
        pendencia!.Code.Should().Be(ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueFatoComprovado);
        pendencia.Message.Should().Contain("ATESTADO_SIMPLES").And.Contain(FatoSensivel);
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Should().Contain(i => !i.Ok && i.Codigo == "exigencia_menos_protegida_que_fato_comprovado");
    }

    [Fact(DisplayName = "Exigência tão protegida quanto o fato comprovado é aceita")]
    public void TipoSensivelComprovandoFatoSensivel_Aceita()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "LAUDO_MEDICO", ClassificacaoDeProtecao.Sensivel, [FatoSensivel]));

        Pendencia(processo).Should().BeNull();
    }

    [Fact(DisplayName = "Exigência que comprova vários fatos é conferida contra o mais protegido")]
    public void VariosFatos_OMaisProtegidoDecide()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "DECLARACAO_RENDA_E_SAUDE", ClassificacaoDeProtecao.Pessoal, [FatoPessoal, FatoSensivel]));

        Pendencia(processo, ComCatalogo)!.Message.Should().Contain(FatoSensivel).And.NotContain(FatoPessoal);
        VermelhosDoPainel(processo, ComCatalogo).Should().Contain("exigencia_menos_protegida_que_fato_comprovado");
    }

    [Fact(DisplayName = "O fato que só aciona a exigência pelo gatilho não entra na conferência")]
    public void FatoSoDoGatilho_NaoEntra()
    {
        CondicaoGatilho gatilho = CondicaoGatilho.Criar(0, FatoSensivel, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "COMPROVANTE_RESIDENCIA", ClassificacaoDeProtecao.Pessoal, gatilho: [gatilho]));

        Pendencia(processo).Should().BeNull();
    }

    [Fact(DisplayName = "Exigência sem fato comprovado vale pela classificação do tipo, que fica congelada")]
    public void SemFatoComprovado_AceitaECongelaOTipo()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "DOCUMENTO_IDENTIDADE", ClassificacaoDeProtecao.Identificador));

        Pendencia(processo).Should().BeNull();
        processo.DocumentosExigidos.Single().ClassificacaoProtecao.Should().Be(ClassificacaoDeProtecao.Identificador);
    }

    [Fact(DisplayName = "O derivado do catálogo sem proteção aprovada continua sendo derivado do catálogo: não é acusado como fora do processo")]
    public void DerivadoSemProtecaoAprovada_NaoEForaDoProcesso()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "LAUDO_MEDICO", ClassificacaoDeProtecao.Sensivel, ["RENDA_PER_CAPITA"]));
        ProtecaoVigenteDasExigencias comDerivadoPendente = new(Catalogo, new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string> { "RENDA_PER_CAPITA" }, new HashSet<Guid>());

        Pendencia(processo, comDerivadoPendente).Should().BeNull();
    }

    [Fact(DisplayName = "Fato comprovado que o processo não coleta e que não é derivado do catálogo é recusado")]
    public void FatoForaDoProcesso_Recusa()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "LAUDO_MEDICO", ClassificacaoDeProtecao.Sensivel, ["FATO_QUE_NAO_EXISTE"]));

        Pendencia(processo, ComCatalogo)!.Code.Should().Be(DocumentoExigido.FatoComprovadoForaDoProcesso);
        VermelhosDoPainel(processo, ComCatalogo).Should()
            .Contain("exigencia_fato_comprovado_fora_do_processo").And.NotContain("exigencia_menos_protegida_que_fato_comprovado");
    }

    [Theory]
    [InlineData(" RENDA ")]
    [InlineData("renda")]
    public void FatoComprovadoDiferenteDaReferencia_Recusa(string fato)
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "COMPROVANTE_RENDA", ClassificacaoDeProtecao.Pessoal, [fato]));

        Pendencia(processo, ComCatalogo)!.Code.Should().Be(DocumentoExigido.FatoComprovadoForaDoProcesso);
    }

    [Fact(DisplayName = "Fato derivado congelado na publicação, que nenhum formulário coleta, pode ser comprovado")]
    public void FatoDerivadoDoCatalogo_Aceita()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "COMPROVANTE_RENDA", ClassificacaoDeProtecao.Pessoal, [FatoPessoal]));

        Pendencia(processo, ComCatalogo).Should().BeNull();
    }

    [Fact(DisplayName = "Fatos comprovados repetidos ou em branco são recusados na forma da exigência")]
    public void FatosComprovadosInvalidos_RecusaNaForma()
    {
        Result<DocumentoExigido> repetido = new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "LAUDO_MEDICO", "Laudo", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(Guid.CreateVersion7(), null, FormularioDeTeste.FormularioDaInscricao))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, [], false))
            .ComRequisitos(new RequisitosDoDocumento(Qualquer, null, null, null, null))
            .ComFatos([FatoSensivel, FatoSensivel])
            .Criar();

        repetido.IsFailure.Should().BeTrue();
        repetido.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(DocumentoExigido.FatosComprovadosInvalidos);
    }

    [Fact]
    public void ValidarFormaBasica_TamanhoDoFatoComprovado_RespeitaLimiteDoCatalogo()
    {
        DocumentoExigido.ValidarFormaBasica(Aplicabilidade.Geral, null, 0, [new string('A', 50)], true, false).Should().BeEmpty();
        FieldError erro = DocumentoExigido.ValidarFormaBasica(Aplicabilidade.Geral, null, 0, [new string('A', 51)], true, false)
            .Should().ContainSingle().Subject;

        erro.Field.Should().Be("fatosComprovados");
        erro.Error.Code.Should().Be(DocumentoExigido.FatosComprovadosInvalidos);
        erro.Error.Message.Should().Contain("50 caracteres");
    }

    [Fact(DisplayName = "A proteção efetiva da exigência, vinda do contexto, é a que a conferência usa, e AplicarProtecaoVigente a congela")]
    public void ProtecaoEfetiva_ConferenciaEAplicacao()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "LAUDO_MEDICO", ClassificacaoDeProtecao.Sensivel, [FatoSensivel]));
        Guid exigenciaId = processo.DocumentosExigidos.Single().Id;
        Pendencia(processo).Should().BeNull();
        ProtecaoVigenteDasExigencias rebaixada = new(Catalogo, new Dictionary<Guid, ProtecaoDoDocumento> { [exigenciaId] = ProtecaoDoDocumentoDeTeste.De(ClassificacaoDeProtecao.Pessoal) }, new HashSet<string>(), new HashSet<Guid>());

        Pendencia(processo, rebaixada)!.Code.Should().Be(ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueFatoComprovado);
        VermelhosDoPainel(processo, rebaixada).Should().Contain("exigencia_menos_protegida_que_fato_comprovado");

        processo.RecopiarAoCongelar(new(new Dictionary<string, CopiaDoItemNoCatalogo>(), new HashSet<string>(), new Dictionary<Guid, UnidadeResponsavelSnapshot>(), rebaixada, MunicipiosConferidosNoGeo.Nenhum));
        processo.DocumentosExigidos.Single().ClassificacaoProtecao.Should().Be(ClassificacaoDeProtecao.Pessoal);
    }

    [Fact(DisplayName = "A conferência usa a proteção vigente: com a proteção rebaixada a exigência é recusada, com a proteção do cadastro não é")]
    public void Conferencia_UsaAProtecaoVigenteDaExigencia()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "LAUDO_MEDICO", ClassificacaoDeProtecao.Sensivel, [FatoSensivel]));
        Guid exigenciaId = processo.DocumentosExigidos.Single().Id;
        ProtecaoVigenteDasExigencias rebaixada = new(Catalogo, new Dictionary<Guid, ProtecaoDoDocumento> { [exigenciaId] = ProtecaoDoDocumentoDeTeste.De(ClassificacaoDeProtecao.Pessoal) }, new HashSet<string>(), new HashSet<Guid>());

        Result<ConfiguracaoAptaACongelar> comRebaixada = ConfiguracaoAptaACongelar.Conferir(processo.Id, processo.Declaracao(), CadastrosDeTeste.Com(protecao: rebaixada, motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)));
        Result<ConfiguracaoAptaACongelar> comProtecaoDoCadastro = ConfiguracaoAptaACongelar.Conferir(processo.Id, processo.Declaracao(), CadastrosDeTeste.Com(protecao: ComCatalogo, motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)));

        comRebaixada.Errors.Select(static causa => causa.Error.Code).Should().Contain(ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueFatoComprovado);
        comProtecaoDoCadastro.Errors.Select(static causa => causa.Error.Code).Should().NotContain(ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueFatoComprovado);
    }

    [Fact(DisplayName = "A exigência que a aprovação da proteção recusa não entra na conferência da proteção, e a outra, de tipo aprovado, continua recusada")]
    public void ExigenciaRecusadaPelaAprovacao_SaiDaConferencia_EAOutraContinuaRecusada()
    {
        ProcessoSeletivo processo = Processo(
            f => Exigencia(f, "TIPO_PENDENTE", ClassificacaoDeProtecao.Pessoal, [FatoSensivel]),
            f => Exigencia(f, "TIPO_APROVADO", ClassificacaoDeProtecao.Pessoal, [FatoSensivel]));
        Guid pendente = processo.DocumentosExigidos.Single(e => e.TipoDocumentoCodigo == "TIPO_PENDENTE").Id;
        ProtecaoVigenteDasExigencias comAPendenteRecusada = new(Catalogo, new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid> { pendente });

        DomainError? pendencia = Pendencia(processo, comAPendenteRecusada);

        pendencia!.Code.Should().Be(ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueFatoComprovado);
        pendencia.Message.Should().Contain("TIPO_APROVADO").And.NotContain("TIPO_PENDENTE");
    }

    [Fact(DisplayName = "Só a exigência que a aprovação da proteção recusa: nenhuma pendência da proteção, que fica com a conferência da aprovação")]
    public void SoExigenciaRecusadaPelaAprovacao_NaoTemPendenciaDaProtecao()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "TIPO_PENDENTE", ClassificacaoDeProtecao.Pessoal, [FatoSensivel]));
        Guid pendente = processo.DocumentosExigidos.Single().Id;
        ProtecaoVigenteDasExigencias comAPendenteRecusada = new(Catalogo, new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid> { pendente });

        Pendencia(processo, comAPendenteRecusada).Should().BeNull();
    }
}
