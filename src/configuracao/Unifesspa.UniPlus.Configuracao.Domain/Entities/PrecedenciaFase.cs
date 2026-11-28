namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Aresta de precedência entre duas <see cref="FaseCanonica"/> (UNI-REQ-0064): a
/// <see cref="AntecessoraCodigo"/> precede a <see cref="SucessoraCodigo"/> no
/// cronograma de um processo seletivo, com ou sem sobreposição de janela
/// permitida (<see cref="PermiteSobreposicao"/>). O grafo de precedências é
/// <b>dado de cadastro</b>, não código: o gate de publicação do Módulo Seleção lê
/// as arestas vigentes via <c>IPrecedenciaFaseReader</c> — acrescentar uma aresta
/// muda o veredicto sem recompilar.
/// </summary>
/// <remarks>
/// <para>A dependência é <b>condicional</b>: vale onde as duas fases coexistem no
/// cronograma de um processo — a ausência de uma delas não é violação. Essa
/// avaliação é do consumidor (Módulo Seleção); aqui o cadastro só garante que o
/// próprio grafo é bem-formado.</para>
/// <para>Três guardas protegem o grafo na escrita, para que nenhum cronograma que
/// referencie as fases envolvidas se torne impossível de satisfazer: recusa de
/// <b>self-loop</b> (antecessora igual à sucessora), de <b>aresta duplicada</b>
/// (mesmo par já vivo no cadastro) e de qualquer aresta que feche um <b>ciclo</b>
/// no grafo vigente. Só as duas últimas dependem do conjunto de arestas vivas no
/// momento da escrita — por isso são as únicas que exigem o grafo injetado como
/// <b>parâmetro</b> da factory (ADR-0042, domínio nunca navega/consulta); self-loop
/// só compara os dois códigos entre si e pode ser avaliada antes de qualquer
/// leitura do grafo (ver <see cref="ValidarCodigos"/>).</para>
/// <para>Ao contrário de <see cref="FaseCanonica"/>, este cadastro <b>é</b>
/// seed-governado: as quatro arestas estruturais do ciclo de vida do processo
/// seletivo são semeadas via migration (mesmo molde de <c>RegraCatalogo</c>), e o
/// CRUD admin permanece disponível para acrescentar novas arestas conforme o CEPS
/// precisar.</para>
/// </remarks>
public sealed class PrecedenciaFase : SoftDeletableEntity, IAuditableEntity
{
    public string AntecessoraCodigo { get; private set; } = null!;
    public string SucessoraCodigo { get; private set; } = null!;
    public bool PermiteSobreposicao { get; private set; }

    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    // EF Core materialization
    private PrecedenciaFase()
    {
    }

    private PrecedenciaFase(string antecessoraCodigo, string sucessoraCodigo, bool permiteSobreposicao)
    {
        AntecessoraCodigo = antecessoraCodigo;
        SucessoraCodigo = sucessoraCodigo;
        PermiteSobreposicao = permiteSobreposicao;
    }

    /// <summary>
    /// Valida formato e pertença ao conjunto canônico de ambos os códigos
    /// (ADR-0125: acumula até dois <see cref="FieldError"/>, um por campo, em vez
    /// de retornar no primeiro) e, só quando os dois são válidos, a guarda de
    /// self-loop — a única das três guardas do grafo que não depende do conjunto
    /// de arestas vivas. Não faz I/O: existe para o handler decidir se vale a pena
    /// travar o grafo e consultá-lo antes mesmo de chamar <see cref="Criar"/>, que
    /// revalida por conta própria e nunca confia num resultado calculado por fora.
    /// </summary>
    public static Result<(string Antecessora, string Sucessora)> ValidarCodigos(
        string? antecessoraCodigo, string? sucessoraCodigo)
    {
        Result<string> antecessora = PontaDaPrecedencia.Antecessora.Ler(antecessoraCodigo);
        Result<string> sucessora = PontaDaPrecedencia.Sucessora.Ler(sucessoraCodigo);
        FieldError[] recusas = [.. antecessora.Errors, .. sucessora.Errors];

        return recusas.Length > 0
            ? Result<(string, string)>.ValidationFailure(recusas)
            : ConferirSemPrecedenciaSobreSiMesma(antecessora.Value!, sucessora.Value!);
    }

