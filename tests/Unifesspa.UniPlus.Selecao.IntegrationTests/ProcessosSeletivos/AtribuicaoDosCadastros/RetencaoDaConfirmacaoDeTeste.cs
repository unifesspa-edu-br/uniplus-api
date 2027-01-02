namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Data.Common;
using System.Globalization;
using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore.Diagnostics;

/// <summary>
/// Segura a confirmação da transação de um pedido depois que ela já gravou, com os bloqueios que ela mantém até confirmar. Só a transação que
/// enxerga a linha esperada, e que portanto a gravou, é retida, uma única vez.
/// </summary>
internal sealed class RetencaoDaConfirmacaoDeTeste : DbTransactionInterceptor
{
    private const string EnvioDaConvocacao =
        "SELECT count(*) FROM selecao.preenchimentos_do_formulario WHERE convocacao_id = @id AND situacao = 'ENVIADO'";

    // Negativo ou zero enquanto a convocação tem só o comprovante do primeiro envio.
    private const string ReenvioDaConvocacao = "SELECT count(*) - 1 FROM selecao.comprovantes_inscricao WHERE convocacao_id = @id";

    private const string AtribuicaoDoCadastro = "SELECT count(*) FROM selecao.atribuicoes_da_avaliacao WHERE avaliacao_id = @id";

    // Negativo ou zero enquanto o cadastro tem só a atribuição com que quem confere o assumiu.
    private const string RedistribuicaoDoCadastro =
        "SELECT count(*) - 1 FROM selecao.atribuicoes_da_avaliacao WHERE avaliacao_id = @id";

    private const string ConclusaoDoCadastro = "SELECT count(*) FROM selecao.conclusoes_da_pre_analise WHERE avaliacao_id = @id";

    private const string ReaberturaDoCadastro =
        "SELECT count(*) FROM selecao.reaberturas_da_pre_analise r JOIN selecao.conclusoes_da_pre_analise c ON c.id = r.conclusao_id WHERE c.avaliacao_id = @id";

    private static readonly TimeSpan PrazoDoPedido = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan LimiteDaRetencao = TimeSpan.FromSeconds(90);

    private readonly TaskCompletionSource _retida = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _liberada = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly string _consulta;
    private readonly Guid _id;
    private int _reteve;

    private RetencaoDaConfirmacaoDeTeste(string consulta, Guid id) => (_consulta, _id) = (consulta, id);

    internal static RetencaoDaConfirmacaoDeTeste DoEnvio(Guid convocacaoId) => new(EnvioDaConvocacao, convocacaoId);

    // Depois do primeiro envio o formulário já está enviado, e reter pelo envio seguraria qualquer gravação, até a da partida do host.
    internal static RetencaoDaConfirmacaoDeTeste DoReenvio(Guid convocacaoId) => new(ReenvioDaConvocacao, convocacaoId);

    internal static RetencaoDaConfirmacaoDeTeste DaAssuncao(Guid cadastro) => new(AtribuicaoDoCadastro, cadastro);

    internal static RetencaoDaConfirmacaoDeTeste DaRedistribuicao(Guid cadastro) => new(RedistribuicaoDoCadastro, cadastro);

    internal static RetencaoDaConfirmacaoDeTeste DaConclusao(Guid cadastro) => new(ConclusaoDoCadastro, cadastro);

    internal static RetencaoDaConfirmacaoDeTeste DaReabertura(Guid cadastro) => new(ReaberturaDoCadastro, cadastro);

    /// <summary>
    /// Com o pedido retido antes de confirmar, roda a outra operação; depois solta o pedido e confere o status da resposta dele.
    /// </summary>
    internal async Task EnquantoRetidoAsync(Task<HttpResponseMessage> pedido, Func<Task> outraOperacao, HttpStatusCode esperado)
    {
        try
        {
            await AguardarRetidaAsync(pedido);
            await outraOperacao().WaitAsync(PrazoDoPedido);
            pedido.IsCompleted.Should().BeFalse();
        }
        finally
        {
            _liberada.TrySetResult();
        }

        using HttpResponseMessage resposta = await pedido.WaitAsync(PrazoDoPedido);
        resposta.StatusCode.Should().Be(esperado, await resposta.Content.ReadAsStringAsync());
    }

    public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        if (Volatile.Read(ref _reteve) == 0 && await GravouAsync(transaction, cancellationToken) && Interlocked.Exchange(ref _reteve, 1) == 0)
        {
            _retida.TrySetResult();
            await _liberada.Task.WaitAsync(LimiteDaRetencao, cancellationToken);
        }

        return result;
    }

    private async Task AguardarRetidaAsync(Task<HttpResponseMessage> pedido)
    {
        if (await Task.WhenAny(_retida.Task, pedido).WaitAsync(PrazoDoPedido) == pedido)
        {
            using HttpResponseMessage resposta = await pedido;
            throw new InvalidOperationException(
                $"O pedido terminou sem ser retido: {resposta.StatusCode} {await resposta.Content.ReadAsStringAsync()}");
        }
    }

    private async Task<bool> GravouAsync(DbTransaction transaction, CancellationToken cancellationToken)
    {
        await using DbCommand comando = transaction.Connection!.CreateCommand();
        comando.Transaction = transaction;
        comando.CommandText = _consulta;
        DbParameter parametro = comando.CreateParameter();
        parametro.ParameterName = "id";
        parametro.Value = _id;
        comando.Parameters.Add(parametro);
        return Convert.ToInt32(await comando.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) > 0;
    }
}
