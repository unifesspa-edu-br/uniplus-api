namespace Unifesspa.UniPlus.Authorization.Decisao;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>
/// Confere quem conduz os trabalhos da banca no instante: a presidência ou a vice-presidência, com quem as substitui. O
/// vice não depende de substituição registrada. Os atos que o vice só pratica durante a substituição usam <see cref="ExercicioDaPresidenciaDaBancaCheck"/>.
/// </summary>
public sealed class ConducaoDaBancaCheck : IPermissaoCheck
{
    /// <summary>Nome da verificação, o mesmo que o catálogo declara.</summary>
    public const string NomeDaVerificacao = "conducao-da-banca";

    private readonly IDesignacaoDeBanca _designacoes;
    private readonly TimeProvider _relogio;

    /// <summary>Cria a verificação sobre a porta das designações.</summary>
    public ConducaoDaBancaCheck(IDesignacaoDeBanca designacoes, TimeProvider relogio)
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
            (processoId, banca) => _designacoes.ConduzOsTrabalhosAsync(subject.Usuario.Emissor, subject.Usuario.ContaId,
                processoId, banca, _relogio.GetUtcNow(), cancellationToken));
}
