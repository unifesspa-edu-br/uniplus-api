namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>A operação de assinantes em transação, como o pipeline a executa, e as leituras de conferência feitas direto no banco.</summary>
internal sealed class BancoDeAssinantes(ConfiguracaoDbFixture fixture)
{
    public const string CpfDeTeste = "52998224725";
    public const string EmailDeTeste = "fulana.de.tal@exemplo.test";
    public const string TelefoneDeTeste = "(94) 99999-0000";
    public const string TelefoneNormalizado = "94999990000";
    public const string Emissor = "https://identidade.exemplo.test/realms/uniplus";
    public const string Conta = "conta-0001";
    public const string FinalidadeDoConvite = "assinantes.convite-de-aceite";

    public UnidadeView Origem { get; } = Unidade("Centro de Processos Seletivos");

    public UnidadeView Destino { get; } = Unidade("Coordenação de Ingresso");

    public async Task LimparAsync()
    {
        await RegistrosDeAssinanteDeTeste.ApagarTudoAsync(fixture.ConnectionString);
        await ExecutarSqlAsync("DELETE FROM plataforma.pedidos_de_email");
    }

    public async Task<AssinanteDto> CadastrarAsync()
    {
        AssinanteDto? cadastrada = null;
        await ExecutarAsync(
            async (repositorio, convite, contexto) =>
            {
                (Result<AssinanteDto> resposta, _) = await CadastrarAssinanteCommandHandler.Handle(
                    new(Origem.Id, "Fulana de Tal", CpfDeTeste, EmailDeTeste, TelefoneDeTeste), repositorio, convite, contexto, CancellationToken.None);
                cadastrada = resposta.Value;
                return resposta.IsSuccess;
            });
        return cadastrada ?? throw new InvalidOperationException("O cadastro de teste não foi gravado.");
    }

    public async Task<DesfechoDaOperacao> ExecutarAsync(
        OperacaoDeAssinantes operacao,
        Func<IRepositorioDosAssinantes, IRepositorioDosAssinantes>? envolver = null)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext(userId: null);
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync();
        IRepositorioDosAssinantes repositorio = new RepositorioDosAssinantes(contexto, fixture.Cifra, fixture.IndiceCego);
        try
        {
            bool gravou = await operacao(envolver is null ? repositorio : envolver(repositorio), Convite(contexto), contexto);
            await (gravou ? transacao.CommitAsync() : transacao.RollbackAsync());
            return new(gravou, null);
        }
        catch (DbUpdateConcurrencyException conflito)
        {
            await transacao.RollbackAsync();
            return new(false, conflito);
        }
    }

    public async Task<PessoaCadastradaParaAssinar> LerAsync(Guid id)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext(userId: null);
        RepositorioDosAssinantes repositorio = new(contexto, fixture.Cifra, fixture.IndiceCego);
        return await repositorio.ObterPorIdNaUnidadeAsync(id, Origem.Id, CancellationToken.None)
            ?? throw new InvalidOperationException("Cadastro de teste não encontrado.");
    }

    public RepositorioDosAssinantes Repositorio(UniPlusDbContext contexto) => new(contexto, fixture.Cifra, fixture.IndiceCego);

    public async Task<ConfirmarAceiteDeAssinanteCommand> ComandoDeAceiteAsync(Guid id)
    {
        PessoaCadastradaParaAssinar pessoa = await LerAsync(id);
        return new(pessoa.ReferenciaDoConvite, CpfDeTeste, Emissor, Conta, new(FormaDoIfMatch.Informada, pessoa.Aceite.RevisaoAtual));
    }

    public async Task<Guid> PedidoDoAvisoAsync(Guid id) =>
        (Guid)(await EscalarAsync("SELECT aviso_de_aceite_id FROM configuracao.cadastros_de_assinantes WHERE id = @id", new NpgsqlParameter("id", id))
            ?? throw new InvalidOperationException("O cadastro não tem aviso em aberto."));

    public async Task<SituacaoDoPedidoDeEmail> SituacaoDoPedidoAsync(Guid pedido) =>
        (SituacaoDoPedidoDeEmail)Convert.ToInt32(
            await EscalarAsync("SELECT situacao FROM plataforma.pedidos_de_email WHERE id = @id", new NpgsqlParameter("id", pedido)),
            System.Globalization.CultureInfo.InvariantCulture);

    public async Task<long> QuantidadeDePedidosAsync() =>
        Convert.ToInt64(await EscalarAsync("SELECT count(*) FROM plataforma.pedidos_de_email"), System.Globalization.CultureInfo.InvariantCulture);

    public async Task<(string? Conta, Guid UnidadeId)> ContaEUnidadeAsync(Guid id)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("SELECT conta_codigo, unidade_id FROM configuracao.cadastros_de_assinantes WHERE id = @id", conexao);
        comando.Parameters.AddWithValue("id", id);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        await leitor.ReadAsync();
        return (leitor.IsDBNull(0) ? null : leitor.GetString(0), leitor.GetGuid(1));
    }

    public async Task<byte[][]> ColunasCifradasAsync(Guid id)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(
            "SELECT cpf_cifrado, cpf_indice_cego, email_cifrado, telefone_cifrado FROM configuracao.cadastros_de_assinantes WHERE id = @id", conexao);
        comando.Parameters.AddWithValue("id", id);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        await leitor.ReadAsync();
        return [.. Enumerable.Range(0, 4).Select(coluna => (byte[])leitor[coluna])];
    }

    private ConviteDeAceiteDoAssinante Convite(UniPlusDbContext contexto)
    {
        IUnidadeReader unidades = Substitute.For<IUnidadeReader>();
        unidades.ObterPorIdSemCacheAsync(Origem.Id, Arg.Any<CancellationToken>()).Returns(Origem);
        unidades.ObterPorIdSemCacheAsync(Destino.Id, Arg.Any<CancellationToken>()).Returns(Destino);
        CatalogoDeFinalidadesDeEmail catalogo = new([new FinalidadesDoConviteDeTeste()]);
        RegistroDePedidosDeEmail registro = new(contexto, fixture.Cifra, TimeProvider.System, catalogo, Options.Create(new EmailSmtpOptions()));
        return new(unidades, registro, Options.Create(new OpcoesDoConviteDeAssinante { BaseUrl = "https://uniplus.exemplo.test/assinantes/aceite" }));
    }

    private async Task ExecutarSqlAsync(string sql)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        await comando.ExecuteNonQueryAsync();
    }

    private async Task<object?> EscalarAsync(string sql, params NpgsqlParameter[] parametros)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        comando.Parameters.AddRange(parametros);
        return await comando.ExecuteScalarAsync();
    }

    private static UnidadeView Unidade(string nome) =>
        new(Guid.CreateVersion7(), "UNID", "0001", "unidade", nome, null, "ADMINISTRATIVA", false, null);

    private sealed class FinalidadesDoConviteDeTeste : IFinalidadesDeEmailDoModulo
    {
        public string Modulo => "Configuracao";

        public IReadOnlyCollection<string> Finalidades { get; } = [FinalidadeDoConvite];
    }
}

/// <summary>Se a operação gravou e, quando perdeu a corrida, o conflito de versão da linha que a recusou.</summary>
internal sealed record DesfechoDaOperacao(bool Gravou, DbUpdateConcurrencyException? Conflito);

/// <summary>Uma operação do cadastro de assinantes dentro da transação; devolve se ela gravou.</summary>
internal delegate Task<bool> OperacaoDeAssinantes(IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite, UniPlusDbContext contexto);
