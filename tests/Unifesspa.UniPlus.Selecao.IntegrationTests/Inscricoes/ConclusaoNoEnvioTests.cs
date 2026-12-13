namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDeInscricaoPublicada;
using static ProcessosDeInscricaoDeTeste;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ConclusaoNoEnvioTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDeInscricaoPublicada _cenario = new(fixture);

    [Fact]
    public async Task Enviar_Completo_GravaConclusaoComEnvio()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nameof(Enviar_Completo_GravaConclusaoComEnvio));
        (_, InscricaoDto inscricao) = await _cenario.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);
        (await _cenario.EnviarAsync(db, processo.Id, PedidoDeEnvio(processo, new Dictionary<string, System.Text.Json.JsonElement>()), inscricao.ETag, "00000801")).IsSuccess.Should().BeTrue();
        await using UniPlusDbContext leitura = _cenario.CriarDbContext();
        DateTimeOffset instante = DentroDoPeriodo.GetUtcNow();
        (await leitura.ConclusoesDeFase.Where(c => c.InscricaoId == inscricao.Id).Select(c => c.ConcluidaEm).ToListAsync()).Should().ContainSingle().Which.Should().Be(instante);
        (await leitura.PreenchimentosDoFormulario.Where(p => p.InscricaoId == inscricao.Id && p.EnviadoEm != null).Select(p => p.EnviadoEm).ToListAsync())
            .Should().NotBeEmpty().And.OnlyContain(enviadoEm => enviadoEm == instante);
    }

    [Fact]
    public async Task Enviar_FalhaNaGravacao_NaoGravaConclusaoNemEnvio()
    {
        await using UniPlusDbContext preparo = _cenario.CriarDbContext();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nameof(Enviar_FalhaNaGravacao_NaoGravaConclusaoNemEnvio));
        (_, InscricaoDto inscricao) = await _cenario.PublicarEIniciarAsync(preparo, processo, PersonasDeTeste.FernandaDrumond);
        FalhaAposInserirConclusao falha = new();
        await using UniPlusDbContext db = CriarDbContext(falha);
        Func<Task> enviar = async () => await _cenario.EnviarAsync(db, processo.Id, PedidoDeEnvio(processo, new Dictionary<string, System.Text.Json.JsonElement>()), inscricao.ETag, "00000802");
        (await enviar.Should().ThrowAsync<DbUpdateException>()).Which.InnerException.Should().BeOfType<InvalidOperationException>()
            .Which.Message.Should().Be("Falha simulada após a inserção da conclusão.");
        falha.ConclusaoInserida.Should().BeTrue();
        await ConferirReversaoAsync(inscricao.Id);
    }

    private async Task ConferirReversaoAsync(Guid inscricaoId)
    {
        await using UniPlusDbContext leitura = _cenario.CriarDbContext();
        (await leitura.ConclusoesDeFase.AnyAsync(c => c.InscricaoId == inscricaoId)).Should().BeFalse();
        (await leitura.PreenchimentosDoFormulario.AnyAsync(p => p.InscricaoId == inscricaoId && p.EnviadoEm != null)).Should().BeFalse();
        (await leitura.ComprovantesInscricao.AnyAsync(c => c.InscricaoId == inscricaoId)).Should().BeFalse();
    }

    private MonolitoDbContext CriarDbContext(DbCommandInterceptor interceptor)
    {
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>(
            UniPlusDbContextOptionsExtensions.BuildDesignTimeOptions<MonolitoDbContext>(UniPlusDbContext.EsquemaDaPlataforma))
            .UseNpgsql(fixture.ConnectionString, postgres => postgres.MaxBatchSize(1)).AddInterceptors(interceptor).Options;
        return new MonolitoDbContext(opcoes);
    }

    private sealed class FalhaAposInserirConclusao : DbCommandInterceptor
    {
        public bool ConclusaoInserida { get; private set; }

        public override ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("INSERT INTO selecao.conclusoes_de_fase", StringComparison.OrdinalIgnoreCase))
            {
                ConclusaoInserida = true;
                throw new InvalidOperationException("Falha simulada após a inserção da conclusão.");
            }

            return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
        }
    }
}
