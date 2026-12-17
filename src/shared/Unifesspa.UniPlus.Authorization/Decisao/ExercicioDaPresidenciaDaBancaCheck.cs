namespace Unifesspa.UniPlus.Authorization.Decisao;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>Confere quem exerce a presidência da banca no instante, considerando a substituição.</summary>
public sealed class ExercicioDaPresidenciaDaBancaCheck : IPermissaoCheck
{
    /// <summary>Nome da verificação, o mesmo que o catálogo declara.</summary>
    public const string NomeDaVerificacao = "exercicio-da-presidencia-da-banca";

    private readonly IDesignacaoDeBanca _designacoes;
    private readonly TimeProvider _relogio;

    /// <summary>Cria a verificação sobre a porta das designações.</summary>
    public ExercicioDaPresidenciaDaBancaCheck(IDesignacaoDeBanca designacoes, TimeProvider relogio)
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
            (processoId, banca) => _designacoes.ExercePresidenciaAsync(subject.Usuario.Emissor, subject.Usuario.ContaId,
                processoId, banca, _relogio.GetUtcNow(), cancellationToken));
}
