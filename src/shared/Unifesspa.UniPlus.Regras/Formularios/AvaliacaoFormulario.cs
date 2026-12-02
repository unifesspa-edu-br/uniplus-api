namespace Unifesspa.UniPlus.Regras.Formularios;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O que o avaliador recebe além da descrição do formulário: as respostas do candidato, as páginas
/// que ele já concluiu, os dados já conhecidos de fora do formulário — os coletados por um
/// formulário anterior e os derivados pelo sistema, como o grupo da convocação — e o envio das
/// respostas, de que se contam os limites da faixa de data.
/// </summary>
/// <remarks>
/// Uma resposta a dado que o formulário não produz é ignorada: a descrição é a autoridade sobre o
/// que existe, e uma resposta órfã não cria dado. O envio é explícito para a avaliação continuar
/// função pura, sem relógio: nulo quando não há envio, como na simulação que não o informa, e o
/// limite contado do envio fica indeterminado.
/// </remarks>
public sealed record EntradaAvaliacaoFormulario(
    IReadOnlyDictionary<string, JsonElement> Respostas,
    IReadOnlySet<string> PaginasConcluidas,
    IReadOnlyDictionary<string, DadoResolvido> DadosConhecidos,
    EnvioDasRespostas? Envio,
    IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaRespondida>>? RespostasDosGrupos = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyDictionary<string, DateOnly> Referencias { get; init; } = System.Collections.Frozen.FrozenDictionary<string, DateOnly>.Empty;

    public static EntradaAvaliacaoFormulario SoComRespostas(IReadOnlyDictionary<string, JsonElement> respostas) =>
        new(respostas, new HashSet<string>(StringComparer.Ordinal), new Dictionary<string, DadoResolvido>(StringComparer.Ordinal), null);
}

/// <summary>
/// O instante em que as respostas são gravadas — o do rascunho ao salvar, o do envio ao enviar — e o
/// fuso em que o dia dele é contado, que é o da janela de inscrição.
/// </summary>
public sealed record EnvioDasRespostas(DateTimeOffset Instante, TimeZoneInfo Fuso)
{
    /// <summary>O dia do calendário do instante, no fuso.</summary>
    public DateOnly Dia => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(Instante, Fuso).DateTime);
}

/// <summary>
/// Uma ocorrência respondida de um grupo repetível, pela identidade estável que ela tem — a mesma que
/// correlaciona os documentos exigidos por membro (UNI-REQ-0069) — e as respostas dos subitens. Sem
/// identidade, ou com a mesma de outra ocorrência do grupo, o documento do membro não teria a quem
/// se ligar; por isso o avaliador recusa as duas com <see cref="ArgumentException"/>.
/// </summary>
public sealed record OcorrenciaRespondida(string Id, IReadOnlyDictionary<string, JsonElement> Respostas)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyDictionary<string, RespostaCalculadaComData> Calculadas { get; init; } = System.Collections.Frozen.FrozenDictionary<string, RespostaCalculadaComData>.Empty;

    [System.Text.Json.Serialization.JsonIgnore]
    public DateOnly? NascimentoNaRespostaGravada { get; init; }

    public string Id { get; } = !string.IsNullOrWhiteSpace(Id) ? Id : throw new ArgumentException("A ocorrência precisa de identidade.", nameof(Id));
}

/// <summary>O resultado da avaliação: o estado final de cada dado, de cada seção, de cada item, de cada termo e de cada grupo.</summary>
public sealed record AvaliacaoFormulario(
    IReadOnlyDictionary<string, DadoResolvido> Dados,
    IReadOnlyList<AvaliacaoItem> Itens,
    IReadOnlyList<AvaliacaoTermo> Termos,
    IReadOnlyList<AvaliacaoGrupo> Grupos,
    IReadOnlyList<AvaliacaoPagina> Paginas)
{
    public IReadOnlyList<Unifesspa.UniPlus.Kernel.Results.FieldError> RecusasDasEscolhas { get; init; } = [];
}

