namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed partial class AtualizacaoDasSalas(TomadaDaPosseDasSalas tomada, TrabalhoNaSala trabalho,
    RegistroDoTrabalhoNasSalas registro, ICifradorDeLinkDaSala cifrador, ILogger<AtualizacaoDasSalas> logger,
    EnvioDosConvites envio, TimeProvider relogio) : IAtualizacaoDasSalas
{
    public async Task<DateTimeOffset?> AtualizarAsync(AtualizarSalasDaSessao pedido, CancellationToken ct)
    {
        TomadaDaPosse tomadaDaPosse = await tomada.TomarAsync(pedido, ct).ConfigureAwait(false);
        if (tomadaDaPosse.Posse is not { } posse) return tomadaDaPosse.TentarEm;
        // Lê uma vez, só quando há sala para convidar.
        Lazy<Task<ConvidadosDaSessao?>> convidados = new(() => envio.LerAsync(pedido, posse, ct));
        ResultadoDaSala? entrevista = await TrabalharAsync(pedido.SessaoId, "entrevista", posse.Entrevista, convidados, ct).ConfigureAwait(false);
        ResultadoDaSala? discussao = await TrabalharAsync(pedido.SessaoId, "discussão", posse.Discussao, convidados, ct).ConfigureAwait(false);
        LinkDaSalaCifrado? linkEntrevista = await CifrarAsync(entrevista, ct).ConfigureAwait(false);
        LinkDaSalaCifrado? linkDiscussao = await CifrarAsync(discussao, ct).ConfigureAwait(false);
        return await registro.RegistrarAsync(pedido, posse, new(entrevista, discussao, linkEntrevista, linkDiscussao), ct).ConfigureAwait(false);
    }

    private async Task<ResultadoDaSala?> TrabalharAsync(Guid sessaoId, string sala, TrabalhoDaSala? pedido,
        Lazy<Task<ConvidadosDaSessao?>> leitura, CancellationToken ct)
    {
        if (pedido is null) return null;
        try
        {
            ResultadoDaSala resultado = pedido.Situacao == SituacaoDaSala.Pronta
                ? await EnviarAsync(sala, pedido, leitura, ct).ConfigureAwait(false)
                : await trabalho.ExecutarAsync(pedido, ct).ConfigureAwait(false);
            RegistrarResultado(sessaoId, sala, resultado.Desfecho);
            return resultado;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception erro) { return RegistrarErro(sessaoId, sala, pedido, erro); }
    }

    private async Task<ResultadoDaSala> EnviarAsync(string sala, TrabalhoDaSala pedido, Lazy<Task<ConvidadosDaSessao?>> leitura, CancellationToken ct)
    {
        ConvidadosDaSessao convidados = (await leitura.Value.ConfigureAwait(false))!;
        IReadOnlyCollection<string> enderecos = sala == "entrevista" ? convidados.DaEntrevista : convidados.DaDiscussao;
        return await envio.EnviarAsync(pedido, enderecos, convidados.FaltaEmailNaBanca, relogio, ct).ConfigureAwait(false);
    }

    private void RegistrarResultado(Guid sessaoId, string sala, DesfechoDoTrabalho resultado)
    {
        if (!logger.IsEnabled(LogLevel.Information)) return;
        string desfecho = resultado.ToString();
        RegistrarDesfecho(logger, sessaoId, sala, desfecho);
    }

    private ResultadoDaSala RegistrarErro(Guid sessaoId, string sala, TrabalhoDaSala pedido, Exception erro)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            string tipo = erro.GetType().Name;
            RegistrarDesfecho(logger, sessaoId, sala, tipo);
        }
        return new(DesfechoDoTrabalho.Incompleto, false, pedido.SalaId, null, false, false);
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
