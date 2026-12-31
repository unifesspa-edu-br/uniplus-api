namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Data.Common;
using System.Security.Cryptography;
using System.Text;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

/// <summary>
/// Conta as consultas de conta de cada pessoa em <c>selecao.limites_de_consulta_de_conta</c>. A reserva é uma só
/// instrução que insere a primeira contagem ou soma uma consulta, e que recomeça do zero quando o período vencido; o
/// instante e o que falta para vencer são do próprio PostgreSQL. A quantidade permitida e a duração são as da configuração
/// no instante em que o período começa, e valem até ele vencer. Ela usa uma conexão à parte, em confirmação automática:
/// nenhuma transação da requisição a segura, e nenhuma trava fica aberta enquanto a busca espera o provedor de identidade.
/// </summary>
internal sealed partial class LimiteDeConsultasDeContaNoPostgres : ILimiteDeConsultasDeConta, IRemocaoDosLimitesDeConsultaVencidos
{
    private const string Tabela = $"{SelecaoContribuicao.NomeDoEsquema}.{LimiteDeConsultaDeContaRecordConfiguration.NomeDaTabela}";

    // A quantidade passa do limite em um e para aí: a consulta recusada por excesso não aumenta a contagem sem fim.
    // O limite e o vencimento são os guardados quando o período começou: mudança da configuração vale só a partir do
    // período seguinte. statement_timestamp() é o instante da instrução, o mesmo em todas as comparações dela.
    private const string ComandoDaReserva = $"""
        INSERT INTO {Tabela} AS l (resumo_da_conta, quantidade, quantidade_permitida, inicio_do_periodo, vence_em)
        VALUES (@resumo, 1, @limite, statement_timestamp(), statement_timestamp() + @duracao)
        ON CONFLICT (resumo_da_conta) DO UPDATE SET
            quantidade = CASE WHEN l.vence_em <= statement_timestamp() THEN 1 ELSE LEAST(l.quantidade + 1, l.quantidade_permitida + 1) END,
            quantidade_permitida = CASE WHEN l.vence_em <= statement_timestamp() THEN @limite ELSE l.quantidade_permitida END,
            inicio_do_periodo = CASE WHEN l.vence_em <= statement_timestamp() THEN statement_timestamp() ELSE l.inicio_do_periodo END,
            vence_em = CASE WHEN l.vence_em <= statement_timestamp() THEN statement_timestamp() + @duracao ELSE l.vence_em END
        RETURNING quantidade, quantidade_permitida, vence_em - statement_timestamp()
        """;

    // O bloqueio com SKIP LOCKED deixa de fora a linha que uma reserva está atualizando, e a condição é conferida de novo
    // sobre a versão confirmada da linha: a conta que consultou de novo depois do vencimento nunca é removida.
    private const string ComandoDaRemocao = $"""
        DELETE FROM {Tabela}
        WHERE resumo_da_conta IN (
            SELECT resumo_da_conta FROM {Tabela}
            WHERE vence_em <= statement_timestamp()
            FOR UPDATE SKIP LOCKED)
        """;

    private readonly UniPlusDbContext _context;
    private readonly IConfiguration _configuracao;
    private readonly IOptions<LimiteDeConsultasDeContaOptions> _opcoes;
    private readonly ILogger<LimiteDeConsultasDeContaNoPostgres> _logger;

    public LimiteDeConsultasDeContaNoPostgres(
        UniPlusDbContext context,
        IConfiguration configuracao,
        IOptions<LimiteDeConsultasDeContaOptions> opcoes,
        ILogger<LimiteDeConsultasDeContaNoPostgres> logger)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(opcoes);
        ArgumentNullException.ThrowIfNull(logger);

        _context = context;
        _configuracao = configuracao;
        _opcoes = opcoes;
        _logger = logger;
    }

    public async Task<ResultadoDaReservaDeConsulta> ReservarAsync(string emissor, string contaId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(emissor);
        ArgumentException.ThrowIfNullOrWhiteSpace(contaId);

        return await ReservarSemPropagarFalhaAsync(ResumoDa(emissor, contaId), cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> RemoverVencidosAsync(CancellationToken cancellationToken) =>
        await _context.Database.ExecuteSqlRawAsync(ComandoDaRemocao, cancellationToken).ConfigureAwait(false);

    private async Task<ResultadoDaReservaDeConsulta> ReservarSemPropagarFalhaAsync(string resumo, CancellationToken cancellationToken)
    {
        try
        {
            return await ReservarNoBancoAsync(resumo, _opcoes.Value, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception falha) when (falha is DbException or InvalidOperationException or TimeoutException)
        {
            LogReservaNaoConfirmada(_logger, falha.GetType().Name);
            return new ReservaNaoConfirmada();
        }
    }

    /// <summary>O resumo da conta de quem consulta: o identificador só é opaco com o emissor que o atribuiu.</summary>
    internal static string ResumoDa(string emissor, string contaId) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{emissor}\u001F{contaId}")));

    private async Task<ResultadoDaReservaDeConsulta> ReservarNoBancoAsync(
        string resumo, LimiteDeConsultasDeContaOptions opcoes, CancellationToken cancellationToken)
    {
        NpgsqlConnection conexao = new(UniPlusDbContextOptionsExtensions.ConnectionStringObrigatoria(
            _configuracao, UniPlusDbContextOptionsExtensions.NomeDaConexao));
        await using (conexao.ConfigureAwait(false))
        {
            await conexao.OpenAsync(cancellationToken).ConfigureAwait(false);
            NpgsqlCommand comando = ComandoDaReservaPara(conexao, resumo, opcoes);
            await using (comando.ConfigureAwait(false))
            {
                return await LerAsync(comando, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static NpgsqlCommand ComandoDaReservaPara(NpgsqlConnection conexao, string resumo, LimiteDeConsultasDeContaOptions opcoes)
    {
        NpgsqlCommand comando = new(ComandoDaReserva, conexao);
        comando.Parameters.AddWithValue("resumo", resumo);
        comando.Parameters.AddWithValue("duracao", opcoes.Duracao);
        comando.Parameters.AddWithValue("limite", opcoes.Quantidade);

        return comando;
    }

    private static async Task<ResultadoDaReservaDeConsulta> LerAsync(NpgsqlCommand comando, CancellationToken cancellationToken)
    {
        NpgsqlDataReader leitor = await comando.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        await using (leitor.ConfigureAwait(false))
        {
            if (!await leitor.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                return new ReservaNaoConfirmada();
            }

            int quantidade = leitor.GetInt32(0);
            int quantidadePermitida = leitor.GetInt32(1);
            TimeSpan restante = leitor.GetFieldValue<TimeSpan>(2);

            return quantidade <= quantidadePermitida ? new ConsultaReservada() : new LimiteDeConsultasExcedido(restante);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A reserva da consulta de conta não foi confirmada ({TipoDaFalha}).")]
    private static partial void LogReservaNaoConfirmada(ILogger logger, string tipoDaFalha);
}
