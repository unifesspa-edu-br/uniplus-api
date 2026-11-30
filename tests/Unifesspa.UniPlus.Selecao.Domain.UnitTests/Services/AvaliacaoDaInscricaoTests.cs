namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// As modalidades em que o candidato concorre, pelas regras de aplicabilidade das modalidades
/// ofertadas (UNI-REQ-0076), com a opção pelas cotas da lei e o egresso de escola pública derivado
/// da origem escolar (UNI-REQ-0148): o que se aplica, o que falta responder e o que a avaliação diz
/// quando a configuração não deriva a modalidade.
/// </summary>
public sealed class AvaliacaoDaInscricaoTests
{
    private const string Secao = "RESERVA";
    private static readonly string Pagina = DefinicaoDoProcesso.CodigoDaPagina(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), Secao);

    private static readonly string[] Perguntas =
    [
        OrigemEscolar.DadoOndeCursou, OrigemEscolar.DadoFormaDeConclusao,
        "CONCORRER_PCD", "CONCORRER_EP", "CONCORRER_PPI", "CONCORRER_Q", "CONCORRER_RENDA",
    ];

    [Fact(DisplayName = "Egresso de escola pública que opta pelas cotas de renda e PPI concorre a AC, LI_EP, LB_EP, LI_PPI e LB_PPI")]
    public void EgressoComCotasDeRendaEPpi_ConcorreAsModalidadesDaLei()
    {
        ModalidadesDeConcorrencia modalidades = Avaliar(Configuracao(derivaModalidade: true), Respostas(
            ondeCursou: OrigemEscolar.SomentePublica, pcd: false, ep: true, ppi: true, q: false, renda: true)).Modalidades;

        modalidades.Derivada.Should().BeTrue();
        modalidades.Situacao.Should().Be(SituacaoDasModalidades.Concorre);
        modalidades.Itens.Select(static m => m.Codigo).Should().Equal("AC", "LB_EP", "LB_PPI", "LI_EP", "LI_PPI");
        modalidades.Itens.Single(static m => m.Codigo == "LB_PPI").Nome.Should().Be("Nome de LB_PPI");
        modalidades.Pendencias.Should().BeEmpty();
    }

    [Fact(DisplayName = "Pessoa com deficiência que optou pelas cotas concorre também à AC_PCD, avaliada sobre o snapshot")]
    public void PessoaComDeficienciaQueOptouPelasCotas_ConcorreTambemAAcPcd()
    {
        ModalidadesDeConcorrencia modalidades = Avaliar(Configuracao(derivaModalidade: true), Respostas(
            ondeCursou: OrigemEscolar.SomentePublica, pcd: true, ep: true, ppi: false, q: false, renda: false)).Modalidades;

        modalidades.Situacao.Should().Be(SituacaoDasModalidades.Concorre);
        modalidades.Itens.Select(static m => m.Codigo).Should().Equal("AC", "AC_PCD", "LI_EP", "LI_PCD");
    }

    [Fact(DisplayName = "Sem a opção pelas cotas, o candidato concorre só à ampla concorrência")]
    public void SemOpcaoPelasCotas_ConcorreSoAAmpla()
    {
        ModalidadesDeConcorrencia modalidades = Avaliar(Configuracao(derivaModalidade: true), Respostas(
            ondeCursou: OrigemEscolar.SomentePublica, pcd: false, ep: false, ppi: false, q: false, renda: false)).Modalidades;

        modalidades.Situacao.Should().Be(SituacaoDasModalidades.Concorre);
        modalidades.Itens.Select(static m => m.Codigo).Should().Equal("AC");
    }

    [Fact(DisplayName = "Origem escolar em branco deixa faltar resposta, e a origem escolar é o que falta, com rótulo e seção")]
    public void OrigemEscolarEmBranco_FaltaResponderAOrigem()
    {
        ModalidadesDeConcorrencia modalidades = Avaliar(Configuracao(derivaModalidade: true), Respostas(
            ondeCursou: null, pcd: false, ep: true, ppi: false, q: false, renda: false)).Modalidades;

        modalidades.Situacao.Should().Be(SituacaoDasModalidades.FaltaResponder);
        modalidades.Itens.Should().BeEmpty();
        modalidades.Pendencias.Should().Contain(new PendenciaDaAvaliacao(OrigemEscolar.DadoOndeCursou, $"Rótulo de {OrigemEscolar.DadoOndeCursou}", Secao));
        modalidades.Pendencias.Select(static p => p.DadoCodigo).Should().NotContain("CONCORRER_EP", "o que já foi respondido não falta");
    }

    [Fact(DisplayName = "Sem derivação da modalidade, a avaliação diz que não deriva, sem situação nem item")]
    public void SemDerivacao_NaoDeriva()
    {
        ModalidadesDeConcorrencia modalidades = Avaliar(Configuracao(derivaModalidade: false), Respostas(
            ondeCursou: OrigemEscolar.SomentePublica, pcd: false, ep: true, ppi: true, q: false, renda: true)).Modalidades;

        modalidades.Should().Be(ModalidadesDeConcorrencia.SemDerivacao);
    }

    [Fact(DisplayName = "As dependências da avaliação são os campos que a matriz alcança, inclusive pela origem escolar")]
    public void Dependencias_SaoOsCamposQueAMatrizAlcanca()
    {
        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.Dependencias(Configuracao(derivaModalidade: true));

        dependencias.Dados.Should().BeEquivalentTo(Perguntas);
        dependencias.Grupos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem derivação da modalidade, a avaliação não depende de campo nenhum")]
    public void SemDerivacao_SemDependencias()
    {
        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.Dependencias(Configuracao(derivaModalidade: false));

        dependencias.Dados.Should().BeEmpty();
        dependencias.Grupos.Should().BeEmpty();
    }

    [Fact(DisplayName = "A resposta que decide se um campo da matriz aparece também é dependência, e é ela que falta enquanto não se responde")]
    public void CampoDaMatrizCondicionado_ARespostaQueOExibeEDependencia()
    {
        ConfiguracaoAvaliavel configuracao = Configuracao(derivaModalidade: true, rendaSoParaBaixaRenda: true);
        Dictionary<string, JsonElement> semBaixaRenda = Respostas(
            ondeCursou: OrigemEscolar.SomentePublica, pcd: false, ep: true, ppi: false, q: false, renda: true);

        AvaliacaoDaInscricao.Dependencias(configuracao).Dados.Should().Contain(BaixaRenda);
        Avaliar(configuracao, semBaixaRenda).Modalidades.Pendencias.Select(static p => p.DadoCodigo)
            .Should().Equal([BaixaRenda], "o campo de renda ainda não aparece: falta a resposta que decide se ele aparece");
    }

    [Fact(DisplayName = "O Fator depende do dado que a configuração do FADA cita, e só dele, sem a matriz de modalidades")]
    public void DependenciasDoFator_SaoODadoDeElegibilidadeCitado()
    {
        ConfiguracaoAvaliavel configuracao = Configuracao(derivaModalidade: true);

        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.DependenciasDoFator(configuracao, Fada("CONCORRER_EP"));

        dependencias.Dados.Should().Equal(["CONCORRER_EP"]);
        dependencias.Grupos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O dado de elegibilidade derivado traz os campos de que a derivação depende")]
    public void DependenciasDoFator_DadoDerivadoTrazOsCamposDaDerivacao()
    {
        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.DependenciasDoFator(
            Configuracao(derivaModalidade: false), Fada(OrigemEscolar.DadoEgresso));

        dependencias.Dados.Should().Contain([OrigemEscolar.DadoOndeCursou, OrigemEscolar.DadoFormaDeConclusao]);
        dependencias.Dados.Should().NotContain(OrigemEscolar.DadoEgresso, "o derivado não é perguntado");
    }

    [Fact(DisplayName = "O campo com os municípios do FADA entra nas dependências do Fator, com o campo que decide se ele aparece")]
    public void DependenciasDoFator_CampoDeMunicipioDoFadaEntraComOQueOExibe()
    {
        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.DependenciasDoFator(
            Configuracao(derivaModalidade: false, municipioDoFada: true), Fada(dadoElegibilidade: null));

        dependencias.Dados.Should().BeEquivalentTo([MunicipioDoFada, PedeOFator]);
    }

    [Fact(DisplayName = "O campo com os municípios do FADA dentro de um grupo repetível entra como GRUPO.DADO, com o grupo e o que o exibe")]
    public void DependenciasDoFator_CampoDeMunicipioNoGrupoEntraComoMembro()
    {
        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.DependenciasDoFator(
            Configuracao(derivaModalidade: false, municipioDoFada: false, municipioNoGrupo: true), Fada(dadoElegibilidade: null));

        dependencias.Dados.Should().BeEquivalentTo([$"{GrupoDeMunicipios}.{MunicipioDoFada}", PedeOFator]);
        dependencias.Grupos.Should().Equal([GrupoDeMunicipios]);
    }

    [Fact(DisplayName = "Processo sem FADA não tem Fator: as dependências são vazias")]
    public void DependenciasDoFator_SemFada_Vazias()
    {
        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.DependenciasDoFator(
            Configuracao(derivaModalidade: true, municipioDoFada: true), fada: null);

        dependencias.Dados.Should().BeEmpty();
        dependencias.Grupos.Should().BeEmpty();
    }

    private static ResultadoDaAvaliacaoDaInscricao Avaliar(ConfiguracaoAvaliavel configuracao, Dictionary<string, JsonElement> respostas)
    {
        Kernel.Results.Result<ResultadoDaAvaliacaoDaInscricao> resultado = AvaliacaoDaInscricao.Avaliar(
            configuracao,
            new EntradaDaAvaliacaoDaInscricao(
                respostas,
                new Dictionary<string, IReadOnlyList<OcorrenciaRespondida>>(StringComparer.Ordinal),
                new Dictionary<string, DadoResolvido>(StringComparer.Ordinal),
                new HashSet<string>(StringComparer.Ordinal),
                Envio: null, Apresentacoes: EntradaDaAvaliacaoDaInscricao.SemApresentacoes));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    private static Dictionary<string, JsonElement> Respostas(string? ondeCursou, bool pcd, bool ep, bool ppi, bool q, bool renda)
    {
        Dictionary<string, JsonElement> respostas = new(StringComparer.Ordinal)
        {
            ["CONCORRER_PCD"] = JsonSerializer.SerializeToElement(pcd),
            ["CONCORRER_EP"] = JsonSerializer.SerializeToElement(ep),
            ["CONCORRER_PPI"] = JsonSerializer.SerializeToElement(ppi),
            ["CONCORRER_Q"] = JsonSerializer.SerializeToElement(q),
            ["CONCORRER_RENDA"] = JsonSerializer.SerializeToElement(renda),
        };
        if (ondeCursou is not null)
        {
            AdicionarOrigemEscolar(respostas, ondeCursou);
        }

        return respostas;
    }

    private static void AdicionarOrigemEscolar(Dictionary<string, JsonElement> respostas, string ondeCursou)
    {
        respostas[OrigemEscolar.DadoFormaDeConclusao] = JsonSerializer.SerializeToElement(OrigemEscolar.Regular);
        respostas[OrigemEscolar.DadoOndeCursou] = JsonSerializer.SerializeToElement(ondeCursou);
    }

    private const string BaixaRenda = "BAIXA_RENDA";
    private const string PedeOFator = "PEDE_O_FATOR";
    private const string MunicipioDoFada = "MUNICIPIO_DO_FADA";
    private const string GrupoDeMunicipios = "GRUPO_MUNICIPIOS";

    private static ConfiguracaoDoFada Fada(string? dadoElegibilidade) =>
        ConfiguracaoDoFada.Criar(ReferenciaRegra.De(RegraDoFada.Multiplicativo.Codigo(), "v1", new string('e', 64)), 1.20m, null, dadoElegibilidade, new BaseLegalCongelada(Guid.CreateVersion7(), "PORTARIA_UNIFESSPA_NO_2514_2023", "PORTARIA", "Portaria de teste", "Inclusão regional", [("1504208", "Marabá", "PA")])).Value!;

    private static ConfiguracaoAvaliavel Configuracao(bool derivaModalidade, bool rendaSoParaBaixaRenda = false, bool municipioDoFada = false, bool municipioNoGrupo = false)
    {
        string[] perguntas = PerguntasDa(rendaSoParaBaixaRenda, municipioDoFada, municipioNoGrupo);
        ModalidadeSelecionada[] ofertadas = [.. Ofertadas()];
        List<DerivacaoDoDado> derivacoes = DerivacoesDa(derivaModalidade, ofertadas);
        DefinicaoFormulario definicao = municipioNoGrupo
            ? DefinicaoComGrupoDeMunicipios(perguntas, derivacoes)
            : DefinicaoDasPerguntas(perguntas, rendaSoParaBaixaRenda, derivacoes);
        FaseCronograma fase = LigacaoAoFormulario.FaseQueColetaAInscricao();
        FormularioProcesso inscricao = LigacaoAoFormulario.FormularioNaFase(PapelDoFormularioDeTeste.Inscricao, fase);
        GrupoColetado[] grupos = municipioNoGrupo ? [GrupoDeMunicipiosColetado().Em(inscricao)] : [];

        return new ConfiguracaoAvaliavel(
            definicao, new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal), RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada([]),
            CamposDe(perguntas, inscricao), grupos, ofertadas, [fase], [inscricao]);
    }

    private static string[] PerguntasDa(bool rendaSoParaBaixaRenda, bool municipioDoFada, bool municipioNoGrupo) =>
        [.. rendaSoParaBaixaRenda ? [BaixaRenda, .. Perguntas] : Perguntas, .. municipioDoFada ? new[] { PedeOFator, MunicipioDoFada } : municipioNoGrupo ? new[] { PedeOFator } : []];

    private static PredicadoDnf QuandoEIgualATrue(string dado) => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(1, CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;

    private static DadoColetado[] CamposDe(string[] perguntas, FormularioProcesso formulario) =>
        [.. perguntas.Select((f, ordem) => DadoColetadoDeTeste.Coletando(f, ordem)
            .ComRotulo($"Rótulo de {f}")
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComClassificacao("SENSIVEL")
            .ComOrigem(f == MunicipioDoFada ? OrigemValoresColeta.MunicipiosDoFada : OrigemValoresColeta.Catalogo)
            .NaSecao(Secao)
            .Construir()
            .Em(formulario))];

    /// <summary>
    /// Com a modalidade derivada, a oferta tem cota da lei e as derivações efetivas já trazem o egresso pela
    /// regra do sistema.
    /// </summary>
    private static List<DerivacaoDoDado> DerivacoesDa(bool derivaModalidade, ModalidadeSelecionada[] ofertadas) =>
        derivaModalidade
            ? [.. DerivacoesDaOferta.Efetivas([], ofertadas).Select(static d =>
                d.ParaDerivacaoDoDado([.. d.Regras.Select(static r => r.Contribui).OfType<string>()]).Value!)]
            : [DerivacaoDoDado.CriarBooleana(OrigemEscolar.DadoEgresso, OrigemEscolar.RegrasDoEgresso, OrigemEscolar.DependenciasDoEgresso).Value!];

    private static DefinicaoFormulario DefinicaoDasPerguntas(string[] perguntas, bool rendaSoParaBaixaRenda, List<DerivacaoDoDado> derivacoes) => new(
        [new DefinicaoPagina(Pagina, null, [.. perguntas.Select(f => new DefinicaoItem(f, ExibicaoDe(f, rendaSoParaBaixaRenda), Obrigatoriedade.Sempre, []))])],
        [],
        derivacoes);

    private static PredicadoDnf? ExibicaoDe(string pergunta, bool rendaSoParaBaixaRenda)
    {
        if (rendaSoParaBaixaRenda && pergunta == "CONCORRER_RENDA")
        {
            return QuandoEIgualATrue(BaixaRenda);
        }

        return pergunta == MunicipioDoFada ? QuandoEIgualATrue(PedeOFator) : null;
    }

    private static DefinicaoFormulario DefinicaoComGrupoDeMunicipios(string[] perguntas, List<DerivacaoDoDado> derivacoes) => new(
        [new DefinicaoPagina(Pagina, null, [.. perguntas.Select(f => new DefinicaoItem(f, null, Obrigatoriedade.Sempre, []))],
            [new DefinicaoGrupo(GrupoDeMunicipios, QuandoEIgualATrue(PedeOFator), Obrigatoriedade.Sempre, 0, 3,
                [new DefinicaoItem(MunicipioDoFada, null, Obrigatoriedade.Sempre, [])], incluiCandidato: false)])],
        [],
        derivacoes);

    private static GrupoColetado GrupoDeMunicipiosColetado() => GrupoColetadoDeTeste.Agrupando(GrupoDeMunicipios, 1)
        .NaSecao(Secao)
        .ComRotulo("Municípios")
        .ComOcorrencias(0, 3)
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ComCampos(DadoColetadoDeTeste.Coletando(MunicipioDoFada, 0)
            .ComRotulo("Município")
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComClassificacao("SENSIVEL")
            .ComOrigem(OrigemValoresColeta.MunicipiosDoFada)
            .Construir())
        .Construir();

    /// <summary>
    /// As modalidades da Lei de Cotas, com regras no molde das do cadastro: cada cota exige a opção
    /// pelas cotas e, na dimensão dela, a opção por concorrer; a de renda exige também a renda.
    /// </summary>
    private static IEnumerable<ModalidadeSelecionada> Ofertadas()
    {
        (string, bool) optou = (OpcaoPelasCotasDaLei.Dado, true);
        yield return Modalidade("AC", NaturezaLegalModalidade.Ampla);
        yield return Modalidade("AC_PCD", NaturezaLegalModalidade.AcaoAfirmativa, ("CONCORRER_PCD", true));
        foreach ((string sufixo, string? opcao) in new[] { ("EP", (string?)null), ("PPI", "CONCORRER_PPI"), ("Q", "CONCORRER_Q"), ("PCD", "CONCORRER_PCD") })
        {
            (string, bool)[] atomos = opcao is null ? [optou] : [optou, (opcao, true)];
            yield return Modalidade($"LI_{sufixo}", NaturezaLegalModalidade.CotaReservada, atomos);
            yield return Modalidade($"LB_{sufixo}", NaturezaLegalModalidade.CotaReservada, [.. atomos, ("CONCORRER_RENDA", true)]);
        }
    }

    private static ModalidadeSelecionada Modalidade(string codigo, NaturezaLegalModalidade natureza, params (string Dado, bool Valor)[] atomos) =>
        ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(codigo, natureza, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with
        {
            Descricao = $"Nome de {codigo}",
            RegraRemanejamento = natureza == NaturezaLegalModalidade.CotaReservada ? RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento : null,
            RegraDeAplicabilidade = PredicadoDnf.CriarDeCondicoesAgrupadas([.. atomos.Select(static a => (0, CondicaoDnf.Criar(
                a.Dado, Operador.Igual, JsonSerializer.SerializeToElement(a.Valor)).Value!))]).Value!
        }).Value!;
}
