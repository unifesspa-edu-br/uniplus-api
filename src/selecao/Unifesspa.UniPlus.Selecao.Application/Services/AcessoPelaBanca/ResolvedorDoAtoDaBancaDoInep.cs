namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>
/// Resolve o ato da banca do INEP na versão vigente do processo, para quem decide o acesso antes de ler o conteúdo da
/// requisição: a mesma versão vigente que o ato confronta depois, sob o bloqueio do processo.
/// </summary>
public sealed class ResolvedorDoAtoDaBancaDoInep(ConfiguracaoVigenteDoProcesso vigentes, TimeProvider relogio)
{
    /// <summary>
    /// O ato da banca para a etapa da nota, ou nulo quando o processo não existe, não tem versão vigente ou a
    /// configuração não resolve uma só banca. Quem decide trata o nulo como o processo que não existe. Qualquer outra falha ao
    /// ler a configuração vigente (versão do arquivo congelado desconhecida, conteúdo que não se reconstitui) não é ausência: ela
    /// interrompe a requisição como erro do sistema.
    /// </summary>
    /// <exception cref="InvalidOperationException">A configuração vigente existe e não pôde ser lida.</exception>
    public async Task<AtoAutorizadoDaBanca?> ResolverAsync(
        Guid processoId, Guid etapaDaNotaId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes
            .LerAsync(processoId, relogio.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

        return vigente.IsSuccess
            ? AtoAutorizadoDaBanca.DaConsultaAoInep(vigente.Value!, etapaDaNotaId)
            : AusenciaOuFalhaDeLeitura(vigente.Error!);
    }

    /// <summary>
    /// Os contextos em que a banca pode atuar nos atos do INEP no processo, sem apontar edição, etapa nem ocorrência: um por
    /// banca que alguma etapa da versão vigente aponta para consultar o INEP. O processo sem versão vigente não tem contexto,
    /// e a lista vem vazia. O processo que não existe é recusado.
    /// </summary>
    public async Task<Result<IReadOnlyList<AtoAutorizadoDaBanca>>> ContextosAsync(Guid processoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes
            .LerAsync(processoId, relogio.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

        return vigente.IsSuccess
            ? Result<IReadOnlyList<AtoAutorizadoDaBanca>>.Success(AtoAutorizadoDaBanca.ContextosDaConsultaAoInep(vigente.Value!))
            : SemContextosOuRecusa(vigente.Error!);
    }

    /// <summary>
    /// O desfecho do pedido que exige a permissão em ao menos uma das bancas do processo que consultam o INEP, para a rota que não
    /// aponta edição nem banca, com o registro de acesso do pedido: a banca que permitiu, ou a que deu a recusa devolvida. O
    /// processo que não existe, sem versão vigente ou sem banca elegível é negado, sem registro, porque não há recurso a nomear; a
    /// falha real de leitura da configuração vigente interrompe a requisição como erro do sistema. A decisão sobre cada dado
    /// entregue continua sendo de quem o entrega, pelo ato da edição.
    /// </summary>
    /// <exception cref="InvalidOperationException">A configuração vigente existe e não pôde ser lida.</exception>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    public async Task<ResultadoDoAcesso> ExigirEmAlgumaBancaAsync(
        IVerificadorDeAcesso verificador, Guid processoId, PermissaoSelecao permissao, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AtoAutorizadoDaBanca>> contextos = await ContextosAsync(processoId, cancellationToken).ConfigureAwait(false);

        return contextos.IsSuccess
            ? await ExigenciaDeAlgumaAlternativa
                .ExigirAsync(verificador, processoId, [.. contextos.Value!.Select(ato => new AlternativaDeAcesso(ato, permissao))], cancellationToken)
                .ConfigureAwait(false)
            : NegadoOuFalhaDeLeitura(contextos.Error!);
    }

    internal static Result<IReadOnlyList<AtoAutorizadoDaBanca>> SemContextosOuRecusa(DomainError erro) =>
        erro.Code.EndsWith(".VigenteAusente", StringComparison.Ordinal)
            ? Result<IReadOnlyList<AtoAutorizadoDaBanca>>.Success([])
            : Result<IReadOnlyList<AtoAutorizadoDaBanca>>.Failure(erro);

    internal static AtoAutorizadoDaBanca? AusenciaOuFalhaDeLeitura(DomainError erro) =>
        EhProcessoSemConfiguracaoVigente(erro) ? null : throw FalhaDeLeitura(erro);

    private static ResultadoDoAcesso NegadoOuFalhaDeLeitura(DomainError erro) =>
        EhProcessoSemConfiguracaoVigente(erro) ? ResultadoDoAcesso.Negado : throw FalhaDeLeitura(erro);

    internal static InvalidOperationException FalhaDeLeitura(DomainError erro) =>
        new($"A configuração vigente do processo existe e não pôde ser lida ({erro.Code}).");

    internal static bool EhProcessoSemConfiguracaoVigente(DomainError erro) =>
        erro.Code.EndsWith(".VigenteAusente", StringComparison.Ordinal) ||
        string.Equals(erro.Code, AcessoAoProcesso.NaoEncontrado().Code, StringComparison.Ordinal);
}
