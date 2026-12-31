namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

public sealed class ReservaComTransacaoAbertaTests(ProcessoSeletivoDbFixture banco) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Reservar_ContextoComConexaoDeTransacaoAberta_ConfirmaForaDaTransacao()
    {
        await ExigirSenhaAsync(banco.ConnectionString);
        await using NpgsqlConnection conexao = new(banco.ConnectionString);
        await conexao.OpenAsync();
        new NpgsqlConnectionStringBuilder(conexao.ConnectionString).Password.Should().BeNullOrEmpty();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await using UniPlusDbContext contexto = banco.CreateDbContext();
        contexto.Database.SetDbConnection(conexao);
        string conta = $"conta-{Guid.NewGuid():N}";
        (await Adaptador(contexto).ReservarAsync("emissor-de-teste", conta, CancellationToken.None)).Should().BeOfType<ConsultaReservada>();
        await transacao.RollbackAsync();
        await ConferirReservaAsync(conta);
    }

    private LimiteDeConsultasDeContaNoPostgres Adaptador(UniPlusDbContext contexto)
    {
        IConfiguration configuracao = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:UniPlusDb"] = banco.ConnectionString }).Build();
        return new(contexto, configuracao,
            Options.Create(new LimiteDeConsultasDeContaOptions { Quantidade = 5, Duracao = TimeSpan.FromMinutes(30) }),
            NullLogger<LimiteDeConsultasDeContaNoPostgres>.Instance);
    }

    private async Task ConferirReservaAsync(string conta)
    {
        await using UniPlusDbContext contexto = banco.CreateDbContext();
        int quantidade = await contexto.Database.SqlQuery<int>(
            $"SELECT quantidade AS \"Value\" FROM selecao.limites_de_consulta_de_conta WHERE resumo_da_conta = {LimiteDeConsultasDeContaNoPostgres.ResumoDa("emissor-de-teste", conta)}").SingleAsync();
        quantidade.Should().Be(1);
    }

    internal static async Task ExigirSenhaAsync(string cadeia)
    {
        NpgsqlConnectionStringBuilder semSenha = new(cadeia) { Password = null, Pooling = false };
        await using NpgsqlConnection conexao = new(semSenha.ConnectionString);
        Func<Task> abrir = () => conexao.OpenAsync();
        await abrir.Should().ThrowAsync<NpgsqlException>();
    }
}
