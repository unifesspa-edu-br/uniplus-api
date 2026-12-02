namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConferenciaAntesDaLeituraTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ObterAsync_OutroDono_RecusaAntesDeLerConteudo(bool mesmoCpf)
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await new CenarioDaInscricaoGravada(fixture).GravarAsync(inscricao);
        IUserContext usuario = UsuarioDeOutraConta(mesmoCpf);
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        ApenasConsultaDaConta guarda = new();
        await using MonolitoDbContext contexto = ContextoComGuarda(guarda);
        guarda.ConsultaPermitida = ConsultaDaConta(contexto, inscricao.Id);
        InscricaoDoDono servico = new(RepositoriosDaInscricaoDeTeste.Inscricoes(contexto, fixture, cifra), usuario);

        Result<Inscricao> resultado = await servico.ObterAsync(inscricao.Id, CancellationToken.None);

        resultado.Error!.Code.Should().Be(mesmoCpf ? "Inscricao.DonoDivergente" : "Inscricao.NaoEncontrada");
        await cifra.DidNotReceiveWithAnyArgs().DecryptAsync(default!, default!, default);
        guarda.Consultas.Should().Be(1);
    }

    private static IUserContext UsuarioDeOutraConta(bool mesmoCpf)
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Cpf.Returns((mesmoCpf ? PersonasDeTeste.FernandaDrumond : PersonasDeTeste.KevinCarvalho).Valor);
        usuario.UserId.Returns("outra-conta");
        return usuario;
    }

    [Fact]
    public async Task Guarda_ConsultaDeRespostas_RecusaAntesDaLeitura()
    {
        ApenasConsultaDaConta guarda = new();
        await using MonolitoDbContext contexto = ContextoComGuarda(guarda);
        guarda.ConsultaPermitida = ConsultaDaConta(contexto, Guid.CreateVersion7());

        Func<Task> ler = async () => await contexto.RespostasDaInscricao.FirstOrDefaultAsync();

        await ler.Should().ThrowAsync<InvalidOperationException>();
    }

    private static string ConsultaDaConta(UniPlusDbContext contexto, Guid id)
    {
        byte[] indice = [0];
        string sql = contexto.Inscricoes.AsNoTracking()
            .Where(r => r.Id == id && r.CpfIndice.SequenceEqual(indice))
            .Select(static r => r.ContaId).Take(1).ToQueryString();
        return sql[sql.IndexOf("SELECT", StringComparison.Ordinal)..].Trim().Replace("LIMIT @p", "LIMIT 1", StringComparison.Ordinal);
    }

    private MonolitoDbContext ContextoComGuarda(ApenasConsultaDaConta guarda)
    {
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>(
                UniPlusDbContextOptionsExtensions.BuildDesignTimeOptions<MonolitoDbContext>(UniPlusDbContext.EsquemaDaPlataforma))
            .UseNpgsql(fixture.ConnectionString).AddInterceptors(guarda).Options;
        return new MonolitoDbContext(opcoes);
    }

    private sealed class ApenasConsultaDaConta : DbCommandInterceptor
    {
        public string ConsultaPermitida { get; set; } = string.Empty;

        public int Consultas { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (++Consultas > 1 || !string.Equals(command.CommandText.Trim(), ConsultaPermitida, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("A consulta tentou ler conteúdo antes da conferência do dono.");
            }

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
