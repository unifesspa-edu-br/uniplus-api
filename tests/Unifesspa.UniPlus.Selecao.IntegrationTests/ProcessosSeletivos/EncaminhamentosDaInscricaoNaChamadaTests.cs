namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed class EncaminhamentosDaInscricaoNaChamadaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Listar_InscricaoEmDuasBancas_DevolveSoOsDaquelaInscricaoNaquelaChamada()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid daFase = cenario.Banca.BancaId;
        Guid daEtapa = (await cenario.BancaDaEtapaAsync()).BancaId;
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(cenario);
        ConvocacaoDaChamada deOutraPessoa = await EncaminhamentosDeTeste.ConvocarAsync(cenario);
        Guid chamada = await EncaminharAsync(cenario, (convocacao, [daFase, daEtapa]), (deOutraPessoa, [daFase]));
        await EncaminharAsync(cenario, (convocacao with { Id = Guid.CreateVersion7() }, [daFase]));

        IReadOnlyList<EncaminhamentoDaConvocacao> lidos = await ListarAsync(convocacao.InscricaoId, chamada);

        Guid[] esperadas = [daFase, daEtapa];
        lidos.Select(static e => e.BancaId).Should().BeEquivalentTo(esperadas);
        lidos.Should().OnlyContain(e => e.InscricaoId == convocacao.InscricaoId && e.ChamadaId == chamada);
    }

    [Fact]
    public async Task Listar_InscricaoQueNaoFoiABancaNaChamada_DevolveVazio()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(cenario);
        await EncaminharAsync(cenario, (convocacao, [cenario.Banca.BancaId]));

        (await ListarAsync(convocacao.InscricaoId, Guid.CreateVersion7())).Should().BeEmpty();
    }

    private static async Task<Guid> EncaminharAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, params (ConvocacaoDaChamada Convocacao, Guid[] Bancas)[] encaminhadas)
    {
        Guid chamada = Guid.CreateVersion7();
        foreach ((ConvocacaoDaChamada convocacao, Guid[] bancas) in encaminhadas)
        {
            await EncaminhamentosDeTeste.IncluirDaChamadaAsync(cenario, cenario.VersaoId, chamada, convocacao, bancas);
        }

        await cenario.Contexto.SaveChangesAsync();
        return chamada;
    }

    private async Task<IReadOnlyList<EncaminhamentoDaConvocacao>> ListarAsync(Guid inscricaoId, Guid chamadaId)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IReadOnlyList<EncaminhamentoDaConvocacao> lidos = await new EncaminhamentosDaConvocacaoRepository(contexto)
            .ListarDaInscricaoNaChamadaAsync(inscricaoId, chamadaId, CancellationToken.None);
        contexto.ChangeTracker.Entries().Should().BeEmpty();
        return lidos;
    }
}
