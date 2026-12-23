namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>As bancas que têm recurso a julgar: a do último encaminhamento de cada julgamento do processo ainda sem decisão.</summary>
[Trait("Category", "Integration")]
public sealed class BancasComRecursoPendenteTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "Só conta a banca do recurso pendente: o decidido, o que aguarda banca e o de outro processo não entram")]
    public async Task SoOPendenteDoProcesso()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await using CenarioDeDesignacaoParaAutorizacao outro = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid comPendente = cenario.Banca.BancaId;
        Guid comDecidido = (await cenario.BancaDaEtapaAsync()).BancaId;
        await RecursoEncaminhadoNoBanco.GravarAsync(cenario, comPendente);
        await RecursoEncaminhadoNoBanco.DecidirAsync(cenario.Contexto, await RecursoEncaminhadoNoBanco.GravarAsync(cenario, comDecidido));
        await RecursoEncaminhadoNoBanco.GravarAsync(cenario);
        await RecursoEncaminhadoNoBanco.GravarAsync(outro, outro.Banca.BancaId);

        (await ListarAsync(cenario.ProcessoId)).Should().Equal(comPendente);
    }

    [Fact(DisplayName = "No recurso encaminhado de novo, só conta a última banca")]
    public async Task EncaminhadoDeNovo_SoAUltimaBanca()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid ultima = (await cenario.BancaDaEtapaAsync()).BancaId;
        await RecursoEncaminhadoNoBanco.GravarAsync(cenario, cenario.Banca.BancaId, ultima);

        (await ListarAsync(cenario.ProcessoId)).Should().Equal(ultima);
    }

    [Fact(DisplayName = "A banca com dois recursos pendentes aparece uma vez só, e continua enquanto restar um sem decisão")]
    public async Task DoisPendentesNaMesmaBanca_ContinuaAteDecidirOsDois()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid banca = cenario.Banca.BancaId;
        (JulgamentoDeRecurso primeiro, JulgamentoDeRecurso segundo) = (await RecursoEncaminhadoNoBanco.GravarAsync(cenario, banca), await RecursoEncaminhadoNoBanco.GravarAsync(cenario, banca));
        (await ListarAsync(cenario.ProcessoId)).Should().Equal(banca);

        await RecursoEncaminhadoNoBanco.DecidirAsync(cenario.Contexto, primeiro);
        (await ListarAsync(cenario.ProcessoId)).Should().Equal(banca);

        await RecursoEncaminhadoNoBanco.DecidirAsync(cenario.Contexto, segundo);
        (await ListarAsync(cenario.ProcessoId)).Should().BeEmpty();
    }

    /// <summary>Lê em um contexto próprio e exige que nada seja decifrado nem fique rastreado.</summary>
    private async Task<IReadOnlySet<Guid>> ListarAsync(Guid processoId)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        IReadOnlySet<Guid> bancas = await new JulgamentosDeRecursoRepository(contexto, cifra, Substitute.For<IUniPlusBlindIndexService>())
            .ListarBancasComRecursoPendenteAsync(processoId);

        cifra.ReceivedCalls().Should().BeEmpty();
        contexto.ChangeTracker.Entries().Should().BeEmpty();
        return bancas;
    }
}
