namespace Unifesspa.UniPlus.Selecao.Application.Services.PareceresDaClassificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.ClassificacaoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Além do que se exige de todo ato da banca sobre um cálculo, o parecer só se dá sobre o cálculo que chegou ao fim. O registro do parecer e
/// a consulta da banca perguntam aqui se um cálculo aceita parecer.
/// </summary>
internal sealed class ConferenciaDoCalculoDoParecer(ConferenciaDoCalculoDaBanca conferenciaDaBanca)
{
    internal async Task<CalculoConferidoPelaBanca> ConferirAsync(
        EmitirPareceresDaClassificacaoCommand command, ConfiguracaoVigente versao, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken ct)
    {
        CalculoConferidoPelaBanca conferido = await conferenciaDaBanca.ConferirAsync(command.CalculoId, command.AtoAutorizado,
            command.ProcessoSeletivoId, versao, inscricaoIds, ct).ConfigureAwait(false);
        return conferido.Recusas.Count == 0 && conferido.Calculo is { } calculo && RecusaPorNaoTerChegadoAoFim(calculo) is { } recusa
            ? conferido with { Recusas = [recusa] }
            : conferido;
    }

    /// <summary>As recusas do parecer sobre um resultado que já foi publicado; vazia quando ainda não foi.</summary>
    internal Task<IReadOnlyList<FieldError>> RecusasDaPublicacaoAsync(CalculoDaClassificacao calculo, ConfiguracaoVigente versao, CancellationToken ct) =>
        conferenciaDaBanca.RecusasDaPublicacaoAsync(calculo, versao, ErrosDeParecerDaInscricao.ResultadoJaPublicado, ct);

    /// <summary>
    /// Por que o cálculo de um resultado da fase não aceita parecer agora; nulo quando aceita. O resultado publicado vem primeiro, porque um
    /// cálculo novo não o faria aceitar. Não confere se os dados das inscrições mudaram.
    /// </summary>
    /// <param name="calculo">O cálculo, com as ofertas e as vagas; as inscrições não são lidas aqui.</param>
    /// <param name="publicado">Se o resultado do item já foi publicado.</param>
    internal async Task<DomainError?> RecusaAsync(CalculoDaClassificacao calculo, ConfiguracaoVigente versao, bool publicado, CancellationToken ct)
    {
        if (publicado)
            return ErrosDeParecerDaInscricao.ResultadoJaPublicado;
        return await conferenciaDaBanca.EhOQueValeAgoraAsync(calculo, versao, ct).ConfigureAwait(false)
            ? calculo.RecusaPorNaoTerChegadoAoFim()
            : ConferenciaDoCalculoDaBanca.Substituido.Error;
    }

    private static FieldError? RecusaPorNaoTerChegadoAoFim(CalculoDaClassificacao calculo) =>
        calculo.RecusaPorNaoTerChegadoAoFim() is { } recusa ? ConferenciaDoCalculoDaBanca.Recusa(recusa) : null;
}
