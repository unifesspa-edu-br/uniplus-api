namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Tudo o que falta nos procedimentos de recurso para o processo ser congelado, uma causa por tipo de decisão sem procedimento, nas etapas (<c>etapas[i].recursos</c>) e depois nas fases (<c>fases[i].regraRecurso</c>), em posição de entrada: toda janela de recurso, de etapa ou de fase,
/// declara procedimento para cada tipo de decisão que o lugar produz, e o que a decisão recorrida cobre fica inteiro
/// com procedimento. Sem procedimento, o recurso chegaria sem dizer como será revisado.
/// </summary>
internal static class PendenciasDosProcedimentosDeRecurso
{
    internal static IReadOnlyList<FieldError> CausasDosProcedimentosDeRecurso(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        bool processoTemNotaDoEnem = configuracao.Avaliacao.Etapas.Any(static etapa => etapa.DeclaraNotaDoEnem);
        // Sem saber se o processo usa a nota do ENEM, a área do ENEM como alvo não se recusa; a ausência continua com o valor real.
        bool enemDasFaltas = processoTemNotaDoEnem
            || EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas, configuracao.Origem, configuracao.Avaliacao.CondicoesDoPublico).UsoDaNotaDoEnemIndeterminado;
        Conferencia conferencia = new(configuracao, processoTemNotaDoEnem, enemDasFaltas);

