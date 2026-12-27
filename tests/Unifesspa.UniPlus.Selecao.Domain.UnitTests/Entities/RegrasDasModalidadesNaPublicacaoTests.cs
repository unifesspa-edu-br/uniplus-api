namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados.ApoioDasModalidadesOfertadas;

/// <summary>
/// As regras de aplicabilidade congeladas na publicação de um processo com inscrição própria: cada
/// uma cita só o que a inscrição pergunta ou o processo deriva, lida como vale na oferta, e tem a
/// forma que a natureza da modalidade pede no cadastro.
/// </summary>
public sealed class RegrasDasModalidadesNaPublicacaoTests
{
    private const string ItemDadoNaoColetado = "modalidade_regra_cita_dado_nao_coletado";
    private const string ItemNatureza = "modalidade_regra_incoerente_com_a_natureza";
    private const string ItemRemanejamento = "modalidade_remanejamento_incoerente_com_a_natureza";

    [Fact(DisplayName = "Sem cota da lei ofertada, a reserva PcD que recusa a opção pelas cotas publica com as perguntas de PcD na inscrição")]
    public void SemCota_ReservaPcd_Publica()
    {
        ProcessoSeletivo processo = ProcessoComAmplaEReservaPcd();
        processo.DefinirItens([Booleano("PCD", 0), Booleano("CONCORRER_PCD", 1)]).IsSuccess.Should().BeTrue();

        CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo).Should().BeNull(
            "sem cota da lei ofertada, ninguém optou pelas cotas, e a regra cita só o que a inscrição pergunta");
    }

    [Fact(DisplayName = "A AC_PCD ofertada com cota da lei, sem LI_PCD nem LB_PCD, não impede a publicação")]
    public void AcPcdComCotaDaLeiSemCotaParaPessoaComDeficiencia_NaoImpedeAPublicacao()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Ofertar(processo,
            Modalidade("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula),
            Modalidade("LI_EP", NaturezaLegalModalidade.CotaReservada, Exige((OpcaoPelasCotasDaLei.Dado, true))),
            Modalidade(ModalidadesFederaisLei12711.AcPcd, NaturezaLegalModalidade.AcaoAfirmativa, Exige(("PCD", true), ("CONCORRER_PCD", true))));
        processo.DefinirItens([.. CamposDaOrigemEscolar(true), Booleano("PCD", 10), Booleano("CONCORRER_PCD", 11)]).IsSuccess.Should().BeTrue();

        CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo).Should().BeNull(
            "quem optou pelas cotas também concorre à AC_PCD, então a oferta não precisa da cota da lei para pessoa com deficiência");
    }

    [Fact(DisplayName = "A regra que cita dado coletado só na isenção é recusada: a modalidade é decidida pela inscrição")]
    public void DadoSoNaIsencao_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComAmplaEReservaPcd();
        processo.DefinirItens([Booleano("PCD", 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirItens([Booleano("CONCORRER_PCD", 0)], papel: PapelDoFormularioDeTeste.IsencaoTaxa).IsSuccess.Should().BeTrue();

        Item(processo, ItemDadoNaoColetado).Ok.Should().BeFalse("CONCORRER_PCD é perguntado só na isenção");
    }

    [Fact(DisplayName = "A regra que cita dado coletado na inscrição é aceita")]
    public void DadoNaInscricao_Aceita()
    {
        ProcessoSeletivo processo = ProcessoComAmplaEReservaPcd();
        processo.DefinirItens([Booleano("PCD", 0), Booleano("CONCORRER_PCD", 1)]).IsSuccess.Should().BeTrue();

        Item(processo, ItemDadoNaoColetado).Ok.Should().BeTrue();
    }

    [Theory(DisplayName = "A regra que cita a opção pelas cotas depende da opção pelas vagas de escola pública perguntada na inscrição")]
    [InlineData(PapelDoFormularioDeTeste.Inscricao, true)]
    [InlineData(PapelDoFormularioDeTeste.Habilitacao, false)]
    public void OpcaoPelasCotas_DependeDaInscricao(PapelDoFormularioDeTeste papel, bool esperadoOk)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Ofertar(processo,
            Modalidade("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula),
            Modalidade("LI_EP", NaturezaLegalModalidade.CotaReservada, Exige((OpcaoPelasCotasDaLei.Dado, true))));
        processo.DefinirRegrasDerivacao(
            [ConfiguracaoDerivacaoDado.Criar(OrigemEscolar.DadoEgresso, [RegraDerivacaoConfigurada.Criar(0, null, null).Value!]).Value!]).IsSuccess.Should().BeTrue();
        processo.DefinirItens([Booleano(OpcaoPelasCotasDaLei.DadoConcorrerEscolaPublica, 0)], papel: papel).IsSuccess.Should().BeTrue();

        Item(processo, ItemDadoNaoColetado).Ok.Should().Be(esperadoOk,
            "a opção pelas cotas é derivada da opção pelas vagas de escola pública, que a inscrição tem de perguntar");
    }

    [Theory(DisplayName = "Sem o egresso configurado, a cota da lei depende das perguntas da origem escolar na inscrição, pela regra do sistema")]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void SemEgressoConfigurado_DependeDaOrigemEscolar(bool perguntaAOrigemEscolar, bool esperadoOk)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Ofertar(processo,
            Modalidade("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula),
            Modalidade("LI_EP", NaturezaLegalModalidade.CotaReservada, Exige((OpcaoPelasCotasDaLei.Dado, true))));
        List<DadoColetado> itens = CamposDaOrigemEscolar(perguntaAOrigemEscolar);

        processo.DefinirItens(itens, papel: PapelDoFormularioDeTeste.Inscricao).IsSuccess.Should().BeTrue();

        processo.RegrasDerivacao.Should().BeEmpty("o processo não aplicou modelo nem configurou derivação");
        Item(processo, ItemDadoNaoColetado).Ok.Should().Be(esperadoOk,
            "o egresso, de que a opção pelas cotas depende, vem pela regra do sistema, que cita a origem escolar");
    }

    private static void AfirmarRecusaDoCampoDeMembro(DomainError? recusa, bool esperadoAceito)
    {
        if (esperadoAceito)
        {
            recusa.Should().BeNull("o grupo da inscrição pergunta o campo de que o agregado é calculado");
            return;
        }

        recusa!.Code.Should().Be(ProcessoSeletivoErrorCodes.RegraDeModalidadeCitaDadoNaoColetado);
        recusa.Message.Should().Contain("modalidade X — Modalidade X", "a recusa nomeia a modalidade por código e nome");
        recusa.Message.Should().Contain($"'{NomeDoCampoDeMembro}'", "a recusa nomeia pelo nome do catálogo o campo que a inscrição não pergunta");
        recusa.Message.Should().NotContain(AgregadoDoGrupo, "o agregado não é campo que o operador ponha no formulário");
    }

    [Theory(DisplayName = "A regra que cita agregado sobre grupo é aceita quando um grupo da inscrição pergunta o campo de membro, e a recusa nomeia esse campo")]
    [InlineData(PapelDoFormularioDeTeste.Inscricao, true)]
    [InlineData(PapelDoFormularioDeTeste.Habilitacao, false)]
    public void AgregadoDeGrupo_DependeDoCampoDeMembroNaInscricao(PapelDoFormularioDeTeste papelDoGrupo, bool esperadoAceito)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Ofertar(processo,
            Modalidade("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula),
            Modalidade("X", NaturezaLegalModalidade.AcaoAfirmativa, Exige((OpcaoPelasCotasDaLei.Dado, false), (AgregadoDoGrupo, true))));
        processo.DefinirItens([], papel: PapelDoFormularioDeTeste.Inscricao).IsSuccess.Should().BeTrue();
        processo.DefinirItens([], papel: papelDoGrupo, grupos: [GrupoComOCampoDeMembro(papelDoGrupo)]).IsSuccess.Should().BeTrue();

        DomainError? recusa = CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo, CadastrosDeTeste.Com(dadosDeModalidade: ComOAgregado, motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)));

        AfirmarRecusaDoCampoDeMembro(recusa, esperadoAceito);

        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Com(dadosDeModalidade: ComOAgregado, motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)))
            .Single(i => i.Codigo == ItemDadoNaoColetado).Ok.Should().Be(esperadoAceito);
    }

    [Fact(DisplayName = "No processo que importa os candidatos, o egresso suprido pela oferta não exige as perguntas da origem escolar")]
    public void ImportacaoExterna_EgressoSuprido_NaoExigeAOrigemEscolar()
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar(
            "PS SiSU", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        Ofertar(processo,
            Modalidade("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula),
            Modalidade("LI_EP", NaturezaLegalModalidade.CotaReservada, Exige((OpcaoPelasCotasDaLei.Dado, true))));

        processo.Declaracao().DerivacoesEfetivas().Should().Contain(d => d.CodigoDado == OrigemEscolar.DadoEgresso);
        Item(processo, "derivacao_dados_citados_inexistentes").Ok.Should().BeTrue(
            "a regra do sistema que a oferta supre não é configuração do processo, e o candidato chega com a modalidade");
    }

    [Fact(DisplayName = "A cota da lei copiada sem a opção pelas cotas — a linha anterior à cópia da regra — recusa a publicação")]
    public void CotaSemOpcao_Recusa()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Ofertar(processo, Modalidade("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula), Modalidade("LI_EP", NaturezaLegalModalidade.CotaReservada, PredicadoDnf.SemClausula));

        Item(processo, ItemNatureza).Ok.Should().BeFalse();
        CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo)!.Code
            .Should().Be(ProcessoSeletivoErrorCodes.RegraIncoerenteComANatureza);
    }

    [Theory(DisplayName = "A regra congelada tem a forma que a natureza pede: a cota exige a opção, e a ação afirmativa a recusa")]
    [InlineData(NaturezaLegalModalidade.CotaReservada, true, true)]
    [InlineData(NaturezaLegalModalidade.CotaReservada, false, false)]
    [InlineData(NaturezaLegalModalidade.AcaoAfirmativa, false, true)]
    [InlineData(NaturezaLegalModalidade.AcaoAfirmativa, true, false)]
    public void Natureza_DecideAForma(NaturezaLegalModalidade natureza, bool optou, bool esperadoOk)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Ofertar(processo, Modalidade("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula), Modalidade("X", natureza, Exige((OpcaoPelasCotasDaLei.Dado, optou))));

        Item(processo, ItemNatureza).Ok.Should().Be(esperadoOk);
    }

    [Theory(DisplayName = "O remanejamento copiado é o que a natureza pede: a ampla não remaneja, e a ação afirmativa remaneja para um destino ou para o par")]
    [InlineData(NaturezaLegalModalidade.AcaoAfirmativa, RegraRemanejamentoModalidade.DestinoUnico, true)]
    [InlineData(NaturezaLegalModalidade.AcaoAfirmativa, null, false)]
    [InlineData(NaturezaLegalModalidade.Ampla, RegraRemanejamentoModalidade.DestinoUnico, false)]
    public void Remanejamento_DecidePelaNatureza(NaturezaLegalModalidade natureza, RegraRemanejamentoModalidade? remanejamento, bool esperadoOk)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        ModalidadeSelecionada copia = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("X", natureza, ComposicaoVagasModalidade.SuplementarAoTotal) with { RegraRemanejamento = remanejamento, RemanejamentoDestino = remanejamento == RegraRemanejamentoModalidade.DestinoUnico ? "AC" : null, BaseLegal = "base legal" }, 10).Value!;
        Ofertar(processo, Modalidade("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula), copia);

        Item(processo, ItemRemanejamento).Ok.Should().Be(esperadoOk);
    }

    [Fact(DisplayName = "A ação afirmativa copiada sem remanejamento recusa a publicação com erro nomeado")]
    public void AcaoAfirmativaSemRemanejamento_RecusaAPublicacao()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        ModalidadeSelecionada semRemanejamento = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("X", NaturezaLegalModalidade.AcaoAfirmativa, ComposicaoVagasModalidade.SuplementarAoTotal) with { BaseLegal = "base legal" }, 10).Value!;
        Ofertar(processo, Modalidade("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula), semRemanejamento);

        CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo)!.Code
            .Should().Be(ProcessoSeletivoErrorCodes.RemanejamentoIncoerenteComANatureza);
    }

    /// <summary>A ampla e a reserva PcD de ampla concorrência, sem cota da lei, no processo conforme com inscrição própria.</summary>
    private static ProcessoSeletivo ProcessoComAmplaEReservaPcd()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Ofertar(
            processo,
            Modalidade("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula),
            Modalidade(ModalidadesFederaisLei12711.AcPcd, NaturezaLegalModalidade.AcaoAfirmativa,
                Exige(("PCD", true), ("CONCORRER_PCD", true))));
        return processo;
    }

    private const string AgregadoDoGrupo = "ALGUM_INTEGRANTE_SOLICITA";
    private const string CampoDeMembro = "MEMBRO_PEDE";
    private const string NomeDoCampoDeMembro = "Integrante pede o benefício";

    /// <summary>O catálogo com o agregado sobre grupo cujo dado de membro é <see cref="CampoDeMembro"/>.</summary>
    private static readonly DadosDeModalidade ComOAgregado = new(
        DadosDeModalidadeDeTeste.DoCatalogo.Codigos,
        new Dictionary<string, string>(StringComparer.Ordinal) { [AgregadoDoGrupo] = CampoDeMembro },
        new Dictionary<string, string>(StringComparer.Ordinal) { [CampoDeMembro] = NomeDoCampoDeMembro });

    private static GrupoColetado GrupoComOCampoDeMembro(PapelDoFormularioDeTeste papel) =>
        GrupoColetadoDeTeste.Agrupando("COMPOSICAO_FAMILIAR", 2)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComCampos(DadoColetadoDeTeste.Coletando(CampoDeMembro, 0).ComRotulo("Membro pede").ComObrigatoriedade(Obrigatoriedade.Sempre).Construir())
            .Construir();

    private static ItemConformidade Item(ProcessoSeletivo processo, string codigo) =>
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo)).Single(i => i.Codigo == codigo);

    private static List<DadoColetado> CamposDaOrigemEscolar(bool perguntaAOrigemEscolar)
    {
        List<DadoColetado> itens = [Booleano(OpcaoPelasCotasDaLei.DadoConcorrerEscolaPublica, 0)];
        if (perguntaAOrigemEscolar)
        {
            itens.Add(Booleano(OrigemEscolar.DadoOndeCursou, 1));
            itens.Add(Booleano(OrigemEscolar.DadoFormaDeConclusao, 2));
        }

        return itens;
    }

}