/// <summary>A avaliação de uma seção: se ela aparece. A seção oculta leva todos os campos dela a não aplicáveis.</summary>
public sealed record AvaliacaoPagina(string Codigo, Ternario Visivel);

/// <summary>
/// As opções que um campo de escolha deixa escolher diante das respostas anteriores: as que valem em
/// definitivo, em ordem ordinal, e se elas já são todas — falso enquanto uma resposta de que as opções
/// dependem ainda não se sabe e pode acrescentar opção. São as das restrições do campo; a oferta de
/// valores do campo vale à parte.
/// </summary>
public sealed record OpcoesVigentes
{
    public OpcoesVigentes(IEnumerable<string> codigos, bool definitivas)
    {
        ArgumentNullException.ThrowIfNull(codigos);
        Codigos = [.. codigos.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        Definitivas = definitivas;
    }

    public IReadOnlyList<string> Codigos { get; }

    public bool Definitivas { get; }

    /// <summary>As opções que as duas restrições deixam escolher juntas.</summary>
    public OpcoesVigentes E(OpcoesVigentes outras)
    {
        ArgumentNullException.ThrowIfNull(outras);
        return new(Codigos.Intersect(outras.Codigos, StringComparer.Ordinal), Definitivas && outras.Definitivas);
    }
}

/// <summary>
/// A avaliação de um grupo repetível: se aparece, se é obrigatório, se a contagem de ocorrências cabe
/// no mínimo e no máximo, se o grupo que inclui o candidato tem exatamente uma ocorrência dele, o
/// estado do grupo inteiro e cada ocorrência avaliada. Os dados de membro não entram nos dados do
/// candidato: ficam em cada ocorrência.
/// </summary>
/// <remarks>
/// O estado segue o UNI-REQ-0074: oculto, não aplicável; sem resposta ou com contagem que não vale,
/// pendente se é obrigatório ou a página está aberta, e não informado se é opcional com a página
/// concluída; a lista vazia do opcional é não informado; e resolvido quando todas as ocorrências
/// resolveram.
/// </remarks>
public sealed record AvaliacaoGrupo(
    string Codigo,
    string PaginaCodigo,
    Ternario Visivel,
    Ternario Obrigatorio,
    EstadoDado Estado,
    bool ContagemValida,
    bool OcorrenciaDoCandidatoValida,
    IReadOnlyList<AvaliacaoOcorrencia> Ocorrencias);

/// <summary>
/// Uma ocorrência avaliada: a identidade, a avaliação de cada subitem, o estado de cada dado de membro
/// dela e o estado da ocorrência — resolvida quando nenhum subitem ficou pendente.
/// </summary>
public sealed record AvaliacaoOcorrencia(
    string Id,
    IReadOnlyList<AvaliacaoItem> Itens,
    IReadOnlyDictionary<string, DadoResolvido> Dados,
    EstadoDado Estado)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyDictionary<string, RespostaCalculadaComData> Calculadas { get; init; } = System.Collections.Frozen.FrozenDictionary<string, RespostaCalculadaComData>.Empty;
}

/// <summary>
/// A avaliação de um item: se aparece, se é obrigatório, quais restrições a resposta viola e se a
/// resposta impede a inscrição. Uma resposta que viola restrição não vale — o dado do item é
/// resolvido como se não houvesse resposta.
/// </summary>
public sealed record AvaliacaoItem(
    string DadoCodigo,
    string PaginaCodigo,
    Ternario Visivel,
    Ternario Obrigatorio,
    IReadOnlyList<RestricaoValor> RestricoesVioladas,
    Ternario Impedido = Ternario.Falso,
    OpcoesVigentes? Opcoes = null);

/// <summary>A avaliação de um termo: se aparece e se é obrigatório.</summary>
public sealed record AvaliacaoTermo(string Codigo, Ternario Visivel, Ternario Obrigatorio);
