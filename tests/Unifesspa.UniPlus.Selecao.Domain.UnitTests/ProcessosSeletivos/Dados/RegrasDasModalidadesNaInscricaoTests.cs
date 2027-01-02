namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados.ApoioDasModalidadesOfertadas;

/// <summary>
/// No processo com inscrição pelo sistema, a regra de aplicabilidade de cada modalidade ofertada cita só dados que o
/// formulário de inscrição coleta ou que o processo deriva deles. Cada dado que falta é uma causa, apontada na
/// ocorrência da modalidade na oferta, com a modalidade por código e nome e o dado pelo nome do catálogo.
/// </summary>
public sealed class RegrasDasModalidadesNaInscricaoTests
{
    private const string ItemDoPainel = "modalidade_regra_cita_dado_nao_coletado";
    private const string Agregado = "EXISTE_RENDA_NA_FAMILIA";
    private const string CampoDeMembro = "RENDA_DO_MEMBRO";

    private static readonly DadosDeModalidade Catalogo = ComNomes(
        ("PCD", "Pessoa com deficiência"),
        ("CONCORRER_PCD", "Concorre pela reserva para pessoa com deficiência"),
        ("MODALIDADE_CONVOCACAO", "Grupo em que a pessoa foi convocada"),
        ("ONDE_CURSOU_EM", "Onde cursou o ensino médio"),
        ("FORMA_CONCLUSAO_EM", "Forma de conclusão do ensino médio"));

    private static ProcessoSeletivo ProcessoComReservaPcd() =>
        ProcessoOfertando(Ampla(), AcaoAfirmativa("AC_PCD", ExigeTodos("PCD", "CONCORRER_PCD")));

    private static IReadOnlyList<FieldError> Recusas(ProcessoSeletivo processo, DadosDeModalidade? dados = null) =>
        RegrasDasModalidadesNaInscricao.Recusas(processo.Declaracao(), dados ?? Catalogo);

    [Fact(DisplayName = "Dois dados que a inscrição não pergunta são duas causas, na ordem em que a regra os cita")]
    public void DoisDadosFora_DuasCausasEmOrdem()
    {
        ProcessoSeletivo processo = ProcessoComReservaPcd();

        IReadOnlyList<FieldError> recusas = Recusas(processo);

        recusas.Select(static r => r.Origem).Should().Equal("PCD", "CONCORRER_PCD");
        recusas.Should().OnlyContain(r => r.Field == "distribuicaoVagas[0].modalidadeIds[1]"
            && r.Error.Code == ProcessoSeletivoErrorCodes.RegraDeModalidadeCitaDadoNaoColetado);
    }

    [Fact(DisplayName = "O derivado que depende de dois dados fora da inscrição é uma causa por dependência")]
    public void DerivadoComDuasDependenciasFora_DuasCausas()
    {
        ProcessoSeletivo processo = ProcessoOfertando(Ampla(), CotaDaLei("LI_EP", ExigeTodos("OPTOU_PELAS_COTAS_DA_LEI")));
        processo.DefinirItens([Booleano("CONCORRER_EP", 0)]).IsSuccess.Should().BeTrue();

        IReadOnlyList<FieldError> recusas = Recusas(processo);

        recusas.Select(static r => r.Origem).Should().BeEquivalentTo(["ONDE_CURSOU_EM", "FORMA_CONCLUSAO_EM"]);
        recusas.Should().OnlyContain(r => r.Field == "distribuicaoVagas[0].modalidadeIds[1]");
    }

    [Fact(DisplayName = "O dado citado em duas cláusulas da regra é uma só causa")]
    public void MesmoDadoCitadoDuasVezes_UmaCausa()
    {
        ProcessoSeletivo processo = ProcessoOfertando(Ampla(), AcaoAfirmativa("AC_PCD", ExigeQualquer("PCD", "PCD")));

        Recusas(processo).Should().ContainSingle().Which.Origem.Should().Be("PCD");
    }

    [Fact(DisplayName = "A mesma modalidade em duas ofertas é julgada em cada uma, com o campo da própria ocorrência")]
    public void MesmaModalidadeEmDuasOfertas_DuasCausasComCamposDiferentes()
    {
        ProcessoSeletivo processo = ProcessoOfertandoEmDuasOfertas(
            [Ampla(), AcaoAfirmativa("AC_PCD", ExigeTodos("PCD"))],
            [Ampla(), AcaoAfirmativa("AC_PCD", ExigeTodos("PCD"))]);

        Recusas(processo).Select(static r => r.Field).Should().Equal(
            "distribuicaoVagas[0].modalidadeIds[1]", "distribuicaoVagas[1].modalidadeIds[1]");
    }

