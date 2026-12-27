namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using System.Data;
using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

public sealed class RegistroDePedidosDeEmailTests
{
    [Fact]
    public async Task RegistrarAsync_SemTransacao_RecusaAntesDeCifrar()
    {
        await using Contexto contexto = new();
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        RegistroDePedidosDeEmail registro = new(contexto, cifra, TimeProvider.System, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()));
        EnviarEmail email = new(Guid.NewGuid(), "helena@example.org", "Aviso", "Olá", "<p>Olá</p>", "perfil.perfil_suspenso");
        Func<Task> registrar = async () => await registro.RegistrarAsync([email], default);
        await registrar.Should().ThrowAsync<InvalidOperationException>();
        await cifra.DidNotReceive().EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegistrarAsync_FalhaDaCifra_NaoGrava()
    {
        (DbConnection conexao, DbTransaction transacao) = ConexaoComTransacao();
        await using Contexto contexto = new(conexao);
        await contexto.Database.UseTransactionAsync(transacao);
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new byte[] { 1 }), _ => throw new InvalidOperationException("Falha de cifra."));
        RegistroDePedidosDeEmail registro = new(contexto, cifra, TimeProvider.System, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()));
        Func<Task> registrar = async () => await registro.RegistrarAsync([Mensagem(), Mensagem()], default);
        await registrar.Should().ThrowAsync<FalhaNaCifraDoPedidoDeEmailException>();
        conexao.DidNotReceive().CreateCommand();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConverterAsync_SemTransacao_RecusaMesmoVazia(bool vazia)
    {
        await using Contexto contexto = new();
        RegistroDePedidosDeEmail registro = new(contexto, Substitute.For<IUniPlusEncryptionService>(), TimeProvider.System, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()));
        object[] mensagens = vazia ? [] : [Mensagem()];
        Func<Task> converter = async () => await registro.ConverterAsync(mensagens, default);
        await converter.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task CancelarNaoIniciadosAsync_SemTransacao_RecusaMesmoVazio()
    {
        await using Contexto contexto = new();
        RegistroDePedidosDeEmail registro = new(contexto, Substitute.For<IUniPlusEncryptionService>(), TimeProvider.System, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()));
        Func<Task> cancelar = async () => await registro.CancelarNaoIniciadosAsync([], default);
        await cancelar.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task CancelarNaoIniciadosAsync_SemPedidos_NaoConsultaOBanco()
    {
        (DbConnection conexao, DbTransaction transacao) = ConexaoComTransacao();
        await using Contexto contexto = new(conexao);
        await contexto.Database.UseTransactionAsync(transacao);
        RegistroDePedidosDeEmail registro = new(contexto, Substitute.For<IUniPlusEncryptionService>(), TimeProvider.System, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()));

        int cancelados = await registro.CancelarNaoIniciadosAsync([], default);

        cancelados.Should().Be(0);
        conexao.DidNotReceive().CreateCommand();
    }

    [Fact]
    public async Task CancelarNaoIniciadosAsync_ComPedidos_DevolveQuantosForamCancelados()
    {
        ConexaoDeTeste conexao = new([2]);
        DbTransaction transacao = Substitute.For<DbTransaction>();
        transacao.Connection.Returns(conexao);
        await using Contexto contexto = new(conexao);
        await contexto.Database.UseTransactionAsync(transacao);
        RegistroDePedidosDeEmail registro = RegistroParaConversao(contexto);

        int cancelados = await registro.CancelarNaoIniciadosAsync([Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()], default);

        cancelados.Should().Be(2);
    }

    [Fact]
    public async Task ConverterAsync_MensagensIntercaladas_PreservaOrdemEIgnoraDuplicata()
    {
        EnviarEmail primeiro = Mensagem();
        EnviarEmail segundo = Mensagem();
        await using Contexto contexto = await ContextoParaConversaoAsync(primeiro.MensagemId, segundo.MensagemId);
        RegistroDePedidosDeEmail registro = RegistroParaConversao(contexto);
        object outra = new();

        IReadOnlyList<object> resultado = await registro.ConverterAsync([outra, primeiro, primeiro, "outra", segundo], default);

        resultado.Should().Equal(outra, new EntregarEmail(primeiro.MensagemId, primeiro.Finalidade), "outra", new EntregarEmail(segundo.MensagemId, segundo.Finalidade));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ConverterAsync_PrazoCurtoSemReserva_EnviaParaFilaComum(int total)
    {
        EnviarEmail email = Mensagem() with { Finalidade = "teste.codigo" };
        await using Contexto contexto = await ContextoParaConversaoAsync(email.MensagemId, Guid.NewGuid());
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(new byte[] { 1 }));
        RegistroDePedidosDeEmail registro = new(contexto, cifra, TimeProvider.System, new([new ModuloDeTeste()]), Options.Create(new EmailSmtpOptions { EnviosSimultaneos = total }));
        IReadOnlyList<object> resultado = await registro.ConverterAsync([email], default);
        resultado.Should().ContainSingle().Which.Should().Be(new EntregarEmail(email.MensagemId, email.Finalidade));
    }

    private sealed class ModuloDeTeste : IFinalidadesDeEmailDoModulo
    {
        public string Modulo => "Teste";
        public IReadOnlyCollection<string> Finalidades => ["teste.codigo"];
        public IReadOnlyDictionary<string, TimeSpan> PrazosCurtos => new Dictionary<string, TimeSpan>(StringComparer.Ordinal) { ["teste.codigo"] = TimeSpan.FromMinutes(15) };
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Registro_FinalidadeDesconhecida_RecusaLoteAntesDeCifrarOuGravar(bool converter)
    {
        (DbConnection conexao, DbTransaction transacao) = ConexaoComTransacao();
        await using Contexto contexto = new(conexao);
        await contexto.Database.UseTransactionAsync(transacao);
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        RegistroDePedidosDeEmail registro = new(contexto, cifra, TimeProvider.System, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()));
        EnviarEmail invalido = Mensagem() with { Finalidade = "texto.livre" };
        Func<Task> acao = converter
            ? async () => await registro.ConverterAsync([Mensagem(), invalido, Mensagem()], default)
            : async () => await registro.RegistrarAsync([Mensagem(), invalido, Mensagem()], default);
        (await acao.Should().ThrowAsync<ArgumentException>()).Which.Message.Should().StartWith("Há finalidades de e-mail fora do catálogo.");
        await cifra.DidNotReceive().EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
        conexao.DidNotReceive().CreateCommand();
    }

    private static async Task<Contexto> ContextoParaConversaoAsync(Guid primeiro, Guid segundo)
    {
        ConexaoDeTeste conexao = new([primeiro, null, segundo]);
        DbTransaction transacao = Substitute.For<DbTransaction>();
        transacao.Connection.Returns(conexao);
        Contexto contexto = new(conexao);
        await contexto.Database.UseTransactionAsync(transacao);
        return contexto;
    }

    private static RegistroDePedidosDeEmail RegistroParaConversao(Contexto contexto)
    {
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(new byte[] { 1 }));
        return new RegistroDePedidosDeEmail(contexto, cifra, TimeProvider.System, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()));
    }

    private static (DbConnection, DbTransaction) ConexaoComTransacao()
    {
        DbConnection conexao = Substitute.For<DbConnection>();
        conexao.State.Returns(ConnectionState.Open);
        DbTransaction transacao = Substitute.For<DbTransaction>();
        transacao.Connection.Returns(conexao);
        return (conexao, transacao);
    }

    private static EnviarEmail Mensagem() => new(Guid.NewGuid(), "helena@example.org", "Aviso", "Olá", "<p>Olá</p>", "perfil.perfil_suspenso");

    private sealed class ConexaoDeTeste(object?[] resultados) : DbConnection
    {
        private readonly Queue<object?> _resultados = new(resultados);
        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string ConnectionString { get; set; } = string.Empty;
        public override string Database => "teste";
        public override string DataSource => "teste";
        public override string ServerVersion => "1";
        public override ConnectionState State => ConnectionState.Open;
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        public override void Close() { }
        public override void Open() { }
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
        protected override DbCommand CreateDbCommand() => new ComandoDeTeste(this, _resultados);
    }

    private sealed class ComandoDeTeste(DbConnection conexao, Queue<object?> resultados) : DbCommand
    {
        private readonly Npgsql.NpgsqlCommand _parametros = new();
        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string CommandText { get; set; } = string.Empty;
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; } = conexao;
        protected override DbParameterCollection DbParameterCollection => _parametros.Parameters;
        protected override DbTransaction? DbTransaction { get; set; }
        public override void Cancel() { }
        public override int ExecuteNonQuery() => Convert.ToInt32(resultados.Dequeue(), System.Globalization.CultureInfo.InvariantCulture);
        public override object? ExecuteScalar() => resultados.Dequeue();
        public override void Prepare() { }
        protected override DbParameter CreateDbParameter() => new Npgsql.NpgsqlParameter();
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();
    }

    private sealed class Contexto : UniPlusDbContext
    {
        private readonly DbConnection _conexao;

        public Contexto() : this(new Npgsql.NpgsqlConnection("Host=localhost;Database=teste")) { }
        public Contexto(DbConnection conexao) : base(new DbContextOptionsBuilder<Contexto>().UseNpgsql(conexao).Options) => _conexao = conexao;

        public override void Dispose()
        {
            base.Dispose();
            _conexao.Dispose();
        }

        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes => [];
    }
}
