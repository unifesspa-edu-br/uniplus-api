namespace Unifesspa.UniPlus.Regras.ValueObjects;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// O estado de um dado do candidato no instante da avaliação (Story #926): o
/// discriminador <see cref="Estado"/> mais o valor, quando há um.
/// </summary>
/// <remarks>
/// <para>
/// Existe para que <c>valor = null</c> deixe de ser ambíguo. Um dado sem valor
/// pode ser <see cref="EstadoDado.NaoAplicavel"/> — o campo nem foi apresentado —
/// ou <see cref="EstadoDado.Indeterminado"/> — o campo se aplica e ainda não foi
/// respondido. Os dois casos levam a decisões opostas sobre a exigência que
/// depende do dado, então o estado é declarado, nunca inferido da ausência.
/// </para>
/// <para>
/// As quatro factories são o único caminho de construção, e cada uma fixa a
/// combinação válida: só <see cref="Resolvido"/> carrega valor, e ele nunca é
/// <see cref="JsonValueKind.Null"/> nem <see cref="JsonValueKind.Undefined"/> —
/// aceitar um desses reintroduziria pela porta dos fundos a ambiguidade que este
/// tipo fecha.
/// </para>
/// </remarks>
public sealed record DadoResolvido
{
    private static readonly DadoResolvido NaoAplicavelInstancia = new(EstadoDado.NaoAplicavel, valor: null);
    private static readonly DadoResolvido IndeterminadoInstancia = new(EstadoDado.Indeterminado, valor: null);
    private static readonly DadoResolvido NaoInformadoInstancia = new(EstadoDado.NaoInformado, valor: null);

    private DadoResolvido(EstadoDado estado, JsonElement? valor)
    {
        Estado = estado;
        Valor = valor;
    }

    public EstadoDado Estado { get; }

    /// <summary>
    /// O valor do dado — preenchido se, e somente se, <see cref="Estado"/> é
    /// <see cref="EstadoDado.Resolvido"/>.
    /// </summary>
    public JsonElement? Valor { get; }

    /// <summary>
    /// O dado não se aplica ao candidato (pré-condição falsa). Estado resolvido e
    /// definitivo: quem depende dele é dispensado, não fica pendente.
    /// </summary>
    public static DadoResolvido NaoAplicavel() => NaoAplicavelInstancia;

    /// <summary>
    /// O dado se aplica, mas o valor ainda não é conhecido. Quem depende dele fica
    /// pendente (fail-closed).
    /// </summary>
    public static DadoResolvido Indeterminado() => IndeterminadoInstancia;

    /// <summary>
    /// O campo opcional foi deixado em branco e a etapa foi concluída: resolvido sem valor.
    /// Quem depende dele não fica pendente, e toda condição sobre ele é falsa.
    /// </summary>
    public static DadoResolvido NaoInformado() => NaoInformadoInstancia;

    /// <summary>
    /// O dado se aplica e tem valor. Um <paramref name="valor"/> nulo ou indefinido
    /// é recusado: essa forma significa "sem valor", e sem valor o dado é
    /// <see cref="NaoAplicavel"/>, <see cref="Indeterminado"/> ou <see cref="NaoInformado"/> —
    /// quem chama tem de dizer qual.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// Quando <paramref name="valor"/> é <see cref="JsonValueKind.Null"/> ou
    /// <see cref="JsonValueKind.Undefined"/>.
    /// </exception>
    public static DadoResolvido Resolvido(JsonElement valor)
    {
        if (valor.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            throw new ArgumentException(
                "Um dado resolvido exige valor. Para a ausência de valor, use NaoAplicavel(), Indeterminado() ou NaoInformado() — "
                + "o estado é declarado, nunca inferido do nulo.",
                nameof(valor));
        }

        // Clone desacopla o valor do JsonDocument de origem: sem isso, um dado
        // sobreviveria ao descarte do documento que o produziu e a leitura posterior
        // lançaria ObjectDisposedException no meio da avaliação.
        return new DadoResolvido(EstadoDado.Resolvido, valor.Clone());
    }
}
