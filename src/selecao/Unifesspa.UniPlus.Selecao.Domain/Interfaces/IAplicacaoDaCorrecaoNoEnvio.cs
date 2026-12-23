namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public interface IAplicacaoDaCorrecaoNoEnvio
{
    Task AplicarAsync(Guid inscricaoId, CorrecoesDaInscricao selecionadas, IReadOnlySet<Guid> arquivosAceitos,
        ConfiguracaoAvaliavel configuracaoDaVersao, DateTimeOffset agora, CancellationToken ct);
}
