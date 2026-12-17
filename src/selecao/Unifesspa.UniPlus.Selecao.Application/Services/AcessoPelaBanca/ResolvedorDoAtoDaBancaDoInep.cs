namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Resolve o ato da banca do INEP na versão vigente do processo, para quem decide o acesso antes de ler o conteúdo da
/// requisição: a mesma versão vigente que o ato confronta depois, sob o bloqueio do processo.
/// </summary>
public sealed class ResolvedorDoAtoDaBancaDoInep(ConfiguracaoVigenteDoProcesso vigentes, TimeProvider relogio)
{
    /// <summary>
    /// O ato da banca para a etapa da nota e a edição, ou nulo quando o processo não tem versão vigente ou a configuração não
    /// resolve uma só banca. Quem decide trata o nulo como o processo que não existe.
    /// </summary>
    public async Task<AtoAutorizadoDaBanca?> ResolverAsync(
        Guid processoId, Guid etapaDaNotaId, string edicaoCodigo, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes
            .LerAsync(processoId, relogio.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

        return vigente.IsSuccess
            ? AtoAutorizadoDaBanca.DaConsultaAoInep(vigente.Value!, etapaDaNotaId, edicaoCodigo)
            : null;
    }
}
