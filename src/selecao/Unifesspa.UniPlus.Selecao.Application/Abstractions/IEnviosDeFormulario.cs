namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

public sealed record EnvioDeFormulario(string FormularioCodigo, string FaseChave, Guid VersaoConfiguracaoId, DateTimeOffset EnviadoEm);

public interface IEnviosDeFormulario
{
    Task<IReadOnlyList<EnvioDeFormulario>> PorInscricaoAsync(Guid processoSeletivoId, Guid inscricaoId, CancellationToken cancellationToken = default);

    Task<bool> ExisteNoProcessoAsync(Guid processoSeletivoId, string formularioCodigo, CancellationToken cancellationToken = default);
}
