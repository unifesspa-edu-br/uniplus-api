namespace Unifesspa.UniPlus.Authorization.Decisao;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>Confere quem conduz o trabalho da banca no instante: a presidência, a vice-presidência ou quem substitui uma delas.</summary>
/// <remarks>
/// Vale só para o trabalho da banca: ver os cadastros, atribuir, redistribuir, devolver, agendar as sessões e conduzir o julgamento de
/// recurso. Não serve para publicar o resultado nem para os atos do INEP, que a vice-presidência só pratica durante uma substituição;
/// esses usam <see cref="ExercicioDaPresidenciaDaBancaCheck"/>.
/// </remarks>
public sealed class ConducaoDoTrabalhoDaBancaCheck : IPermissaoCheck
{
    /// <summary>Nome da verificação, o mesmo que o catálogo declara.</summary>
    public const string NomeDaVerificacao = "conducao-do-trabalho-da-banca";

    private readonly IDesignacaoDeBanca _designacoes;
    private readonly TimeProvider _relogio;

    /// <summary>Cria a verificação sobre a porta das designações.</summary>
    public ConducaoDoTrabalhoDaBancaCheck(IDesignacaoDeBanca designacoes, TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(designacoes);

        ArgumentNullException.ThrowIfNull(relogio);
        _designacoes = designacoes;
        _relogio = relogio;
    }

    /// <inheritdoc />
    public string Nome => NomeDaVerificacao;

    /// <inheritdoc />
    public Task<CheckResult> CheckAsync(
        AuthorizationSubject subject,
        PermissionRequirement requirement,
        ResourceContext resource,
        AuthorizationRequestContext request,
        CancellationToken cancellationToken) =>
        ConferenciaDaDesignacaoNaBanca.ConferirAsync(subject, resource,
            (processoId, banca) => _designacoes.ConduzOTrabalhoDaBancaAsync(subject.Usuario.Emissor, subject.Usuario.ContaId,
                processoId, banca, _relogio.GetUtcNow(), cancellationToken));
}
