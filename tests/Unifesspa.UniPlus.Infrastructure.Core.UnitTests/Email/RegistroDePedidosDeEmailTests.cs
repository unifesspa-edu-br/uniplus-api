namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using System.Data;
using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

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
        RegistroDePedidosDeEmail registro = new(contexto, cifra, TimeProvider.System);
        EnviarEmail email = new(Guid.NewGuid(), "helena@example.org", "Aviso", "Olá", "<p>Olá</p>", "teste.aviso");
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
        RegistroDePedidosDeEmail registro = new(contexto, cifra, TimeProvider.System);
        Func<Task> registrar = async () => await registro.RegistrarAsync([Mensagem(), Mensagem()], default);
        await registrar.Should().ThrowAsync<InvalidOperationException>().WithMessage("Falha de cifra.");
        conexao.DidNotReceive().CreateCommand();
    }

    private static (DbConnection, DbTransaction) ConexaoComTransacao()
    {
        DbConnection conexao = Substitute.For<DbConnection>();
        conexao.State.Returns(ConnectionState.Open);
        DbTransaction transacao = Substitute.For<DbTransaction>();
        transacao.Connection.Returns(conexao);
        return (conexao, transacao);
    }

    private static EnviarEmail Mensagem() => new(Guid.NewGuid(), "helena@example.org", "Aviso", "Olá", "<p>Olá</p>", "teste.aviso");

    private sealed class Contexto : UniPlusDbContext
    {
        public Contexto() : this(new Npgsql.NpgsqlConnection("Host=localhost;Database=teste")) { }
        public Contexto(DbConnection conexao) : base(new DbContextOptionsBuilder<Contexto>().UseNpgsql(conexao).Options) { }
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes => [];
    }
}
