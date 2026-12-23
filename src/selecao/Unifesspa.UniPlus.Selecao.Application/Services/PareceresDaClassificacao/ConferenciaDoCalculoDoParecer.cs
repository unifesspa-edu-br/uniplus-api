namespace Unifesspa.UniPlus.Selecao.Application.Services.PareceresDaClassificacao;

using Unifesspa.UniPlus.Selecao.Application.Commands.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.ClassificacaoPelaBanca;

/// <summary>Além do que se exige de todo ato da banca sobre um cálculo, o parecer só se dá sobre o cálculo que chegou ao fim.</summary>
internal sealed class ConferenciaDoCalculoDoParecer(ConferenciaDoCalculoDaBanca conferenciaDaBanca)
{
    internal async Task<CalculoConferido> ConferirAsync(
        EmitirPareceresDaClassificacaoCommand command, ConfiguracaoVigente versao, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken ct)
    {
        CalculoConferido conferido = await conferenciaDaBanca.ConferirAsync(command.CalculoId, command.AtoAutorizado,
            command.ProcessoSeletivoId, versao, inscricaoIds, ct).ConfigureAwait(false);
        return conferido.Recusas.Count == 0 && conferido.Calculo?.RecusaPorNaoTerChegadoAoFim() is { } recusa
            ? conferido with { Recusas = [ConferenciaDoCalculoDaBanca.Recusa(recusa)] }
            : conferido;
    }
}
