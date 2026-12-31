namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

/// <summary>Pede a atualização das salas segundo o estado atual da sessão.</summary>
public sealed record AtualizarSalasDaSessao(Guid ProcessoSeletivoId, Guid BancaId, Guid SessaoId)
{
    public DateTimeOffset? NaoAntesDe { get; init; }
}
