namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using System.Text.Json;

using Entities;

using Enums;

using Errors;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// As derivações que a oferta de vagas define, e que o processo não configura: a modalidade do
/// candidato, a união das regras de aplicabilidade das modalidades ofertadas (UNI-REQ-0076,
/// ADR-0144), e a opção pelas cotas da lei, da qual essas regras dependem.
/// </summary>
/// <remarks>
/// <para>
/// Com cota da lei ofertada, a opção é derivada pela regra padrão, de quem é egresso de escola pública
/// e optou pelas vagas de escola pública, sempre que uma regra a cita; o egresso, quando o processo
/// não o configura, vem pela regra do sistema. Sem cota da lei ofertada,
/// ninguém optou por ela: a regra de cada modalidade é lida com a opção valendo falso. A cláusula que exige a opção não vale para ninguém, e a condição que a recusa vale
/// para todos. A modalidade cujas cláusulas exigem todas a opção não é derivada.
/// </para>
/// <para>
/// A modalidade não é gravada à parte: ela é projeção das modalidades ofertadas, e gravá-la seria
/// guardar de novo o que a oferta já diz.
/// </para>
/// </remarks>
public static class DerivacoesDaOferta
{
    /// <summary>A recusa de configurar no processo um dado que a oferta deriva.</summary>
    public static DomainError RecusaDeConfiguracao() => new(
        ProcessoSeletivoErrorCodes.DerivacaoDaOferta,
        "O dado é derivado das modalidades que o processo oferta, e não se configura no processo.");

    /// <summary>
    /// A distribuição de vagas que vale para quem escolheu uma ou mais ofertas de curso — a 1ª e a 2ª
    /// opção da inscrição: a união das distribuições das ofertas escolhidas, cada uma com as modalidades,
    /// a regra e as derivações dela. Sem oferta escolhida, ou com escolhas que a distribuição não
    /// conhece, valem todas as distribuições: o candidato ainda não escolheu, e o que se mostra é o que
    /// pode vir a valer — o envio exige a oferta. Num processo de uma oferta só, a escolha não muda nada.
    /// </summary>
    public static IReadOnlyList<ConfiguracaoDistribuicaoVagas> DistribuicaoDasOfertas(
        IEnumerable<ConfiguracaoDistribuicaoVagas> distribuicao, IReadOnlyCollection<Guid> ofertasDeCurso)
    {
        ArgumentNullException.ThrowIfNull(distribuicao);
        ArgumentNullException.ThrowIfNull(ofertasDeCurso);

        List<ConfiguracaoDistribuicaoVagas> todas = [.. distribuicao];
        List<ConfiguracaoDistribuicaoVagas> dasOfertas = [.. todas.Where(d => ofertasDeCurso.Contains(d.OfertaCursoOrigemId))];
        return dasOfertas.Count > 0 ? dasOfertas : todas;
    }

    /// <summary>
    /// Se as duas ofertas têm as mesmas modalidades para quem concorre: os mesmos códigos, cada um com a mesma natureza
    /// legal e a mesma regra de aplicabilidade, em qualquer ordem. É tudo o que as derivações leem da modalidade: o nome,
    /// a descrição e a quantidade de vagas não mudam os dados do candidato, e podem ser diferentes.
    /// </summary>
    public static bool TemAsMesmasModalidades(ConfiguracaoDistribuicaoVagas uma, ConfiguracaoDistribuicaoVagas outra)
    {
        ArgumentNullException.ThrowIfNull(uma);
        ArgumentNullException.ThrowIfNull(outra);

        return uma.Modalidades.Count == outra.Modalidades.Count
            && NaOrdemDoCodigo(uma).Zip(NaOrdemDoCodigo(outra)).All(static par => ValemParaOsMesmos(par.First, par.Second));
    }

    private static IEnumerable<ModalidadeSelecionada> NaOrdemDoCodigo(ConfiguracaoDistribuicaoVagas oferta) =>
        oferta.Modalidades.OrderBy(static m => m.Codigo, StringComparer.Ordinal);

    private static bool ValemParaOsMesmos(ModalidadeSelecionada uma, ModalidadeSelecionada outra) =>
        string.Equals(uma.Codigo, outra.Codigo, StringComparison.Ordinal)
        && uma.NaturezaLegal == outra.NaturezaLegal
        && uma.RegraDeAplicabilidade.MesmoConteudo(outra.RegraDeAplicabilidade);