    [Fact(DisplayName = "A mensagem nomeia a modalidade por código e nome e o dado pelo nome, sem o código do dado")]
    public void Mensagem_NomeiaModalidadeEDadoSemCodigoDoDado()
    {
        ProcessoSeletivo processo = ProcessoOfertando(Ampla(), AcaoAfirmativa("AC_PCD", ExigeTodos("PCD")));

        string mensagem = Recusas(processo).Single().Error.Message;

        mensagem.Should().Be("A regra da modalidade AC_PCD — Ampla concorrência, ação afirmativa da Unifesspa para pessoas com deficiência "
            + "depende do dado 'Pessoa com deficiência', que o formulário de inscrição não pergunta.");
        mensagem.Should().NotContain("PCD'");
    }

    [Fact(DisplayName = "Sem nome no catálogo, a mensagem é genérica e não traz o código do dado")]
    public void DadoSemNomeNoCatalogo_MensagemGenerica()
    {
        ProcessoSeletivo processo = ProcessoOfertando(Ampla(), AcaoAfirmativa("AC_PCD", ExigeTodos("PCD")));

        string mensagem = Recusas(processo, ComNomes()).Single().Error.Message;

        mensagem.Should().EndWith("depende de um dado que o formulário de inscrição não pergunta.");
        mensagem.Should().NotContain("'PCD'");
    }

    [Fact(DisplayName = "A regra que cita só dados da inscrição é aceita")]
    public void SoDadosDaInscricao_Aceita()
    {
        ProcessoSeletivo processo = ProcessoComReservaPcd();
        processo.DefinirItens([Booleano("PCD", 0), Booleano("CONCORRER_PCD", 1)]).IsSuccess.Should().BeTrue();

        Recusas(processo).Should().BeEmpty();
    }

