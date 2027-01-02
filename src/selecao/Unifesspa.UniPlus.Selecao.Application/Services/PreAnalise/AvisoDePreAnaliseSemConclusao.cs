namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using System.Runtime.CompilerServices;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Os avisos, por e-mail, das pré-análises que ainda impedem o novo envio perto do fim do prazo. Cada banca é lida num escopo próprio,
/// fora da transação de quem registra os pedidos: a falha de uma não impede as demais.
/// </summary>
public sealed partial class AvisoDePreAnaliseSemConclusao(
    IServiceScopeFactory escopos, TimeProvider relogio, IOptions<AvisoDePreAnaliseSemConclusaoOptions> opcoes,
    ILogger<AvisoDePreAnaliseSemConclusao> logger)
{
    /// <returns>Os e-mails do momento atual, na ordem do identificador. Quem registra o pedido descarta o que já foi pedido.</returns>
    public async Task<IReadOnlyList<EnviarEmail>> MontarAsync(CancellationToken cancellationToken)
    {
        MomentosDoAviso momentos =
            new(relogio.GetUtcNow(), opcoes.Value.PrimeiraAntecedencia, opcoes.Value.SegundaAntecedencia);
        List<EnviarEmail> emails = [];
        foreach (BancaNaChamada banca in await BancasAsync(cancellationToken).ConfigureAwait(false))
        {
            emails.AddRange(await DaBancaAsync(banca, momentos, cancellationToken).ConfigureAwait(false));
        }

        // Duas cópias da aplicação registram na mesma ordem, e uma não fica à espera da outra em sentidos opostos.
        return [.. emails.OrderBy(static email => email.MensagemId)];
    }

    private Task<IReadOnlyList<BancaNaChamada>> BancasAsync(CancellationToken cancellationToken) => EmEscopoAsync(
        servicos => servicos.GetRequiredService<IAvaliacoesDaConvocacaoRepository>()
            .ListarBancasEChamadasComCadastroEmAnaliseAsync(cancellationToken));

    private async Task<IReadOnlyList<EnviarEmail>> DaBancaAsync(
        BancaNaChamada banca, MomentosDoAviso momentos, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return await EmEscopoAsync(servicos => servicos.GetRequiredService<AvisosDaPreAnaliseDaBanca>()
                .MontarAsync(banca, momentos, cancellationToken)).ConfigureAwait(false);
        }
        catch (Exception erro)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LogFalhaNaBanca(logger, banca.BancaId, banca.ChamadaId, erro.GetType().Name);
            return [];
        }
    }

    private async Task<T> EmEscopoAsync<T>(Func<IServiceProvider, Task<T>> ler)
    {
        using IDisposable suspensao = AmbienteDoPedido.Suspender();
        AsyncServiceScope escopo = escopos.CreateAsyncScope();
        await using ConfiguredAsyncDisposable descarte = escopo.ConfigureAwait(false);
        return await ler(escopo.ServiceProvider).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Falha ao montar o aviso de pré-análise da banca {BancaId} na chamada {ChamadaId}; tipo: {TipoDaFalha}")]
    private static partial void LogFalhaNaBanca(ILogger logger, Guid bancaId, Guid chamadaId, string tipoDaFalha);
}