        return [.. DasEtapas(conferencia), .. DasFases(conferencia)];
    }

    private static IEnumerable<FieldError> DasEtapas(Conferencia conferencia) =>
        conferencia.Configuracao.Avaliacao.Etapas.SelectMany((etapa, posicao) => DaEtapa(conferencia, etapa, posicao));

    // As faltas dos procedimentos de todos os recursos da etapa, na ordem do documento, e depois a cobertura dos tipos, recurso a recurso.
    private static IEnumerable<FieldError> DaEtapa(Conferencia conferencia, EtapaProcesso etapa, int posicao)
    {
        ContextoDosProcedimentosDeRecurso contexto = new(
            etapa.TiposDeDecisao.ToHashSet(), etapa.ItensDeAvaliacao.Select(static item => item.Id).ToHashSet(), conferencia.ProcessoTemNotaDoEnem);
        RecursoDaEtapa[] recursos = [.. etapa.Recursos];
        string lista = $"etapas[{posicao}].{EtapaDeclarada.ListaDosRecursos}";
        IEnumerable<(string, ProcedimentosDeRecurso)> declarados = conferencia.Configuracao.Origem.NaOrdemDeOrigem(lista, recursos.Length)
            .Select(j => ($"{lista}[{j}].{EtapaDeclarada.ListaDosProcedimentosDoRecurso}", recursos[j].Procedimentos));
        LugarDosProcedimentos lugar = new($"etapas[{posicao}]", contexto, CodigosDoProcedimentoDeRecurso.DaEtapa, lista, $"A etapa '{etapa.Nome}'");

        return FaltasEAusencias(lugar, ListasEscritas(conferencia, lugar, declarados));
    }

    private static IEnumerable<FieldError> DasFases(Conferencia conferencia) =>
        conferencia.Configuracao.Cronograma.CronogramaFases.SelectMany((fase, posicao) => DaFase(conferencia, fase, posicao));

    // A regra de recurso que a leitura recusou continua conferida pelos procedimentos escritos.
    private static IEnumerable<FieldError> DaFase(Conferencia conferencia, FaseCronograma fase, int posicao)
    {
        ContextoDosProcedimentosDeRecurso contexto = new(fase.TiposDeDecisao.ToHashSet(), new HashSet<Guid>(), conferencia.ProcessoTemNotaDoEnem);
        string lista = $"fases[{posicao}].{FaseDeclarada.ListaDosProcedimentosDeRecurso}";
        (string, ProcedimentosDeRecurso)[] declarados = fase.RegraRecurso is { } regra ? [(lista, regra.Procedimentos)] : [];
        LugarDosProcedimentos lugar = new(
            $"fases[{posicao}]", contexto, CodigosDoProcedimentoDeRecurso.DaFase, $"fases[{posicao}].{FaseDeclarada.CampoDaRegraDeRecurso}", "A fase");

        return FaltasEAusencias(lugar, ListasEscritas(conferencia, lugar, declarados));
    }

    // Primeiro as faltas de todas as listas, depois a cobertura dos tipos de cada uma, na ordem do documento.
    private static IEnumerable<FieldError> FaltasEAusencias(LugarDosProcedimentos lugar, IReadOnlyList<ListaEscrita> escritas) =>
    [
        .. escritas.SelectMany(static escrita => escrita.Faltas),
        .. escritas.SelectMany(escrita => Ausentes(escrita.Informados, lugar)).Select(erro => new FieldError(lugar.CampoDaAusencia, erro)),
    ];

    /// <summary>
    /// As listas de procedimentos de um lugar, cada uma com as faltas (coerência, tipo, alvo, regra) e os procedimentos que a cobertura
    /// lê. Os procedimentos que o documento informou, com os dados aceitos, valem sobre os declarados: incluem os que a leitura retirou,
    /// e cada recusa aponta a posição no documento. Na configuração que vem da raiz, valem os declarados, pela posição na ordem padrão.
    /// </summary>
    private static IReadOnlyList<ListaEscrita> ListasEscritas(
        Conferencia conferencia, LugarDosProcedimentos lugar, IEnumerable<(string Campo, ProcedimentosDeRecurso Procedimentos)> declarados)
    {
        ContextoDosProcedimentosDeRecurso contexto = conferencia.ContextoDasFaltas(lugar.Contexto);
        IReadOnlyList<ProcedimentosInformadosNoLugar> informados = conferencia.Configuracao.Origem.ProcedimentosInformadosEm(lugar.Nome);

        return informados.Count > 0
            ? [.. informados.Select(i => new ListaEscrita(PonteiroNoDocumento.Converter(
                ConferenciaDosProcedimentosDeRecurso.Faltas(i.Informados, contexto, lugar.Codigos, i.CampoNoDocumento), OrigemNoDocumento.Identidade), i.Informados))]
            : [.. declarados.Select(d => ListaDeclarada(d.Campo, d.Procedimentos, contexto, lugar.Codigos))];
    }

    // A lista declarada na raiz: todos os dados foram aceitos na gravação.
    private static ListaEscrita ListaDeclarada(
        string campo, ProcedimentosDeRecurso declarados, ContextoDosProcedimentosDeRecurso contexto, CodigosDoProcedimentoDeRecurso codigos)
    {
        ProcedimentoDeRecursoInformado[] aceitos = [.. declarados.Itens.Select(ProcedimentoDeRecursoInformado.Aceito)];
        return new(ConferenciaDosProcedimentosDeRecurso.Faltas(aceitos, contexto, codigos, campo), aceitos);
    }

    /// <summary>
    /// Se a leitura recusou algo de que os procedimentos de recurso dependem, numa fase ou numa etapa: o que falta neles não se pode
    /// afirmar nem negar, e o item do painel fica pendente em vez de aprovado.
    /// </summary>
    internal static bool RecusadosPelaLeitura(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return RecusadosNasFases(configuracao) || RecusadosNasEtapas(configuracao);
    }

    // A lista das fases, a regra de recurso de uma fase ou a lista dos procedimentos dela.
    private static bool RecusadosNasFases(ConfiguracaoDeclarada configuracao) =>
        configuracao.Origem.TemParteRecusadaEm(CronogramaDoProcesso.ListaDasFases)
        || Enumerable.Range(0, configuracao.Cronograma.CronogramaFases.Count).Any(posicao =>
            configuracao.Origem.TemParteRecusadaEm($"fases[{posicao}].{FaseDeclarada.CampoDaRegraDeRecurso}")
            || configuracao.Origem.TemParteRecusadaEm($"fases[{posicao}].{FaseDeclarada.ListaDosProcedimentosDeRecurso}"));

    // A lista das etapas ou a lista dos recursos de uma etapa, onde fica a recusa de um procedimento.
    private static bool RecusadosNasEtapas(ConfiguracaoDeclarada configuracao) =>
        configuracao.Origem.TemParteRecusadaEm(ListasDasEtapas.ListaDasEtapas)
        || Enumerable.Range(0, configuracao.Avaliacao.Etapas.Count).Any(posicao =>
            configuracao.Origem.TemParteRecusadaEm($"etapas[{posicao}].{EtapaDeclarada.ListaDosRecursos}"));

    /// <summary>
    /// A fase ou a etapa pela posição na ordem padrão, o que ela declara, os códigos de erro dela, o campo em que a falta de
    /// procedimento é apontada e o nome do lugar para a mensagem.
    /// </summary>
    private sealed record LugarDosProcedimentos(
        string Nome, ContextoDosProcedimentosDeRecurso Contexto, CodigosDoProcedimentoDeRecurso Codigos, string CampoDaAusencia, string Descricao);

    /// <summary>Uma lista de procedimentos escrita: as faltas dela e os procedimentos que a cobertura dos tipos lê.</summary>
    private sealed record ListaEscrita(IReadOnlyList<FieldError> Faltas, IReadOnlyList<ProcedimentoDeRecursoInformado> Informados);

    /// <summary>A configuração conferida e o uso da nota do ENEM, para a ausência e para as faltas.</summary>
    private sealed record Conferencia(ConfiguracaoDeclarada Configuracao, bool ProcessoTemNotaDoEnem, bool ProcessoTemNotaDoEnemNasFaltas)
    {
        internal ContextoDosProcedimentosDeRecurso ContextoDasFaltas(ContextoDosProcedimentosDeRecurso contexto) =>
            contexto with { ProcessoTemNotaDoEnem = ProcessoTemNotaDoEnemNasFaltas };
    }

    private static IEnumerable<DomainError> Ausentes(IReadOnlyList<ProcedimentoDeRecursoInformado> informados, LugarDosProcedimentos lugar) =>
        CoberturaDosProcedimentosDeRecurso.TiposSemProcedimento(informados, lugar.Contexto).Select(_ => new DomainError(
            lugar.Codigos.Ausente,
            $"{lugar.Descricao} tem uma decisão sem procedimento de recurso; declare como o recurso será revisado."));
}
