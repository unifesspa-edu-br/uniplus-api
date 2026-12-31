namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed partial class AtualizacaoDasSalas(TomadaDaPosseDasSalas tomada, TrabalhoNaSala trabalho,
    RegistroDoTrabalhoNasSalas registro, ICifradorDeLinkDaSala cifrador, ILogger<AtualizacaoDasSalas> logger) : IAtualizacaoDasSalas
{
    public async Task<DateTimeOffset?> AtualizarAsync(AtualizarSalasDaSessao pedido, CancellationToken ct)
    {
        TomadaDaPosse tomadaDaPosse = await tomada.TomarAsync(pedido, ct).ConfigureAwait(false);
        if (tomadaDaPosse.Posse is not { } posse) return tomadaDaPosse.TentarEm;
        ResultadoDaSala? entrevista = await TrabalharAsync(pedido.SessaoId, "entrevista", posse.Entrevista, ct).ConfigureAwait(false);
        ResultadoDaSala? discussao = await TrabalharAsync(pedido.SessaoId, "discussão", posse.Discussao, ct).ConfigureAwait(false);
        LinkDaSalaCifrado? linkEntrevista = await CifrarAsync(entrevista, ct).ConfigureAwait(false);
        LinkDaSalaCifrado? linkDiscussao = await CifrarAsync(discussao, ct).ConfigureAwait(false);
        return await registro.RegistrarAsync(pedido, posse, new(entrevista, discussao, linkEntrevista, linkDiscussao), ct).ConfigureAwait(false);
    }

    private async Task<ResultadoDaSala?> TrabalharAsync(Guid sessaoId, string sala, TrabalhoDaSala? pedido, CancellationToken ct)
    {
        if (pedido is null) return null;
        try
        {
            ResultadoDaSala resultado = await trabalho.ExecutarAsync(pedido, ct).ConfigureAwait(false);
            RegistrarResultado(sessaoId, sala, resultado.Desfecho);
            return resultado;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception erro)
        {
            RegistrarErro(sessaoId, sala, erro);
            return new(DesfechoDoTrabalho.Incompleto, false, pedido.SalaId, null, false, false);
        }
    }

    private void RegistrarResultado(Guid sessaoId, string sala, DesfechoDoTrabalho resultado)
    {
        if (!logger.IsEnabled(LogLevel.Information)) return;
        string desfecho = resultado.ToString();
        RegistrarDesfecho(logger, sessaoId, sala, desfecho);
    }

    private void RegistrarErro(Guid sessaoId, string sala, Exception erro)
    {
        if (!logger.IsEnabled(LogLevel.Information)) return;
        string tipo = erro.GetType().Name;
        RegistrarDesfecho(logger, sessaoId, sala, tipo);
    }

    private async Task<LinkDaSalaCifrado?> CifrarAsync(ResultadoDaSala? resultado, CancellationToken ct)
    {
        if (resultado?.Desfecho != DesfechoDoTrabalho.Concluido) return null;
        LinkDaSala link = LinkDaSala.Ler(resultado.Link) ?? throw new InvalidOperationException("O link da sala concluída é inválido.");
        return await cifrador.CifrarAsync(link, ct).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Sessão {SessaoId}, sala {Sala}: {Desfecho}.")]
    private static partial void RegistrarDesfecho(ILogger logger, Guid sessaoId, string sala, string desfecho);
}