    /// <summary>
    /// As derivações efetivas: as que o processo configura e, havendo modalidade ofertada, as da
    /// oferta.
    /// </summary>
    public static IReadOnlyList<ConfiguracaoDerivacaoDado> Efetivas(
        IEnumerable<ConfiguracaoDerivacaoDado> configuradas,
        IEnumerable<ConfiguracaoDistribuicaoVagas> distribuicao)
    {
        ArgumentNullException.ThrowIfNull(distribuicao);
        return Efetivas(configuradas, distribuicao.SelectMany(static d => d.Modalidades));
    }

    /// <summary>As derivações efetivas a partir das modalidades ofertadas, de todas as ofertas.</summary>
    public static IReadOnlyList<ConfiguracaoDerivacaoDado> Efetivas(
        IEnumerable<ConfiguracaoDerivacaoDado> configuradas,
        IEnumerable<ModalidadeSelecionada> modalidades)
    {
        ArgumentNullException.ThrowIfNull(configuradas);
        ArgumentNullException.ThrowIfNull(modalidades);

        List<ConfiguracaoDerivacaoDado> efetivas = [.. configuradas];
        AcrescentarDerivacoesDaOferta(efetivas, [.. modalidades]);
        return efetivas;
    }

    private static void AcrescentarDerivacoesDaOferta(List<ConfiguracaoDerivacaoDado> efetivas, List<ModalidadeSelecionada> ofertadas)
    {
        List<(string? Contribui, PredicadoDnf Quando)> regras =
            [.. RegrasNaOferta(ofertadas).Select(static r => ((string?)r.Modalidade.Codigo, r.Regra))];
        if (regras.Count == 0)
        {
            return;
        }

        if (OfertaCotaDaLei(ofertadas) && regras.Exists(static r => r.Quando.DadosCitados.Contains(OpcaoPelasCotasDaLei.Dado)))
        {
            AcrescentarDerivacoesDaOpcao(efetivas);
        }

        efetivas.Add(Derivacao(ModalidadeDoCandidato.Dado, regras));
    }

    private static void AcrescentarDerivacoesDaOpcao(List<ConfiguracaoDerivacaoDado> efetivas)
    {
        efetivas.Add(Derivacao(OpcaoPelasCotasDaLei.Dado, [.. OpcaoPelasCotasDaLei.RegrasDaOpcao.Select(static r => (r.Contribui, r.Quando))]));

        // A opção depende do egresso de escola pública. A regra dele é a do sistema, fixa no código
        // e igual à padrão do catálogo, por isso vale sem cópia quando o processo não configura
        // outra. A que o processo configura, vinda do modelo ou do operador, prevalece.
        if (!efetivas.Exists(static d => string.Equals(d.CodigoDado, OrigemEscolar.DadoEgresso, StringComparison.Ordinal)))
        {
            efetivas.Add(Derivacao(OrigemEscolar.DadoEgresso, [.. OrigemEscolar.RegrasDoEgresso.Select(static r => (r.Contribui, r.Quando))]));
        }
    }

    private static bool OfertaCotaDaLei(IEnumerable<ModalidadeSelecionada> ofertadas) =>
        ofertadas.Any(static m => m.NaturezaLegal == NaturezaLegalModalidade.CotaReservada);

    /// <summary>
    /// A regra de cada modalidade ofertada como ela vale na oferta — lida com a opção pelas cotas
    /// valendo falso quando nenhuma cota da lei é ofertada —, uma por código, na ordem do código. A regra
    /// é única por código no processo, conforme conferido na gravação e na publicação. A modalidade
    /// que não vale para ninguém nessa oferta fica de fora.
    /// </summary>
    public static IReadOnlyList<(ModalidadeSelecionada Modalidade, PredicadoDnf Regra)> RegrasNaOferta(IEnumerable<ModalidadeSelecionada> modalidades)
    {
        ArgumentNullException.ThrowIfNull(modalidades);

        List<ModalidadeSelecionada> ofertadas = [.. modalidades
            .DistinctBy(static m => m.Codigo, StringComparer.Ordinal)
            .OrderBy(static m => m.Codigo, StringComparer.Ordinal)];
        bool ofertaCotaDaLei = OfertaCotaDaLei(ofertadas);

        return
        [
            .. ofertadas
                .Select(m => (Modalidade: m, Regra: ofertaCotaDaLei ? m.RegraDeAplicabilidade : SemOpcaoPelasCotas(m.RegraDeAplicabilidade)))
                .Where(static par => par.Regra is not null)
                .Select(static par => (par.Modalidade, Regra: par.Regra!)),
        ];
    }