    [Fact(DisplayName = "O dado perguntado só na isenção é recusado: a modalidade é decidida pela inscrição")]
    public void DadoSoNaIsencao_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComReservaPcd();
        processo.DefinirItens([Booleano("PCD", 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirItens([Booleano("CONCORRER_PCD", 0)], papel: PapelDoFormularioDeTeste.IsencaoTaxa).IsSuccess.Should().BeTrue();

        Recusas(processo).Should().ContainSingle().Which.Origem.Should().Be("CONCORRER_PCD");
    }

    [Fact(DisplayName = "O grupo em que a pessoa é convocada só se conhece depois da inscrição e é recusado")]
    public void GrupoDaConvocacao_Recusa()
    {
        ProcessoSeletivo processo = ProcessoOfertando(Ampla(), AcaoAfirmativa("AC_PCD", ExigeTodos("MODALIDADE_CONVOCACAO")));

        Recusas(processo).Should().ContainSingle().Which.Origem.Should().Be("MODALIDADE_CONVOCACAO");
    }

    private static ConfiguracaoDeclarada OfertandoRegraSobre(string citado, params DadoEnviadoSemAdocao[] naoAdotados) =>
        ProcessoOfertando(Ampla(), CotaDaLei("LI_EP", ExigeTodos(citado))).Declaracao()
            .ComOrigem(OrigemNoDocumento.DasPartesNaoAdotadas([], [], naoAdotados));

    private static DadosDeModalidade CatalogoComAgregado() =>
        new(DadosDeModalidadeDeTeste.DoCatalogo.Codigos, new Dictionary<string, string> { [Agregado] = CampoDeMembro });

    private static bool PainelCumprido(ConfiguracaoDeclarada configuracao)
    {
        CadastrosDaConfiguracao cadastros = CadastrosDeTeste.Com(dadosDeModalidade: CatalogoComAgregado());
        return ChecklistDeConformidade.AvaliarConformidade(configuracao, cadastros).Single(static item => item.Codigo == ItemDoPainel).Ok;
    }

    [Theory(DisplayName = "O dado que só está em parte não adotada que pode ser da inscrição não é recusado, e o item do painel fica pendente")]
    [InlineData("PCD", null, "PCD")]
    [InlineData("IDADE_MEMBRO_FAMILIA", null, "IDADE_MEMBRO_FAMILIA")]
    [InlineData("OPTOU_PELAS_COTAS_DA_LEI", null, "CONCORRER_EP", "ONDE_CURSOU_EM", "FORMA_CONCLUSAO_EM")]
    [InlineData(Agregado, "FAMILIA", CampoDeMembro)]
    public void DadoNaoLido_NaoRecusaEDeixaOPainelPendente(string citado, string? grupo, params string[] enviados)
    {
        ConfiguracaoDeclarada configuracao = OfertandoRegraSobre(citado, [.. enviados.Select(enviado => new DadoEnviadoSemAdocao(enviado, grupo, PodeSerDaInscricao: true))]);

        RegrasDasModalidadesNaInscricao.Recusas(configuracao, CatalogoComAgregado()).Should().BeEmpty();
        PainelCumprido(configuracao).Should().BeFalse();
    }

    [Theory(DisplayName = "Continuam recusados o dado que ninguém pede, o campo de grupo citado direto e o dado pedido só fora da inscrição")]
    [InlineData("PCD", "OUTRO_DADO", null, true, "PCD")]
    [InlineData(CampoDeMembro, CampoDeMembro, "FAMILIA", true, CampoDeMembro)]
    [InlineData("PCD", "PCD", null, false, "PCD")]
    [InlineData(Agregado, CampoDeMembro, "FAMILIA", false, CampoDeMembro)]
    [InlineData(Agregado, CampoDeMembro, null, true, CampoDeMembro)]
    public void DadoNaoAdotadoQueNaoVale_ContinuaRecusado(string citado, string enviado, string? grupo, bool podeSerDaInscricao, string recusado)
    {
        ConfiguracaoDeclarada configuracao = OfertandoRegraSobre(citado, new DadoEnviadoSemAdocao(enviado, grupo, podeSerDaInscricao));

        RegrasDasModalidadesNaInscricao.Recusas(configuracao, CatalogoComAgregado()).Should().ContainSingle().Which.Origem.Should().Be(recusado);
        PainelCumprido(configuracao).Should().BeFalse();
    }

    [Fact(DisplayName = "O dado que ninguém pede é recusado mesmo ao lado de um que só está em parte não adotada")]
    public void DadoNaoLidoEDadoAusente_RecusaSoOAusente()
    {
        ConfiguracaoDeclarada configuracao = ProcessoComReservaPcd().Declaracao()
            .ComOrigem(OrigemNoDocumento.DasPartesNaoAdotadas([], [], [new("PCD", null, PodeSerDaInscricao: true)]));

        RegrasDasModalidadesNaInscricao.Recusas(configuracao, Catalogo).Should().ContainSingle().Which.Origem.Should().Be("CONCORRER_PCD");
        RegrasDasModalidadesNaInscricao.AlgumaCitaDadoNaoLido(configuracao, Catalogo).Should().BeTrue();
    }

    [Fact(DisplayName = "No processo que importa os candidatos, a modalidade vem com o candidato e nenhuma regra é recusada")]
    public void ImportacaoExterna_SemRecusa()
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar(
            "PS SiSU", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        processo.DefinirDistribuicaoVagas(
            [Oferta([Ampla(), AcaoAfirmativa("AC_PCD", ExigeTodos("PCD"))], OfertaCursoDeTeste.Medicina)],
            DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();

        Recusas(processo).Should().BeEmpty();
    }

    [Fact(DisplayName = "O processo sem vagas por modalidade não tem regra a recusar")]
    public void SemOfertaDeModalidade_SemRecusa() =>
        Recusas(ProcessoConformeFactory.Criar()).Should().BeEmpty();

    [Theory(DisplayName = "O painel e a publicação concordam: o item só está em ordem quando nenhuma causa da regra é apontada")]
    [InlineData(false)]
    [InlineData(true)]
    public void PainelEPublicacao_Concordam(bool inscricaoPergunta)
    {
        ProcessoSeletivo processo = ProcessoComReservaPcd();
        if (inscricaoPergunta)
        {
            processo.DefinirItens([Booleano("PCD", 0), Booleano("CONCORRER_PCD", 1)]).IsSuccess.Should().BeTrue();
        }

        CadastrosDaConfiguracao cadastros = CadastrosDeTeste.Com(dadosDeModalidade: Catalogo, motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo));
        bool itemOk = ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), cadastros).Single(i => i.Codigo == ItemDoPainel).Ok;
        bool semCausa = !CondicoesParaRegistrarConfiguracao.Causas(processo.Declaracao(), cadastros)
            .Any(c => c.Error.Code == ProcessoSeletivoErrorCodes.RegraDeModalidadeCitaDadoNaoColetado);

        itemOk.Should().Be(semCausa).And.Be(inscricaoPergunta);
    }
}
