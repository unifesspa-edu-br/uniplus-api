namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Modalidades;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

[Collection(ConfiguracaoDbCollection.Name)]
public sealed class ModalidadeLeituraTests(ConfiguracaoDbFixture fixture)
{
    [Fact(DisplayName = "A leitura ordena as modalidades e exclui as removidas")]
    public async Task ListarVivos_OrdenaPorCodigoEExcluiSoftDeleted()
    {
        await using UniPlusDbContext context = fixture.CreateDbContext("admin-a");
        await using IDbContextTransaction transacao = await context.Database.BeginTransactionAsync();
        Modalidade removida = await context.Modalidades.SingleAsync(m => m.Codigo == CodigoModalidade.Criar("AC_PCD").Value!);
        context.Modalidades.Remove(removida);
        await context.SaveChangesAsync();
        IReadOnlyList<ModalidadeView> modalidades = await new ModalidadeReader(context).ListarVivosAsync();
        modalidades.Select(m => m.Codigo).Should().BeInAscendingOrder();
        modalidades.Select(m => m.Codigo).Should().Contain("AC").And.NotContain("AC_PCD");
    }

    [Fact(DisplayName = "A leitura recusa código com espaços")]
    public async Task ObterVivaPorCodigo_ComEspacos_NaoEncontra()
    {
        await using UniPlusDbContext context = fixture.CreateDbContext(userId: null);
        ModalidadeReader reader = new(context);
        (await reader.ObterVivaPorCodigoAsync("AC_PCD"))!.Codigo.Should().Be("AC_PCD");
        (await reader.ObterVivaPorCodigoAsync(" AC_PCD ")).Should().BeNull();
    }

    [Fact(DisplayName = "A leitura não devolve modalidade removida")]
    public async Task ObterVivaPorCodigo_Removida_NaoEncontra()
    {
        await using UniPlusDbContext context = fixture.CreateDbContext("admin-a");
        await using IDbContextTransaction transacao = await context.Database.BeginTransactionAsync();
        Modalidade removida = await context.Modalidades.SingleAsync(m => m.Codigo == CodigoModalidade.Criar("AC_PCD").Value!);
        context.Modalidades.Remove(removida);
        await context.SaveChangesAsync();
        (await new ModalidadeReader(context).ObterVivaPorCodigoAsync("AC_PCD")).Should().BeNull();
    }

    [Fact(DisplayName = "A leitura recusa código fora do formato")]
    public async Task ObterVivaPorCodigo_FormatoInvalido_NaoEncontra()
    {
        await using UniPlusDbContext context = fixture.CreateDbContext(userId: null);
        (await new ModalidadeReader(context).ObterVivaPorCodigoAsync("lb ppi!")).Should().BeNull();
    }
}
