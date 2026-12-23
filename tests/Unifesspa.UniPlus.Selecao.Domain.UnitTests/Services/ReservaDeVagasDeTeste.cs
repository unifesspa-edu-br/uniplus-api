namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A configuração de teste com a reserva de vagas da Lei de Cotas: as perguntas da opção pelas cotas e da origem escolar, as
/// modalidades ofertadas com as regras de aplicabilidade e, quando pedido, a derivação da modalidade, o campo condicionado à
/// baixa renda, o município do FADA e a data de nascimento.
/// </summary>
internal static class ReservaDeVagasDeTeste
{
    internal const string Secao = "RESERVA";
    internal static readonly string Pagina = DefinicaoDoProcesso.CodigoDaPagina(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), Secao);

    internal static readonly string[] Perguntas =
    [
        OrigemEscolar.DadoOndeCursou, OrigemEscolar.DadoFormaDeConclusao,
        "CONCORRER_PCD", "CONCORRER_EP", "CONCORRER_PPI", "CONCORRER_Q", "CONCORRER_RENDA",
    ];

    internal static Dictionary<string, JsonElement> Respostas(string? ondeCursou, bool pcd, bool ep, bool ppi, bool q, bool renda)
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

    internal const string BaixaRenda = "BAIXA_RENDA";
    internal const string PedeOFator = "PEDE_O_FATOR";
    internal const string MunicipioDoFada = "MUNICIPIO_DO_FADA";
    internal const string GrupoDeMunicipios = "GRUPO_MUNICIPIOS";

    internal const string DataDeNascimento = "DATA_NASCIMENTO";

    /// <param name="modalidades">Só as modalidades ofertadas com estes códigos; nulo, todas.</param>
    internal static ConfiguracaoAvaliavel Configuracao(bool derivaModalidade, bool rendaSoParaBaixaRenda = false, bool municipioDoFada = false, bool municipioNoGrupo = false,
        IReadOnlySet<string>? modalidades = null, bool comDataDeNascimento = false)
    {
        string[] perguntas = [.. PerguntasDa(rendaSoParaBaixaRenda, municipioDoFada, municipioNoGrupo), .. comDataDeNascimento ? [DataDeNascimento] : Array.Empty<string>()];
        ModalidadeSelecionada[] ofertadas = [.. Ofertadas().Where(m => modalidades?.Contains(m.Codigo) ?? true)];
        List<DerivacaoDoDado> derivacoes = DerivacoesDa(derivaModalidade, ofertadas);
        DefinicaoFormulario definicao = DefinicaoDa(perguntas, rendaSoParaBaixaRenda, municipioNoGrupo, derivacoes);
        FaseCronograma fase = LigacaoAoFormulario.FaseQueColetaAInscricao();
        FormularioProcesso inscricao = LigacaoAoFormulario.FormularioNaFase(PapelDoFormularioDeTeste.Inscricao, fase);

        return new ConfiguracaoAvaliavel(
            definicao, new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal), RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada([]),
            CamposDe(perguntas, inscricao), municipioNoGrupo ? [GrupoDeMunicipiosColetado().Em(inscricao)] : [], ofertadas, [fase], [inscricao])
        {
            FormulariosDeRecurso = new HashSet<CodigoDoFormulario>(),
            FormulariosAvaliados = [inscricao],
        };
    }

    private static DefinicaoFormulario DefinicaoDa(
        string[] perguntas, bool rendaSoParaBaixaRenda, bool municipioNoGrupo, List<DerivacaoDoDado> derivacoes) => municipioNoGrupo
            ? DefinicaoComGrupoDeMunicipios(perguntas, derivacoes)
            : DefinicaoDasPerguntas(perguntas, rendaSoParaBaixaRenda, derivacoes);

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
