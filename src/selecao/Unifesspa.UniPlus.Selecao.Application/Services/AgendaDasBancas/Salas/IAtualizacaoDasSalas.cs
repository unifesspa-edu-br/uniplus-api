namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;

using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

public interface IAtualizacaoDasSalas
{
    Task<DateTimeOffset?> AtualizarAsync(AtualizarSalasDaSessao pedido, CancellationToken cancellationToken);
}
