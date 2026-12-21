namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

public interface ILeituraDaInscricaoComEnvios
{
    Task<(Inscricao Inscricao, IReadOnlyList<EnvioDeFormulario> FormulariosEnviados)?> ObterComEnviosAsync(
        Guid inscricaoId, CancellationToken cancellationToken = default);

    Task<(Inscricao Inscricao, IReadOnlyList<EnvioDeFormulario> FormulariosEnviados)?> ObterComEnviosAsync(
        Guid inscricaoId, IReadOnlyCollection<string> codigosDeRespostaOmitidos, CancellationToken cancellationToken);
}
