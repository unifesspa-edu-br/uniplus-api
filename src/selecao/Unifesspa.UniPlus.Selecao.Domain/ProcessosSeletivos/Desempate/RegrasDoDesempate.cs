namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Desempate;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Classificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class RegrasDoDesempate
{
    /// <summary>
    /// Teto de critérios de desempate aceitos numa definição: acima dele a lista é recusada
    /// inteira, sem um erro por critério — uma entrada pequena não pode gerar resposta
    /// desproporcional. Uma ordem de desempate de edital tem poucos critérios.
    /// </summary>
    public const int CriteriosDesempateMaximo = 20;

    internal static Result ConferirSubstituicao(ConfiguracaoDeclarada configuracao, IReadOnlyList<CriterioDesempate> criterios)
    {
        List<FieldError> erros = ConferirCriteriosDesempate(configuracao, [.. criterios.Select(CriterioDesempateInformado.De)]);
        return erros.Count > 0
            ? Result.ValidationFailure(AnexarAreasAceitasDoDesempate(configuracao, erros))
            : Result.Success();
    }

    /// <summary>
    /// A quantidade de critérios não depende do catálogo de regras: existe separada para quem
    /// recebe a lista recusá-la acima do teto antes de consultar o <c>regras_do_catalogo</c> e
    /// antes de conferir item a item.
    /// </summary>
    public static List<FieldError> ConferirQuantidadeDeCriteriosDesempate(int quantidade)
    {
        List<FieldError> erros = [];

        if (quantidade > CriteriosDesempateMaximo)
        {
            erros.Add(new("criterios", new DomainError(
                ProcessoSeletivoErrorCodes.CriteriosDesempateEmExcesso,
                $"A ordem de desempate admite no máximo {CriteriosDesempateMaximo} critérios. Reduza a lista e envie de novo.")));
        }

        return erros;
    }

    /// <summary>
    /// O campo de um critério de desempate no comando que define a ordem de desempate. Quem recusa
    /// nomeia o campo do critério (<c>ordem</c>, <c>regraCodigo</c> ou um parâmetro, como
    /// <c>etapaRef</c> e <c>areas[1]</c>), e o caminho sai no lugar em que o comando o recebe:
    /// <c>ordem</c> no critério, <c>regra.codigo</c> na referência da regra e o restante em <c>parametros</c>.
    /// </summary>
    public static FieldError CampoDoCriterioDesempate(int indice, FieldError causa)
    {
        ArgumentNullException.ThrowIfNull(causa);
        return causa.Field switch
        {
            null or "ordem" => causa.NoCaminhoDoItem($"criterios[{indice}]"),
            "regraCodigo" => (causa with { Field = "regra.codigo" }).NoCaminhoDoItem($"criterios[{indice}]"),
            _ => causa.NoCaminhoDoItem($"criterios[{indice}].parametros"),
        };
    }

    /// <summary>
    /// As invariantes que um critério de desempate só cumpre diante do processo — ordem única,
    /// <c>etapa_ref</c> existente e área do ENEM presente no quadro de pesos por área
    /// da classificação —, acumuladas (ADR-0125), cada uma no campo do item:
    /// <c>criterios[i].ordem</c>, <c>criterios[i].parametros.etapaRef</c>, <c>criterios[i].parametros.areas[j]</c> e
    /// <c>criterios[i].regra.codigo</c> quando a classificação não tem quadro.
    /// </summary>
    /// <param name="criterios">
    /// Na posição que cada critério ocupa no comando, inclusive a do critério que o próprio
    /// <see cref="CriterioDesempate"/> recusou: a ordem vem sempre do comando, e os parâmetros, quando
    /// foi possível montá-los. Assim a ordem duplicada e a área fora do quadro saem junto com a
    /// recusa do item, e não só na tentativa seguinte.
    /// </param>
    public static List<FieldError> ConferirCriteriosDesempate(ConfiguracaoDeclarada configuracao, IReadOnlyList<CriterioDesempateInformado> criterios)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(criterios);

        List<FieldError> excesso = ConferirQuantidadeDeCriteriosDesempate(criterios.Count);

        return excesso.Count > 0
            ? excesso
            : [.. OrdensRepetidas(criterios), .. EtapasCitadasInexistentes(criterios, configuracao.Avaliacao.Etapas), .. RecusasDasAreasCitadas(criterios, configuracao.Avaliacao.Classificacao)];
    }

    // Uma recusa por critério que repete uma ordem já vista, da segunda ocorrência em diante.
    private static IEnumerable<FieldError> OrdensRepetidas(IReadOnlyList<CriterioDesempateInformado> criterios) =>
        criterios
            .Select(static (criterio, indice) => (criterio, indice))
            .GroupBy(static par => par.criterio.Ordem)
            .SelectMany(static grupo => grupo.Skip(1))
            .OrderBy(static par => par.indice)
            .Select(static par => CampoDoCriterioDesempate(par.indice, new FieldError("ordem", new DomainError(
                "ProcessoSeletivo.OrdemDesempateDuplicada",
                "Cada critério de desempate deve ter uma ordem única dentro do processo."))));

    private static IEnumerable<FieldError> EtapasCitadasInexistentes(IReadOnlyList<CriterioDesempateInformado> criterios, IEnumerable<EtapaProcesso> etapas) =>
        criterios
            .Select(static (criterio, indice) => (criterio, indice))
            .Where(par => par.criterio.EtapaCitada is { } etapa && !etapas.Any(e => e.Id == etapa))
            .Select(static par => CampoDoCriterioDesempate(par.indice, new FieldError(
                "etapaRef", ReferenciaAEtapaInexistente.PeloDesempate(par.criterio.Ordem, par.criterio.EtapaCitada!.Value))));

    // Sem classificação, a coerência com o quadro fica para quando ela for gravada.
    private static List<FieldError> RecusasDasAreasCitadas(IReadOnlyList<CriterioDesempateInformado> criterios, ConfiguracaoClassificacao? classificacao) =>
        ConverterViolacoesEmRecusas(
            [.. AreasCitadasPorOutroCriterio(criterios), .. ConferirDesempatePorAreaContraOQuadro(criterios, classificacao)], classificacao);

    // Uma área repetida e fora do quadro recebe a recusa do quadro, que informa as áreas aceitas.
    internal static List<FieldError> ConverterViolacoesEmRecusas(IReadOnlyList<ViolacaoDoDesempatePorArea> violacoes, ConfiguracaoClassificacao? classificacao) =>
        AnexarAreasAceitas(violacoes
            .Where(v => v.Erro.Code != DesempatePorAreaEnemErrorCodes.AreaCitadaPorOutroCriterio ||
                !violacoes.Any(q => q.Erro.Code == DesempatePorAreaEnemErrorCodes.ForaDoQuadro &&
                    q.IndiceCriterio == v.IndiceCriterio && q.IndiceArea == v.IndiceArea))
            .Select(static v => CampoDoCriterioDesempate(v.IndiceCriterio, new FieldError(
                v.IndiceArea is { } indice ? $"areas[{indice}]" : "regraCodigo", v.Erro))), classificacao);

    /// <summary>
    /// Uma violação da coerência entre o desempate por área do ENEM e o quadro de pesos por
    /// área da classificação. Os índices são posições na lista de critérios e na ordem de
    /// áreas do critério, para que cada caminho de gravação monte o campo no formato do próprio
    /// comando.
    /// </summary>
    /// <param name="IndiceArea"><see langword="null"/> quando a violação é do critério inteiro.</param>
    internal readonly record struct ViolacaoDoDesempatePorArea(int IndiceCriterio, int Ordem, int? IndiceArea, DomainError Erro);

    /// <summary>
    /// O critério de desempate por área do ENEM cita áreas pelo código, e a única fonte de
    /// área no processo é o quadro de pesos por área congelado na classificação. Por isso ele
    /// exige classificação baseada em ENEM que tenha congelado esse quadro, e cada área citada
    /// tem de existir em todos os grupos do quadro, para que nenhum candidato fique sem a nota
    /// que o desempate compara. Acumula todas as violações, de todos os critérios (ADR-0125).
    /// </summary>
    /// <param name="classificacao">
    /// <see langword="null"/> enquanto a classificação não foi gravada — aí a coerência com
    /// ela ainda não é conferível, e fica para quando for.
    /// </param>
    internal static List<ViolacaoDoDesempatePorArea> ConferirDesempatePorAreaContraOQuadro(
        IReadOnlyList<CriterioDesempateInformado> criterios,
        ConfiguracaoClassificacao? classificacao)
    {
        if (classificacao is null || !criterios.Any(static c => c.ComparaAreaDoEnem))
        {
            return [];
        }

        return classificacao.TemQuadroPesoAreaEnem
            ? AreasForaDoQuadro(criterios, AreasAceitasNoDesempate(classificacao))
            : CriteriosSemQuadro(criterios);
    }

    private static List<ViolacaoDoDesempatePorArea> AreasForaDoQuadro(IReadOnlyList<CriterioDesempateInformado> criterios, HashSet<string> aceitas) =>
    [
        .. criterios.SelectMany((criterio, indice) => criterio.AreasCitadas
            .Where(area => !aceitas.Contains(area.Codigo))
            .Select(area => new ViolacaoDoDesempatePorArea(indice, criterio.Ordem, area.IndiceArea, new DomainError(
                DesempatePorAreaEnemErrorCodes.ForaDoQuadro,
                $"Uma área citada pelo critério de desempate na ordem {criterio.Ordem} não está em todos os grupos do quadro de pesos por área da classificação.")))),
    ];

    private static List<ViolacaoDoDesempatePorArea> CriteriosSemQuadro(IReadOnlyList<CriterioDesempateInformado> criterios) =>
    [
        .. criterios
            .Select(static (criterio, indice) => (criterio, indice))
            .Where(static par => par.criterio.ComparaAreaDoEnem)
            .Select(static par => new ViolacaoDoDesempatePorArea(par.indice, par.criterio.Ordem, null, new DomainError(
                DesempatePorAreaEnemErrorCodes.SemQuadro,
                $"O critério de desempate na ordem {par.criterio.Ordem} compara a nota por área do ENEM e exige classificação baseada em ENEM, calculada pela média ponderada, com o quadro de pesos por área congelado."))),
    ];

    /// <summary>
    /// Cada área é citada por um critério de desempate só: depois do primeiro que a compara,
    /// o empate que chega a outro já tem a mesma nota nela, e a segunda citação nunca desempata.
    /// "Primeiro" é pela ordem do desempate, não pela posição na lista, que o comando não
    /// garante; o índice na lista continua dando o campo da recusa.
    /// </summary>
    internal static List<ViolacaoDoDesempatePorArea> AreasCitadasPorOutroCriterio(IReadOnlyList<CriterioDesempateInformado> criterios)
    {
        List<ViolacaoDoDesempatePorArea> violacoes = [];
        Dictionary<string, int> ordemDaPrimeira = new(StringComparer.Ordinal);
        foreach (CitacaoDeArea citacao in CitacaoDeArea.NaOrdemDoDesempate(criterios))
        {
            if (!ordemDaPrimeira.TryAdd(citacao.Codigo, citacao.Ordem))
            {
                violacoes.Add(CitacaoRepetida(citacao, ordemDaPrimeira[citacao.Codigo]));
            }
        }

        return violacoes;
    }

    private static ViolacaoDoDesempatePorArea CitacaoRepetida(CitacaoDeArea citacao, int ordemAnterior) =>
        new(citacao.IndiceCriterio, citacao.Ordem, citacao.IndiceArea, new DomainError(
            DesempatePorAreaEnemErrorCodes.AreaCitadaPorOutroCriterio,
            $"Uma área do critério de desempate na ordem {citacao.Ordem} já é comparada pelo critério na ordem {ordemAnterior}, e cada área é citada por um critério só."));

    internal static HashSet<string> AreasAceitasNoDesempate(ConfiguracaoClassificacao classificacao) =>
        ConferenciasDoQuadroDePesosPorArea.AreasEmTodosOsGrupos(classificacao.QuadroPesoAreaEnem);

    /// <summary>
    /// Toda área recusada — pela forma ou por estar fora do quadro — deixa o operador sem saber
    /// o que pode citar. A lista das aceitas, com o rótulo, vai na primeira dessas recusas, e só
    /// nela: repeti-la em cada uma faria a resposta crescer com o produto de critérios por
    /// áreas. Sem quadro não há lista a dar.
    /// </summary>
    internal static List<FieldError> AnexarAreasAceitas(IEnumerable<FieldError> erros, ConfiguracaoClassificacao? classificacao)
    {
        List<FieldError> lista = RemoverAreasAceitas(erros, classificacao);
        int primeira = lista.FindIndex(static e =>
            e.Error.Code is DesempatePorAreaEnemErrorCodes.AreaInvalida or DesempatePorAreaEnemErrorCodes.ForaDoQuadro);
        if (primeira >= 0)
        {
            lista[primeira] = lista[primeira] with { Error = ComAreasAceitas(lista[primeira].Error, classificacao) };
        }

        return lista;
    }

    // A lista completa pode reunir recusas já preparadas com erros de formato anteriores.
    private static List<FieldError> RemoverAreasAceitas(IEnumerable<FieldError> erros, ConfiguracaoClassificacao? classificacao)
    {
        if (classificacao is not { TemQuadroPesoAreaEnem: true }) return [.. erros];
        string sufixo = $" Áreas aceitas: {ConferenciasDoQuadroDePesosPorArea.ListarAreas(classificacao.QuadroPesoAreaEnem, AreasAceitasNoDesempate(classificacao))}.";
        return [.. erros.Select(e => e.Error.Message.EndsWith(sufixo, StringComparison.Ordinal)
            ? e with { Error = e.Error with { Message = e.Error.Message[..^sufixo.Length] } } : e)];
    }

    /// <summary>
    /// Anexa a lista de áreas aceitas às recusas de área do desempate — as da criação de cada
    /// critério e as da conferência contra o processo — já reunidas por quem as acumulou.
    /// </summary>
    public static List<FieldError> AnexarAreasAceitasDoDesempate(ConfiguracaoDeclarada configuracao, IEnumerable<FieldError> erros)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return AnexarAreasAceitas(erros, configuracao.Avaliacao.Classificacao);
    }

    internal static DomainError ComAreasAceitas(DomainError erro, ConfiguracaoClassificacao? classificacao) =>
        classificacao is not null && classificacao.TemQuadroPesoAreaEnem
            ? erro with { Message = $"{erro.Message} Áreas aceitas: {ConferenciasDoQuadroDePesosPorArea.ListarAreas(classificacao.QuadroPesoAreaEnem, AreasAceitasNoDesempate(classificacao))}." }
            : erro;

    /// <summary>
    /// As violações do desempate por área que o painel e a publicação apresentam, na
    /// ordem da publicação. Sob a média pelos pesos por área, a recusa por falta de quadro só
    /// surge sem quadro, que é pendência da resolução
    /// (<see cref="ItensEstruturaisDeConformidade.ItensDaMediaPelosPesosPorAreaDoEnem"/>): repeti-la aqui daria duas pendências
    /// pela mesma causa, uma delas longe de onde se corrige. A gravação do desempate e a
    /// reidratação recusam pela regra inteira.
    /// </summary>
    internal static List<ViolacaoDoDesempatePorArea> ConferirDesempatePorAreaParaPublicar(ConfiguracaoDeclarada configuracao)
    {
        List<CriterioDesempateInformado> criterios = EmOrdem(configuracao.Avaliacao.CriteriosDesempate);
        IEnumerable<ViolacaoDoDesempatePorArea> contraOQuadro = ConferirDesempatePorAreaContraOQuadro(criterios, configuracao.Avaliacao.Classificacao);
        if (configuracao.Avaliacao.Classificacao is { CalculaPelosPesosPorAreaDoEnem: true })
        {
            contraOQuadro = contraOQuadro.Where(static violacao => violacao.Erro.Code != DesempatePorAreaEnemErrorCodes.SemQuadro);
        }

        return [.. AreasCitadasPorOutroCriterio(criterios), .. contraOQuadro];
    }

    internal static List<CriterioDesempateInformado> EmOrdem(IEnumerable<CriterioDesempate> criterios) =>
        [.. criterios.OrderBy(static c => c.Ordem).Select(CriterioDesempateInformado.De)];
}
