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
/// A exigência que comprova um dado não pode usar tipo de documento menos protegido que o dado,
/// na classificação que o dado tem congelada no processo: o arquivo carrega o dado do dado.
/// </summary>
public sealed class ProcessoSeletivoProtecaoDasExigenciasTests
{
    private const string DadoSensivel = "TIPO_DEFICIENCIA";
    private const string DadoPessoal = "RENDA_PER_CAPITA";

    private static readonly FormatosPermitidos Qualquer = FormatosPermitidos.Criar(true, null).Value!;

    private static FaseCronograma Inscricao() => FaseCronograma.Criar(Unifesspa.UniPlus.Selecao.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "INSCRICAO", OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(
            1, Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [ProdutoDaFase.Criar("INSCRICAO", PapelDaPublicacaoPrevista.Definitivo)], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    private static DadoColetado Dado(string codigo, int ordem, string classificacao) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem).ComObrigatoriedade(Obrigatoriedade.Sempre).ComClassificacao(classificacao).Construir();

    private static DocumentoExigido Exigencia(
        Guid faseId, string tipo, ClassificacaoDeProtecao protecao, string[]? comprova = null, CondicaoGatilho[]? gatilho = null) =>
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), tipo, tipo, "SAUDE", ProtecaoDoDocumentoDeTeste.De(protecao)))
            .ComMomento(new MomentoDaExigencia(faseId, null, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao)))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(gatilho is { Length: > 0 } ? Aplicabilidade.Condicional : Aplicabilidade.Geral, gatilho ?? []))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, [ApoioDosDocumentosExigidosDoProcessoSeletivo.BaseLegalResolvida()]))
            .ComRequisitos(new RequisitosDoDocumento(Qualquer, null, null, null, null))
            .ComDados(comprova)
            .Criar().Value!;

    private static ProcessoSeletivo Processo(params Func<Guid, DocumentoExigido>[] exigencias)
    {
        FaseCronograma inscricao = Inscricao();
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: inscricao);
        processo.DefinirItens([Dado(DadoSensivel, 0, "SENSIVEL")]).IsSuccess.Should().BeTrue();
        processo.DefinirDocumentosExigidos(
            [.. exigencias.Select((e, i) => RegraDeComprovacao.CriarRegraDeDocumento(e(inscricao.Id), i).Value!)])
            .IsSuccess.Should().BeTrue();
        return processo;
    }

    /// <summary>O catálogo como a publicação o lê: a renda per capita é derivada, e nenhum formulário a coleta.</summary>
    private static readonly Dictionary<string, ClassificacaoDeProtecao> Catalogo = new(StringComparer.Ordinal)
    {
        [DadoSensivel] = ClassificacaoDeProtecao.Sensivel,
        [DadoPessoal] = ClassificacaoDeProtecao.Pessoal,
    };

    private static readonly ProtecaoVigenteDasExigencias ComCatalogo = new(Catalogo, new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>());

    private static DomainError? Pendencia(ProcessoSeletivo processo, ProtecaoVigenteDasExigencias? protecao = null) =>
        CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo, CadastrosDeTeste.Com(protecao: protecao, motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)));

    private static IEnumerable<string> VermelhosDoPainel(ProcessoSeletivo processo, ProtecaoVigenteDasExigencias? protecao) =>
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Com(protecao: protecao, motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)))
            .Where(i => !i.Ok).Select(i => i.Codigo);

    [Fact(DisplayName = "Exigência pessoal que comprova dado sensível é recusada, citando o tipo e o dado")]
    public void TipoPessoalComprovandoDadoSensivel_Recusa()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "ATESTADO_SIMPLES", ClassificacaoDeProtecao.Pessoal, [DadoSensivel]));

        DomainError? pendencia = Pendencia(processo);

        pendencia.Should().NotBeNull();
        pendencia!.Code.Should().Be(ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueDadoComprovado);
        pendencia.Message.Should().Contain("ATESTADO_SIMPLES").And.NotContain(DadoSensivel);
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Should().Contain(i => !i.Ok && i.Codigo == "exigencia_menos_protegida_que_dado_comprovado");
    }

    [Fact(DisplayName = "Exigência tão protegida quanto o dado comprovado é aceita")]
    public void TipoSensivelComprovandoDadoSensivel_Aceita()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "LAUDO_MEDICO", ClassificacaoDeProtecao.Sensivel, [DadoSensivel]));

        Pendencia(processo).Should().BeNull();
    }

    [Fact(DisplayName = "Exigência que comprova vários dados é conferida contra o mais protegido")]
    public void VariosDados_OMaisProtegidoDecide()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "DECLARACAO_RENDA_E_SAUDE", ClassificacaoDeProtecao.Pessoal, [DadoPessoal, DadoSensivel]));

        Pendencia(processo, ComCatalogo)!.Message.Should().NotContain(DadoSensivel).And.NotContain(DadoPessoal);
        VermelhosDoPainel(processo, ComCatalogo).Should().Contain("exigencia_menos_protegida_que_dado_comprovado");
    }

    [Fact(DisplayName = "O dado que só aciona a exigência pelo gatilho não entra na conferência")]
    public void DadoSoDoGatilho_NaoEntra()
    {
        CondicaoGatilho gatilho = CondicaoGatilho.Criar(0, DadoSensivel, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "COMPROVANTE_RESIDENCIA", ClassificacaoDeProtecao.Pessoal, gatilho: [gatilho]));

        Pendencia(processo).Should().BeNull();
    }

    [Fact(DisplayName = "Exigência sem dado comprovado vale pela classificação do tipo, que fica congelada")]
    public void SemDadoComprovado_AceitaECongelaOTipo()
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

    [Fact(DisplayName = "Dado comprovado que o processo não coleta e que não é derivado do catálogo é recusado")]
    public void DadoForaDoProcesso_Recusa()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "LAUDO_MEDICO", ClassificacaoDeProtecao.Sensivel, ["DADO_QUE_NAO_EXISTE"]));

        Pendencia(processo, ComCatalogo)!.Code.Should().Be(DocumentoExigido.DadoComprovadoForaDoProcesso);
        VermelhosDoPainel(processo, ComCatalogo).Should()
            .Contain("exigencia_dado_comprovado_fora_do_processo").And.NotContain("exigencia_menos_protegida_que_dado_comprovado");
    }

    [Theory]
    [InlineData(" RENDA ")]
    [InlineData("renda")]
    public void DadoComprovadoDiferenteDaReferencia_Recusa(string dado)
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "COMPROVANTE_RENDA", ClassificacaoDeProtecao.Pessoal, [dado]));

        Pendencia(processo, ComCatalogo)!.Code.Should().Be(DocumentoExigido.DadoComprovadoForaDoProcesso);
    }

    [Fact(DisplayName = "Dado derivado congelado na publicação, que nenhum formulário coleta, pode ser comprovado")]
    public void DadoDerivadoDoCatalogo_Aceita()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "COMPROVANTE_RENDA", ClassificacaoDeProtecao.Pessoal, [DadoPessoal]));

        Pendencia(processo, ComCatalogo).Should().BeNull();
    }

    [Fact(DisplayName = "Dados comprovados repetidos ou em branco são recusados na forma da exigência")]
    public void DadosComprovadosInvalidos_RecusaNaForma()
    {
        Result<DocumentoExigido> repetido = new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "LAUDO_MEDICO", "Laudo", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(Guid.CreateVersion7(), null, FormularioDeTeste.FormularioDaInscricao))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, []))
            .ComRequisitos(new RequisitosDoDocumento(Qualquer, null, null, null, null))
            .ComDados([DadoSensivel, DadoSensivel])
            .Criar();

        repetido.IsFailure.Should().BeTrue();
        repetido.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(DocumentoExigido.DadosComprovadosInvalidos);
    }

    [Fact]
    public void ValidarFormaBasica_TamanhoDoDadoComprovado_RespeitaLimiteDoCatalogo()
    {
        DocumentoExigido.ValidarFormaBasica(Aplicabilidade.Geral, null, 0, [new string('A', 50)], true).Should().BeEmpty();
        FieldError erro = DocumentoExigido.ValidarFormaBasica(Aplicabilidade.Geral, null, 0, [new string('A', 51)], true)
            .Should().ContainSingle().Subject;

        erro.Field.Should().Be("dadosComprovados");
        erro.Error.Code.Should().Be(DocumentoExigido.DadosComprovadosInvalidos);
        erro.Error.Message.Should().Contain("50 caracteres");
    }

    [Fact(DisplayName = "A proteção efetiva da exigência, vinda do contexto, é a que a conferência usa, e AplicarProtecaoVigente a congela")]
    public void ProtecaoEfetiva_ConferenciaEAplicacao()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "LAUDO_MEDICO", ClassificacaoDeProtecao.Sensivel, [DadoSensivel]));
        Guid exigenciaId = processo.DocumentosExigidos.Single().Id;
        Pendencia(processo).Should().BeNull();
        ProtecaoVigenteDasExigencias rebaixada = new(Catalogo, new Dictionary<Guid, ProtecaoDoDocumento> { [exigenciaId] = ProtecaoDoDocumentoDeTeste.De(ClassificacaoDeProtecao.Pessoal) }, new HashSet<string>(), new HashSet<Guid>());

        Pendencia(processo, rebaixada)!.Code.Should().Be(ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueDadoComprovado);
        VermelhosDoPainel(processo, rebaixada).Should().Contain("exigencia_menos_protegida_que_dado_comprovado");

        processo.RecopiarAoCongelar(new(new Dictionary<string, CopiaDoItemNoCatalogo>(), new HashSet<string>(), new Dictionary<Guid, UnidadeResponsavelSnapshot>(), rebaixada, MunicipiosConferidosNoGeo.Nenhum));
        processo.DocumentosExigidos.Single().ClassificacaoProtecao.Should().Be(ClassificacaoDeProtecao.Pessoal);
    }

    [Fact(DisplayName = "A conferência usa a proteção vigente: com a proteção rebaixada a exigência é recusada, com a proteção do cadastro não é")]
    public void Conferencia_UsaAProtecaoVigenteDaExigencia()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "LAUDO_MEDICO", ClassificacaoDeProtecao.Sensivel, [DadoSensivel]));
        Guid exigenciaId = processo.DocumentosExigidos.Single().Id;
        ProtecaoVigenteDasExigencias rebaixada = new(Catalogo, new Dictionary<Guid, ProtecaoDoDocumento> { [exigenciaId] = ProtecaoDoDocumentoDeTeste.De(ClassificacaoDeProtecao.Pessoal) }, new HashSet<string>(), new HashSet<Guid>());

        Result<ConfiguracaoAptaACongelar> comRebaixada = ConfiguracaoAptaACongelar.Conferir(processo.Id, processo.Declaracao(), CadastrosDeTeste.Com(protecao: rebaixada, motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)));
        Result<ConfiguracaoAptaACongelar> comProtecaoDoCadastro = ConfiguracaoAptaACongelar.Conferir(processo.Id, processo.Declaracao(), CadastrosDeTeste.Com(protecao: ComCatalogo, motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)));

        comRebaixada.Errors.Select(static causa => causa.Error.Code).Should().Contain(ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueDadoComprovado);
        comProtecaoDoCadastro.Errors.Select(static causa => causa.Error.Code).Should().NotContain(ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueDadoComprovado);
    }

    [Fact(DisplayName = "A exigência que a aprovação da proteção recusa não entra na conferência da proteção, e a outra, de tipo aprovado, continua recusada")]
    public void ExigenciaRecusadaPelaAprovacao_SaiDaConferencia_EAOutraContinuaRecusada()
    {
        ProcessoSeletivo processo = Processo(
            f => Exigencia(f, "TIPO_PENDENTE", ClassificacaoDeProtecao.Pessoal, [DadoSensivel]),
            f => Exigencia(f, "TIPO_APROVADO", ClassificacaoDeProtecao.Pessoal, [DadoSensivel]));
        Guid pendente = processo.DocumentosExigidos.Single(e => e.TipoDocumentoCodigo == "TIPO_PENDENTE").Id;
        ProtecaoVigenteDasExigencias comAPendenteRecusada = new(Catalogo, new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid> { pendente });

        DomainError? pendencia = Pendencia(processo, comAPendenteRecusada);

        pendencia!.Code.Should().Be(ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueDadoComprovado);
        pendencia.Message.Should().Contain("TIPO_APROVADO").And.NotContain("TIPO_PENDENTE");
    }

    [Fact(DisplayName = "Só a exigência que a aprovação da proteção recusa: nenhuma pendência da proteção, que fica com a conferência da aprovação")]
    public void SoExigenciaRecusadaPelaAprovacao_NaoTemPendenciaDaProtecao()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "TIPO_PENDENTE", ClassificacaoDeProtecao.Pessoal, [DadoSensivel]));
        Guid pendente = processo.DocumentosExigidos.Single().Id;
        ProtecaoVigenteDasExigencias comAPendenteRecusada = new(Catalogo, new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid> { pendente });

        Pendencia(processo, comAPendenteRecusada).Should().BeNull();
    }
}
