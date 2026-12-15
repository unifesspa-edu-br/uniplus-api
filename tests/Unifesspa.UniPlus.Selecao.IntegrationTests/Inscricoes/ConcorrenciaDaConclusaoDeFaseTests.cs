namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ProcessosDeInscricaoDeTeste;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ConcorrenciaDaConclusaoDeFaseTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDeInscricaoPublicada _cenario = new(fixture);

    [Fact]
    public async Task DuasTransacoes_PreparamMesmaConclusao_ApenasUmaGrava()
    {
        await using UniPlusDbContext primeira = _cenario.CriarDbContext();
        InscricaoDto inscricao = await IniciarAsync(primeira);
        Guid versao = await primeira.Inscricoes.Where(i => i.Id == inscricao.Id).Select(i => i.VersaoFormularioId).SingleAsync();
        await using UniPlusDbContext segunda = _cenario.CriarDbContext();
        await using IDbContextTransaction transacaoPrimeira = await primeira.Database.BeginTransactionAsync();
        await using IDbContextTransaction transacaoSegunda = await segunda.Database.BeginTransactionAsync();
        await PrepararAsync(primeira, segunda, inscricao.Id, versao);
        await primeira.SaveChangesAsync();
        await transacaoPrimeira.CommitAsync();
        DbUpdateException erro = await Assert.ThrowsAsync<DbUpdateException>(() => segunda.SaveChangesAsync());
        erro.InnerException.Should().BeOfType<PostgresException>().Which.ConstraintName.Should().Be("pk_conclusoes_de_fase");
        await transacaoSegunda.RollbackAsync();
        (await primeira.ConclusoesDeFase.CountAsync(c => c.InscricaoId == inscricao.Id)).Should().Be(1);
    }

    private async Task<InscricaoDto> IniciarAsync(UniPlusDbContext contexto)
    {
        (_, InscricaoDto inscricao) = await _cenario.PublicarEIniciarAsync(contexto,
            NovoProcessoDeInscricao(nameof(DuasTransacoes_PreparamMesmaConclusao_ApenasUmaGrava)), PersonasDeTeste.FernandaDrumond);
        return inscricao;
    }

    private static async Task PrepararAsync(UniPlusDbContext primeira, UniPlusDbContext segunda, Guid inscricaoId, Guid versao)
    {
        ChaveLocal fase = ChaveLocal.Criar("inscricao").Value;
        ConclusaoDeFase conclusao = new(versao, DateTimeOffset.UnixEpoch, OrigemDaConclusaoDeFase.Envio);
        await new ConclusoesDeFase(primeira).AdicionarSeAusenteAsync(inscricaoId, fase, conclusao);
        await new ConclusoesDeFase(segunda).AdicionarSeAusenteAsync(inscricaoId, fase, conclusao);
    }
}
