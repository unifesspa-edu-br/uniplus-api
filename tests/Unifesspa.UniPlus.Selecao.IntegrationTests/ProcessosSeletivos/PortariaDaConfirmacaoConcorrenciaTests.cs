namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore.Storage;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>A portaria é única por número no processo, mesmo quando duas bancas a confirmam ao mesmo tempo (UNI-REQ-0276).</summary>
public sealed class PortariaDaConfirmacaoConcorrenciaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly DateTimeOffset Agora = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Garantir_DuasConfirmacoesSimultaneasDoMesmoNumero_NaoFalhamEUsamAMesmaPortaria()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid[] ids = await Task.WhenAll(GarantirEmTransacaoAsync(cenario.ProcessoId, "portaria 5/2026"), GarantirEmTransacaoAsync(cenario.ProcessoId, "PORTARIA  5/2026"));
        ids.Distinct().Should().ContainSingle();
        (await cenario.PortariasComNumeroAsync("PORTARIA 5/2026")).Should().Be(1);
    }

    [Fact]
    public async Task Garantir_DuasBancasDoMesmoProcessoEmMomentosDiferentes_ReaproveitamAPortaria()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid primeira = await GarantirEmTransacaoAsync(cenario.ProcessoId, "Portaria 6/2026");
        Guid segunda = await GarantirEmTransacaoAsync(cenario.ProcessoId, "portaria 6/2026");
        segunda.Should().Be(primeira);
        (await cenario.PortariasComNumeroAsync("PORTARIA 6/2026")).Should().Be(1);
    }

    [Fact]
    public async Task Garantir_MesmoNumeroEmOutroProcesso_GravaPortariaPropria()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await using CenarioDeDesignacaoParaAutorizacao outro = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid noPrimeiro = await GarantirEmTransacaoAsync(cenario.ProcessoId, "Portaria 7/2026");
        Guid noOutro = await GarantirEmTransacaoAsync(outro.ProcessoId, "Portaria 7/2026");
        noOutro.Should().NotBe(noPrimeiro);
    }

    private async Task<Guid> GarantirEmTransacaoAsync(Guid processoId, string numero)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync();
        ComposicaoDaBancaRepository repositorio = new(contexto, Substitute.For<IUniPlusEncryptionService>(), Substitute.For<Unifesspa.UniPlus.Selecao.Domain.Interfaces.IProcessoSeletivoRepository>());
        Guid id = await repositorio.GarantirPortariaAsync(PortariaDeDesignacao.Criar(processoId, numero).Value!, Agora, default);
        await transacao.CommitAsync();
        return id;
    }
}
