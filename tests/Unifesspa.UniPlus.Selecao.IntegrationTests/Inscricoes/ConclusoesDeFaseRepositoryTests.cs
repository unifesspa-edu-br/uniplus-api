namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ProcessosDeInscricaoDeTeste;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ConclusoesDeFaseRepositoryTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDeInscricaoPublicada _cenario = new(fixture);
    private static readonly ChaveLocal Fase = ChaveLocal.Criar("inscricao").Value;

    [Fact]
    public async Task Obter_SemConclusao_DevolveNulo()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        InscricaoDto inscricao = await IniciarAsync(db, nameof(Obter_SemConclusao_DevolveNulo));
        (await new ConclusoesDeFase(db).ObterAsync(inscricao.Id, Fase)).Should().BeNull();
    }

    [Fact]
    public async Task Adicionar_DuasVezes_PreservaPrimeiraConclusao()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        InscricaoDto inscricao = await IniciarAsync(db, nameof(Adicionar_DuasVezes_PreservaPrimeiraConclusao));
        Guid versao = await db.Inscricoes.Where(i => i.Id == inscricao.Id).Select(i => i.VersaoFormularioId).SingleAsync();
        ConclusoesDeFase repositorio = new(db);
        ConclusaoDeFase primeira = new(versao, DateTimeOffset.UnixEpoch, OrigemDaConclusaoDeFase.Envio);
        await repositorio.AdicionarSeAusenteAsync(inscricao.Id, Fase, primeira);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        await repositorio.AdicionarSeAusenteAsync(inscricao.Id, Fase, primeira with { ConcluidaEm = DateTimeOffset.UnixEpoch.AddDays(1) });
        await db.SaveChangesAsync();
        (await repositorio.ObterAsync(inscricao.Id, Fase)).Should().Be(primeira);
    }

    private async Task<InscricaoDto> IniciarAsync(UniPlusDbContext db, string nome)
    {
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nome);
        (_, InscricaoDto inscricao) = await _cenario.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);
        return inscricao;
    }
}
