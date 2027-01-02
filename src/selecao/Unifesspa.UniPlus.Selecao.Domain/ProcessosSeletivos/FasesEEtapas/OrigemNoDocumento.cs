namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Onde cada parte da configuração declarada está no documento recebido. A declaração entrega cada lista na ordem oficial
/// (<see cref="Ordenacao.OrdemDaConfiguracao"/>), e quem lê o documento o recebe na ordem do autor: esta origem
/// guarda, por lista, a posição de origem de cada posição oficial, e as partes que a leitura recusou. O ponteiro de uma causa
/// aponta a posição de origem (<see cref="PonteiroNoDocumento"/>), e a tradução é feita num lugar só, na hora de montá-lo.
/// A lista se nomeia pelo caminho dela no campo da regra, com a posição oficial de cada item do caminho: <c>fases</c>,
/// <c>fases[1].bancasRequeridas</c>. A lista que a origem não guarda está na ordem do documento. A configuração já gravada
/// é a <see cref="Identidade"/>: a posição de origem é a oficial e nada foi recusado.
/// </summary>
public sealed record OrigemNoDocumento
{
    /// <summary>A origem da configuração já gravada.</summary>
    public static OrigemNoDocumento Identidade { get; } = new(new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal), []);

    private readonly IReadOnlyDictionary<string, IReadOnlyList<int>> _posicoesDeOrigem;

    private readonly IReadOnlyList<ProcedimentosInformadosNoLugar> _procedimentosInformados;

    private readonly IReadOnlyDictionary<object, int> _posicoesDasPartes;

    private readonly RegrasDeComprovacaoEnviadas _regrasEnviadas;

    private readonly PartesEnviadasSemAdocao _enviadasSemAdocao;

    private readonly int _exigenciasDeixadasDeForaSemCausaPropria;

    /// <summary>A posição de origem das posições oficiais que o documento não trouxe: o que o congelamento acrescenta à coleta.</summary>
    internal const int SemOrigem = -1;

    internal OrigemNoDocumento(IReadOnlyDictionary<string, IReadOnlyList<int>> posicoesDeOrigem, IReadOnlyList<ParteRecusada> partesRecusadas)
        : this(posicoesDeOrigem, partesRecusadas, [])
    {
    }

    private OrigemNoDocumento(
        IReadOnlyDictionary<string, IReadOnlyList<int>> posicoesDeOrigem,
        IReadOnlyList<ParteRecusada> partesRecusadas,
        IReadOnlyList<ProcedimentosInformadosNoLugar> procedimentosInformados,
        IReadOnlyDictionary<object, int>? posicoesDasPartes = null,
        RegrasDeComprovacaoEnviadas? regrasEnviadas = null,
        int exigenciasDeixadasDeForaSemCausaPropria = 0,
        PartesEnviadasSemAdocao? enviadasSemAdocao = null)
    {
        ArgumentNullException.ThrowIfNull(posicoesDeOrigem);
        ArgumentNullException.ThrowIfNull(partesRecusadas);

        _posicoesDeOrigem = posicoesDeOrigem;
        PartesRecusadas = partesRecusadas;
        _procedimentosInformados = procedimentosInformados;
        _posicoesDasPartes = posicoesDasPartes ?? new Dictionary<object, int>(ReferenceEqualityComparer.Instance);
        _regrasEnviadas = regrasEnviadas ?? RegrasDeComprovacaoEnviadas.Nenhuma;
        _enviadasSemAdocao = enviadasSemAdocao ?? PartesEnviadasSemAdocao.Nenhuma;
        _exigenciasDeixadasDeForaSemCausaPropria = exigenciasDeixadasDeForaSemCausaPropria;
    }

    /// <summary>A posição no documento de cada parte adotada da coleta (item, grupo, campo de grupo e página), por referência da entidade.</summary>
    internal IReadOnlyDictionary<object, int> PosicoesDasPartes => _posicoesDasPartes;

    /// <summary>
    /// A origem das listas da coleta e a posição de cada parte adotada, para as conferências que roda depois de a recópia refazer
    /// a coleta: a lista guarda, em cada posição oficial, a posição no documento ou <see cref="SemOrigem"/>.
    /// </summary>
    internal static OrigemNoDocumento DasPartes(
        IReadOnlyDictionary<string, IReadOnlyList<int>> listas, IReadOnlyDictionary<object, int> posicoesDasPartes) =>
        new(listas, [], [], posicoesDasPartes);

    /// <summary>
    /// A mesma origem com as listas da coleta refeitas: as listas de itens, grupos, campos e páginas dos formulários são
    /// substituídas pelas dadas; as demais, inclusive a dos termos, ficam como estão.
    /// </summary>
    internal OrigemNoDocumento ComAsListasDaColeta(IReadOnlyDictionary<string, IReadOnlyList<int>> refeitas)
    {
        ArgumentNullException.ThrowIfNull(refeitas);

        Dictionary<string, IReadOnlyList<int>> listas = _posicoesDeOrigem
            .Where(static lista => !DaColetaDoFormulario(lista.Key))
            .ToDictionary(static lista => lista.Key, static lista => lista.Value, StringComparer.Ordinal);
        foreach ((string nome, IReadOnlyList<int> posicoes) in refeitas)
        {
            listas[nome] = posicoes;
        }

        return new(listas, PartesRecusadas, _procedimentosInformados, _posicoesDasPartes, _regrasEnviadas, _exigenciasDeixadasDeForaSemCausaPropria, _enviadasSemAdocao);
    }

    private static bool DaColetaDoFormulario(string lista) =>
        lista.StartsWith("formularios[", StringComparison.Ordinal) && !lista.EndsWith(".termos", StringComparison.Ordinal);

    /// <summary>As partes que a leitura recusou, na ordem em que o documento as traz.</summary>
    public IReadOnlyList<ParteRecusada> PartesRecusadas { get; }

    /// <summary>
    /// As partes recusadas do item, pelo caminho que o item lhes dá (<c>produtos</c>, <c>bancasRequeridas</c>, <c>unidadeResponsavel</c>):
    /// o item se nomeia pelo caminho dele na lista da declaração, com a posição oficial (<c>fases[1]</c>).
    /// </summary>
    public IReadOnlySet<string> PartesRecusadasDe(string item)
    {
        ArgumentException.ThrowIfNullOrEmpty(item);

        string prefixo = item + ".";

        return PartesRecusadas
            .Where(parte => parte.Caminho.StartsWith(prefixo, StringComparison.Ordinal))
            .Select(parte => parte.Caminho[prefixo.Length..])
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// A mesma origem com mais uma parte recusada na identificação, depois das que a leitura recusou: quem confere o documento contra
    /// o que só ele conhece (como a unidade a que o rascunho pertence) recusa o campo sem repetir o texto escrito.
    /// </summary>
    /// <param name="campo">O campo da identificação, no nome que a identidade lhe dá (<see cref="IdentidadeDoProcessoDeclarada.CampoDaUnidadeAdministradora"/>).</param>
    /// <param name="causa">A causa da recusa.</param>
    public OrigemNoDocumento ComParteRecusadaNaIdentificacao(string campo, DomainError causa)
    {
        ArgumentException.ThrowIfNullOrEmpty(campo);
        ArgumentNullException.ThrowIfNull(causa);

        ParteRecusada parte = new(campo, null, 0, new FieldError(PonteiroNoDocumento.Converter(campo, Identidade), causa));

        return new(_posicoesDeOrigem, [.. PartesRecusadas, parte], _procedimentosInformados, _posicoesDasPartes, _regrasEnviadas, _exigenciasDeixadasDeForaSemCausaPropria, _enviadasSemAdocao);
    }

    /// <summary>Acrescenta uma recusa de campo de etapa lida durante a retificação.</summary>
    public OrigemNoDocumento ComCondicaoDaEtapaRecusada(int posicaoCanonica, int posicaoNoDocumento, string chave, FieldError causa) =>
        new(_posicoesDeOrigem, [.. PartesRecusadas, new ParteRecusada($"etapas[{posicaoCanonica}].condicaoDoPublico", chave, posicaoNoDocumento, causa)],
            _procedimentosInformados, _posicoesDasPartes, _regrasEnviadas, _exigenciasDeixadasDeForaSemCausaPropria, _enviadasSemAdocao);

    /// <summary>Se a leitura recusou alguma parte no caminho dado: a lista (<c>fases</c>) ou o campo (<c>fases[1].unidadeResponsavel</c>).</summary>
    public bool TemParteRecusadaEm(string caminho) =>
        PartesRecusadas.Any(parte => string.Equals(parte.Caminho, caminho, StringComparison.Ordinal));

    internal IReadOnlyList<FaseOuEtapaCitada> PartesRecusadasPorInteiro(string caminho)
    {
        (Func<int, FaseOuEtapaCitada> Citar, Func<string, FaseOuEtapaCitada> Nomear, FaseOuEtapaCitada Lista) conversao = caminho switch
        {
            "fases" => (FaseOuEtapaCitada.FaseRecusadaPorInteira, nome => FaseOuEtapaCitada.DaFase(nome), FaseOuEtapaCitada.ListaDeFasesRecusada()),
            "etapas" => (FaseOuEtapaCitada.EtapaRecusadaPorInteira, nome => FaseOuEtapaCitada.DaEtapa(nome), FaseOuEtapaCitada.ListaDeEtapasRecusada()),
            _ => throw new ArgumentException("Informe a lista de fases ou de etapas.", nameof(caminho)),
        };
        return [.. PartesRecusadas.Where(parte => parte.Caminho == caminho)
            .Select(parte => !string.IsNullOrWhiteSpace(parte.NomeInformado)
                ? conversao.Nomear(parte.NomeInformado)
                : parte.PosicaoDeOrigem is { } posicao ? conversao.Citar(posicao + 1) : conversao.Lista).Distinct()];
    }

    /// <summary>
    /// A origem de uma lista do documento: <paramref name="doDocumento"/> traz os itens que a leitura aceitou, cada um com a posição
    /// em que veio, e a posição oficial de cada item é a que <paramref name="ordemCanonica"/> lhe dá.
    /// </summary>
    internal static OrigemNoDocumento DaLista<T>(
        string lista,
        IReadOnlyList<(T Item, int PosicaoDeOrigem)> doDocumento,
        Func<IEnumerable<T>, IOrderedEnumerable<T>> ordemCanonica,
        IReadOnlyList<ParteRecusada> partesRecusadas)
        where T : class
    {
        ArgumentException.ThrowIfNullOrEmpty(lista);
        ArgumentNullException.ThrowIfNull(doDocumento);
        ArgumentNullException.ThrowIfNull(ordemCanonica);

        int[] naOrdemCanonica =
            [.. ordemCanonica(doDocumento.Select(static par => par.Item)).Select(item => doDocumento.First(par => ReferenceEquals(par.Item, item)).PosicaoDeOrigem)];

        return new(new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal) { [lista] = naOrdemCanonica }, partesRecusadas);
    }

    /// <summary>A origem das listas dadas, cada uma com a posição de origem de cada posição oficial.</summary>
    internal static OrigemNoDocumento DasPosicoes(IReadOnlyDictionary<string, IReadOnlyList<int>> posicoesDeOrigem) => new(posicoesDeOrigem, []);

    /// <summary>A origem de um bloco que não tem lista: só as partes que a leitura recusou nele.</summary>
    internal static OrigemNoDocumento SoComPartesRecusadas(IReadOnlyList<ParteRecusada> partesRecusadas) =>
        new(new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal), partesRecusadas);

    /// <summary>As recusas e posições das partes, sem as listas.</summary>
    internal OrigemNoDocumento SoComPartesEPosicoes() =>
        new(new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal), PartesRecusadas, [], _posicoesDasPartes, null, 0, _enviadasSemAdocao);

    internal OrigemNoDocumento ComRecusasNaOrdemDeOrigem() =>
        new(_posicoesDeOrigem, [.. PartesRecusadas.OrderBy(static parte => parte.PosicaoDeOrigem)], _procedimentosInformados,
            _posicoesDasPartes, _regrasEnviadas, _exigenciasDeixadasDeForaSemCausaPropria, _enviadasSemAdocao);

    /// <summary>A origem das chaves citadas e das exigências deixadas de fora pela leitura, com as regras de comprovação que o documento enviou.</summary>
    internal static OrigemNoDocumento DaLeituraDasExigencias(RegrasDeComprovacaoEnviadas regrasEnviadas, int exigenciasDeixadasDeForaSemCausaPropria) =>
        new(new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal), [], [], null, regrasEnviadas, exigenciasDeixadasDeForaSemCausaPropria);

    /// <summary>Se a leitura deixou de fora exigência sem recusa própria: a fase ou a etapa que ela cita já foi recusada.</summary>
    internal bool LeituraDeixouExigenciaDeFora => _exigenciasDeixadasDeForaSemCausaPropria > 0;

    /// <summary>Se alguma regra enviada cita a chave dada.</summary>
    public bool AlgumaRegraEnviadaCita(string chave) => _regrasEnviadas.AlgumaCita(chave);

    /// <summary>
    /// O grupo de repetição que as regras enviadas declaram para a chave citada, pela primeira regra que a cita, pelo caminho da regra
    /// até a que a contém; nulo quando a cadeia não declara grupo.
    /// </summary>
    public string? GrupoDeRepeticaoDaChaveEnviada(string chave) => _regrasEnviadas.GrupoDaChave(chave);

    /// <summary>A origem só com os códigos das partes que o documento enviou e a leitura não adotou, sem listas nem partes.</summary>
    internal static OrigemNoDocumento DasPartesNaoAdotadas(
        IEnumerable<string> grupos, IEnumerable<string> formularios, IEnumerable<DadoEnviadoSemAdocao> dados) =>
        new(new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal), [], [], null, null, 0, PartesEnviadasSemAdocao.Das(grupos, formularios, dados));

    /// <summary>O grupo que o documento enviou e a leitura não adotou: a causa pode ser a do grupo ou a da fase que cortou o formulário.</summary>
    internal bool GrupoEnviadoSemAdocao(string codigo) => _enviadasSemAdocao.Grupos.Contains(codigo);

    /// <summary>O dado que o documento enviou num item, num campo de grupo ou num cálculo que a leitura não adotou: a causa é a da parte ou a da fase.</summary>
    internal bool DadoEnviadoSemAdocao(string codigo) => _enviadasSemAdocao.Dados.ContainsKey(codigo);

    /// <summary>O grupo do dado enviado e não adotado; nulo quando ele é item ou cálculo, ou quando a leitura não deixou o dado de fora.</summary>
    internal string? GrupoDoDadoEnviadoSemAdocao(string codigo) => _enviadasSemAdocao.Dados.GetValueOrDefault(codigo)?.Grupo;

    /// <summary>O dado enviado e não adotado que é item de formulário ou cálculo: o campo de grupo tem um valor por ocorrência e não conta.</summary>
    internal bool ItemOuCalculoEnviadoSemAdocao(string codigo) => _enviadasSemAdocao.Dados.GetValueOrDefault(codigo) is { Grupo: null };

    /// <summary>O grupo do dado enviado e não adotado, só entre os formulários que podem ser da inscrição.</summary>
    internal string? GrupoDoDadoDaInscricaoEnviadoSemAdocao(string codigo) => _enviadasSemAdocao.DadosQuePodemSerDaInscricao.GetValueOrDefault(codigo)?.Grupo;

    /// <summary>O dado enviado e não adotado que é cálculo ou item de formulário que pode ser da inscrição.</summary>
    internal bool ItemOuCalculoDaInscricaoEnviadoSemAdocao(string codigo) => _enviadasSemAdocao.DadosQuePodemSerDaInscricao.GetValueOrDefault(codigo) is { Grupo: null };

    /// <summary>A leitura não adotou o formulário deste código, ou recusou um sem código, que pode ser ele.</summary>
    internal bool FormularioPodeTerFicadoDeFora(string codigo) => _enviadasSemAdocao.Formularios.Contains(codigo)
        || PartesRecusadas.Any(static parte => parte.Caminho == PartesRecusadasDaColeta.ListaDosFormularios && string.IsNullOrWhiteSpace(parte.Chave));

    /// <summary>As regras enviadas que declaram grupo de repetição, na ordem em que o documento as traz.</summary>
    internal IReadOnlyList<RegraDeComprovacaoEnviada> RegrasEnviadasQueDeclaramGrupo => _regrasEnviadas.QueDeclaramGrupo;

    /// <summary>A origem que só leva os procedimentos de recurso informados, na ordem do documento.</summary>
    internal static OrigemNoDocumento DosProcedimentosInformados(IReadOnlyList<ProcedimentosInformadosNoLugar> procedimentos) =>
        new(new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal), [], procedimentos);

    /// <summary>
    /// Os procedimentos de recurso informados no lugar dado (<c>fases[1]</c>, <c>etapas[0]</c>), na ordem do documento; vazio na
    /// configuração já gravada, em que valem os procedimentos declarados.
    /// </summary>
    public IReadOnlyList<ProcedimentosInformadosNoLugar> ProcedimentosInformadosEm(string lugar) =>
        [.. _procedimentosInformados.Where(procedimentos => string.Equals(procedimentos.Lugar, lugar, StringComparison.Ordinal))];

    /// <summary>A origem do documento inteiro: as listas e as partes recusadas de cada bloco, na ordem dos blocos.</summary>
    internal static OrigemNoDocumento Reunir(IEnumerable<OrigemNoDocumento> dosBlocos)
    {
        ArgumentNullException.ThrowIfNull(dosBlocos);

        OrigemNoDocumento[] blocos = [.. dosBlocos];

        return new(
            blocos.SelectMany(static bloco => bloco._posicoesDeOrigem).ToDictionary(static lista => lista.Key, static lista => lista.Value, StringComparer.Ordinal),
            [.. blocos.SelectMany(static bloco => bloco.PartesRecusadas)],
            [.. blocos.SelectMany(static bloco => bloco._procedimentosInformados)],
            blocos.SelectMany(static bloco => bloco._posicoesDasPartes).ToDictionary(static parte => parte.Key, static parte => parte.Value, ReferenceEqualityComparer.Instance),
            RegrasDeComprovacaoEnviadas.Reunir(blocos.Select(static bloco => bloco._regrasEnviadas)),
            blocos.Sum(static bloco => bloco._exigenciasDeixadasDeForaSemCausaPropria),
            PartesEnviadasSemAdocao.Reunir(blocos.Select(static bloco => bloco._enviadasSemAdocao)));
    }

    internal bool TemLista(string lista) => _posicoesDeOrigem.ContainsKey(lista);

    /// <summary>
    /// Se o documento recebido trouxe o item que a declaração entrega na posição oficial dada. Falso só quando a origem guarda a lista
    /// e aquela posição não veio do documento: a parte que o congelamento acrescentou. A posição fora da lista é defeito de quem a emitiu.
    /// </summary>
    public bool TemPosicaoDeOrigem(string lista, int posicaoCanonica)
    {
        ArgumentException.ThrowIfNullOrEmpty(lista);

        return !_posicoesDeOrigem.TryGetValue(lista, out IReadOnlyList<int>? posicoes)
            || (uint)posicaoCanonica >= (uint)posicoes.Count
            || posicoes[posicaoCanonica] != SemOrigem;
    }

    /// <summary>A posição, na lista do documento recebido, do item que a declaração entrega na posição oficial dada.</summary>
    public int PosicaoDeOrigem(string lista, int posicaoCanonica)
    {
        ArgumentException.ThrowIfNullOrEmpty(lista);

        if (!_posicoesDeOrigem.TryGetValue(lista, out IReadOnlyList<int>? posicoes))
        {
            return posicaoCanonica;
        }

        return (uint)posicaoCanonica < (uint)posicoes.Count && posicoes[posicaoCanonica] != SemOrigem
            ? posicoes[posicaoCanonica]
            : throw new ArgumentOutOfRangeException(
                nameof(posicaoCanonica), posicaoCanonica, $"A lista '{lista}' não tem a posição oficial {posicaoCanonica} na origem.");
    }

    /// <summary>
    /// As posições oficiais da lista, de 0 a <paramref name="quantidade"/> menos 1, na ordem em que o documento recebido as trouxe; as
    /// que o documento não trouxe vêm depois, na ordem da configuração. A lista que a origem não guarda já está na ordem do documento.
    /// </summary>
    public IEnumerable<int> NaOrdemDeOrigem(string lista, int quantidade) =>
        Enumerable.Range(0, quantidade)
            .OrderBy(posicaoCanonica => TemPosicaoDeOrigem(lista, posicaoCanonica) ? 0 : 1)
            .ThenBy(posicaoCanonica => TemPosicaoDeOrigem(lista, posicaoCanonica) ? PosicaoDeOrigem(lista, posicaoCanonica) : posicaoCanonica);
}
