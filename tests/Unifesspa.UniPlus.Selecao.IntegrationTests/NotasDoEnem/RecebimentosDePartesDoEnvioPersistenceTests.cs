namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

[Trait("Category", "Integration")]
public sealed class RecebimentosDePartesDoEnvioPersistenceTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact]
    public async Task AdicionarAsync_RecebimentoValido_GravaEReleTodosOsCampos()
    {
        (Guid Envio, Guid Importacao, Guid OutraImportacao) dados = await PrepararAsync();
        RecebimentoDeParteDoEnvio recebimento = Criar(dados.Envio, 1, dados.Importacao);
        await using (UniPlusDbContext contexto = fixture.CreateDbContext())
        {
            await new RecebimentoDeParteDoEnvioRepository(contexto).AdicionarAsync(recebimento);
            await contexto.SaveChangesAsync();
        }
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        RecebimentoDeParteDoEnvio? encontrado = await new RecebimentoDeParteDoEnvioRepository(leitura).ObterAsync(dados.Envio, 1, dados.Importacao);
        encontrado.Should().BeEquivalentTo(recebimento);
        (await new RecebimentoDeParteDoEnvioRepository(leitura).ObterAsync(dados.Envio, 2, dados.Importacao)).Should().BeNull();
    }

    [Fact]
    public async Task AdicionarAsync_MesmoEnvioParteEImportacao_ViolaUnicidade()
    {
        (Guid Envio, Guid Importacao, Guid OutraImportacao) dados = await PrepararAsync();
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        var repositorio = new RecebimentoDeParteDoEnvioRepository(contexto);
        await repositorio.AdicionarAsync(Criar(dados.Envio, 1, dados.Importacao));
        await contexto.SaveChangesAsync();
        await repositorio.AdicionarAsync(Criar(dados.Envio, 1, dados.Importacao));
        Func<Task> salvar = () => contexto.SaveChangesAsync();
        (await salvar.Should().ThrowAsync<DbUpdateException>()).Which.InnerException.Should().BeOfType<PostgresException>()
            .Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task AdicionarAsync_OutraParteOuImportacao_AceitaAmbos()
    {
        (Guid Envio, Guid Importacao, Guid OutraImportacao) dados = await PrepararAsync();
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        var repositorio = new RecebimentoDeParteDoEnvioRepository(contexto);
        await repositorio.AdicionarAsync(Criar(dados.Envio, 1, dados.Importacao));
        await repositorio.AdicionarAsync(Criar(dados.Envio, 2, dados.Importacao));
        await repositorio.AdicionarAsync(Criar(dados.Envio, 1, dados.OutraImportacao));
        (await contexto.SaveChangesAsync()).Should().Be(3);
    }

    [Fact]
    public async Task AdicionarAsync_EnvioInexistente_ViolaChaveEstrangeira()
    {
        (Guid Envio, Guid Importacao, Guid OutraImportacao) dados = await PrepararAsync();
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        await new RecebimentoDeParteDoEnvioRepository(contexto).AdicionarAsync(Criar(Guid.NewGuid(), 1, dados.Importacao));
        Func<Task> salvar = () => contexto.SaveChangesAsync();
        (await salvar.Should().ThrowAsync<DbUpdateException>()).Which.InnerException.Should().BeOfType<PostgresException>()
            .Which.SqlState.Should().Be(PostgresErrorCodes.ForeignKeyViolation);
    }

    private async Task<(Guid Envio, Guid Importacao, Guid OutraImportacao)> PrepararAsync()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        var geracao = GeracaoDeEnvioAoInep.Registrar(new(escopo.ProcessoId, escopo.EtapaId, Edicao),
            escopo.Origem, "INEP_ENVIO", "v1", Hash, new("conta-ficticia", null, DateTimeOffset.UnixEpoch), [inscricao]);
        LoteDeNotasDoEnem primeira = NovoLote(escopo, ComNota(), Hash, DateTimeOffset.UnixEpoch);
        LoteDeNotasDoEnem segunda = NovoLote(escopo, ComNota(), new string('b', 64), DateTimeOffset.UnixEpoch);
        await SalvarAsync(fixture, primeira, segunda);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        await new GeracaoDeEnvioAoInepRepository(contexto).AdicionarAsync(geracao);
        await contexto.SaveChangesAsync();
        return (geracao.Id, primeira.Id, segunda.Id);
    }

    private static RecebimentoDeParteDoEnvio Criar(Guid envio, int parte, Guid importacao) =>
        RecebimentoDeParteDoEnvio.Registrar(envio, parte, importacao, new("conta-ficticia", "Nome fictício", DateTimeOffset.UnixEpoch));
}