    /// <summary>
    /// Cria uma nova aresta de precedência. Revalida <paramref name="antecessoraCodigo"/>/
    /// <paramref name="sucessoraCodigo"/> via <see cref="ValidarCodigos"/> (formato,
    /// conjunto canônico, self-loop), recusa a sobreposição ausente junto de aresta duplicada e ciclo contra o
    /// grafo vigente (<paramref name="arestasVivas"/>, o conjunto de arestas vivas
    /// do cadastro no momento da escrita — carregado pelo handler via
    /// <c>IPrecedenciaFaseRepository</c>, nunca consultado pelo domínio).
    /// </summary>
    public static Result<PrecedenciaFase> Criar(
        string? antecessoraCodigo,
        string? sucessoraCodigo,
        bool? permiteSobreposicao,
        IReadOnlyList<PrecedenciaFase> arestasVivas)
    {
        ArgumentNullException.ThrowIfNull(arestasVivas);

        Result<(string Antecessora, string Sucessora)> codigos = ValidarCodigos(antecessoraCodigo, sucessoraCodigo);
        FieldError[] recusas = [.. codigos.Errors, .. ConferirSobreposicao(permiteSobreposicao).Errors];
        if (codigos.IsFailure)
        {
            return Result<PrecedenciaFase>.ValidationFailure(recusas);
        }

        return CriarNoGrafo(codigos.Value, permiteSobreposicao, recusas, arestasVivas);
    }

    private static Result<PrecedenciaFase> CriarNoGrafo(
        (string Antecessora, string Sucessora) codigos, bool? permiteSobreposicao, FieldError[] recusas, IReadOnlyList<PrecedenciaFase> arestasVivas)
    {
        FieldError[] doGrafo = [.. recusas, .. new GrafoDePrecedencias(arestasVivas).Aceita(codigos.Antecessora, codigos.Sucessora).Errors];

        return doGrafo.Length > 0
            ? Result<PrecedenciaFase>.ValidationFailure(doGrafo)
            : Result<PrecedenciaFase>.Success(new PrecedenciaFase(codigos.Antecessora, codigos.Sucessora, permiteSobreposicao!.Value));
    }

    /// <summary>
    /// Atualiza o único atributo editável da aresta: se ela permite sobreposição de
    /// janela. Antecessora e sucessora são <b>imutáveis</b> — a chave natural do
    /// par não muda; para trocá-lo, remova a aresta e crie outra.
    /// </summary>
    public Result Atualizar(bool? permiteSobreposicao)
    {
        Result presenca = ConferirSobreposicao(permiteSobreposicao);
        if (presenca.IsFailure)
        {
            return presenca;
        }

        PermiteSobreposicao = permiteSobreposicao!.Value;

        return Result.Success();
    }

    /// <summary>
    /// Recusa a ausência de <paramref name="permiteSobreposicao"/> como campo obrigatório. É a mesma
    /// conferência de <see cref="Atualizar"/>, para o pedido ser recusado antes de buscar a aresta.
    /// </summary>
    public static Result ConferirSobreposicao(bool? permiteSobreposicao) =>
        permiteSobreposicao is null
            ? Result.ValidationFailure([new FieldError("permiteSobreposicao", new DomainError(
                CodigosDeValidacao.Obrigatorio, "Informe se a aresta permite sobreposição de período."))])
            : Result.Success();

    // Não depende do grafo vigente: só compara os dois códigos já normalizados entre si.
    private static Result<(string, string)> ConferirSemPrecedenciaSobreSiMesma(string antecessora, string sucessora) =>
        string.Equals(antecessora, sucessora, StringComparison.Ordinal)
            ? Result<(string, string)>.Failure(new DomainError(
                PrecedenciaFaseErrorCodes.SelfLoop,
                "A fase antecessora não pode ser igual à fase sucessora."))
            : Result<(string, string)>.Success((antecessora, sucessora));
}
