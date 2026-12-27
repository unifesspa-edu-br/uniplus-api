namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

public static class ConferirRecursosSemBancaCommandHandler
{
    public static async Task<(PaginaDeRecursosConferida Resposta, IEnumerable<object> Mensagens)> Handle(
        ConferirRecursosSemBancaCommand command, IJulgamentosDeRecurso julgamentos,
        IOptions<EncaminhamentoAsBancasOptions> opcoes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(julgamentos);
        ArgumentNullException.ThrowIfNull(opcoes);
        if (!await julgamentos.TentarExclusividadeDosRecursosSemBancaAsync(cancellationToken).ConfigureAwait(false)) return (new(null), []);
        int limite = opcoes.Value.TamanhoDaPagina;
        IReadOnlyList<RecursoSemBanca> lidos = await julgamentos.ListarSemBancaAsync(command.DepoisDoJulgamentoId, limite, cancellationToken)
            .ConfigureAwait(false);
        IEnumerable<object> mensagens = lidos.Select(static recurso => new EncaminharRecursoSemBanca(recurso.ProcessoSeletivoId, recurso.JulgamentoId));
        return (new(lidos.Count < limite ? null : lidos[^1].JulgamentoId), mensagens);
    }
}