    /// <summary>
    /// A regra de uma ocorrência da modalidade como vale na oferta que a traz, lida com a opção pelas cotas
    /// valendo falso quando nenhuma cota da lei é ofertada; nula quando a modalidade não vale para ninguém.
    /// </summary>
    public static PredicadoDnf? RegraNaOferta(IEnumerable<ModalidadeSelecionada> ofertadas, ModalidadeSelecionada modalidade)
    {
        ArgumentNullException.ThrowIfNull(ofertadas);
        ArgumentNullException.ThrowIfNull(modalidade);

        return OfertaCotaDaLei(ofertadas) ? modalidade.RegraDeAplicabilidade : SemOpcaoPelasCotas(modalidade.RegraDeAplicabilidade);
    }

    /// <summary>
    /// A regra lida com a opção pelas cotas valendo falso; nula quando nenhuma cláusula vale assim.
    /// A condição sobre a opção que não é igualdade ou diferença com booleano fica na cláusula: o
    /// processo não deriva a opção, e a publicação recusa a regra que a cita.
    /// </summary>
    private static PredicadoDnf? SemOpcaoPelasCotas(PredicadoDnf regra)
    {
        if (regra.Clausulas.Count == 0)
        {
            return regra;
        }

        List<List<CondicaoDnf>> clausulas = [.. regra.Clausulas.Select(RestantesDaClausula).OfType<List<CondicaoDnf>>()];
        return clausulas.Exists(static restantes => restantes.Count == 0) ? PredicadoDnf.SemClausula : Reagrupar(clausulas);
    }

    private static PredicadoDnf? Reagrupar(List<List<CondicaoDnf>> clausulas) =>
        clausulas.Count == 0
            ? null
            : PredicadoDnf.CriarDeCondicoesAgrupadas(
                [.. clausulas.SelectMany(static (restantes, indice) => restantes.Select(condicao => (indice, condicao)))]).Value!;

    /// <summary>As condições da cláusula que ainda dependem de outros dados; nulo quando a cláusula não vale com a opção falsa.</summary>
    private static List<CondicaoDnf>? RestantesDaClausula(ClausulaDnf clausula)
    {
        List<CondicaoDnf> restantes = [];
        foreach (CondicaoDnf condicao in clausula.Condicoes)
        {
            switch (ComOpcaoFalsa(condicao))
            {
                case false:
                    return null;
                case null:
                    restantes.Add(condicao);
                    break;
            }
        }

        return restantes;
    }

    /// <summary>O valor da condição sobre a opção pelas cotas valendo falso; nulo na que não é sobre ela.</summary>
    private static bool? ComOpcaoFalsa(CondicaoDnf condicao)
    {
        if (!string.Equals(condicao.Dado, OpcaoPelasCotasDaLei.Dado, StringComparison.Ordinal)
            || condicao.Valor.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return null;
        }

        bool exigeVerdadeiro = condicao.Valor.ValueKind == JsonValueKind.True;
        return condicao.Operador switch
        {
            Operador.Igual => !exigeVerdadeiro,
            Operador.Diferente => exigeVerdadeiro,
            _ => null,
        };
    }

    private static ConfiguracaoDerivacaoDado Derivacao(string codigoDado, IReadOnlyList<(string? Contribui, PredicadoDnf Quando)> regras) =>
        ConfiguracaoDerivacaoDado.Criar(
            codigoDado,
            [.. regras.Select(static (regra, ordem) => RegraDerivacaoConfigurada.Criar(
                ordem,
                regra.Contribui,
                [.. regra.Quando.Clausulas.SelectMany(static (clausula, indice) => clausula.Condicoes.Select(c =>
                    CondicaoRegraDerivacao.Criar(indice, c.Dado, c.Operador, c.Valor).Value!))]).Value!)]).Value!;
}
