namespace Unifesspa.UniPlus.Authorization.Decisao;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>Confere quem integra a banca no instante: a designação vigente em qualquer função, titular ou suplente.</summary>
/// <remarks>
/// Vale só para consultar: o suplente que não está substituindo e o titular substituído passam. Para avaliar ou praticar outro ato da
/// banca é preciso estar em exercício, o que <see cref="DesignacaoNaBancaCheck"/> confere.
/// </remarks>
public sealed class IntegranteDaBancaCheck : IPermissaoCheck
{
    /// <summary>Nome da verificação, o mesmo que o catálogo declara.</summary>
    public const string NomeDaVerificacao = "integrante-da-banca";

    private readonly IDesignacaoDeBanca _designacoes;
    private readonly TimeProvider _relogio;

    /// <summary>Cria a verificação sobre a porta das designações.</summary>
    public IntegranteDaBancaCheck(IDesignacaoDeBanca designacoes, TimeProvider relogio)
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
            (processoId, banca) => _designacoes.IntegraABancaAsync(subject.Usuario.Emissor, subject.Usuario.ContaId,
                processoId, banca, _relogio.GetUtcNow(), cancellationToken));
}
