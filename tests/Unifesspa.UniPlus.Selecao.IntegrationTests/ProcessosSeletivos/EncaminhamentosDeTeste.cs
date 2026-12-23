namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>Convoca uma inscrição e a encaminha às bancas pelo mesmo serviço que a publicação da chamada usa.</summary>
internal static class EncaminhamentosDeTeste
{
    internal static async Task<ConvocacaoDaChamada> ConvocarAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(cenario.ProcessoId, CenarioDeDesignacaoParaAutorizacao.Inicio);
        cenario.Contexto.Add(inscricao);
        await cenario.Contexto.SaveChangesAsync();
        return new(Guid.CreateVersion7(), inscricao.Id, 1, "AC");
    }

    internal static Task IncluirAsync(CenarioDeDesignacaoParaAutorizacao cenario, Guid versao, ConvocacaoDaChamada convocacao, params Guid[] bancas) =>
        new GravacaoDosEncaminhamentos(new EncaminhamentosDaConvocacaoRepository(cenario.Contexto), TimeProvider.System).IncluirAsync(
            new(Guid.CreateVersion7(), cenario.ProcessoId, versao), [new(convocacao, bancas)], CancellationToken.None);

    /// <summary>Grava o encaminhamento de uma convocação à banca informada ou, sem ela, à banca da fase.</summary>
    internal static async Task<AvaliacaoDaConvocacao> GravarUmAsync(CenarioDeDesignacaoParaAutorizacao cenario, Guid? bancaId = null)
    {
        ConvocacaoDaChamada convocacao = await ConvocarAsync(cenario);
        await IncluirAsync(cenario, cenario.VersaoId, convocacao, bancaId ?? cenario.Banca.BancaId);
        await cenario.Contexto.SaveChangesAsync();
        Guid encaminhamento = cenario.Contexto.EncaminhamentosDaConvocacao.Local.Single(e => e.ConvocacaoId == convocacao.Id).Id;
        return cenario.Contexto.AvaliacoesDaConvocacao.Local.Single(a => a.EncaminhamentoId == encaminhamento);
    }

    internal static async Task<PostgresException> RecusaAoSalvarAsync(UniPlusDbContext contexto) =>
        (await FluentActions.Awaiting(() => contexto.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>())
            .Which.InnerException.Should().BeOfType<PostgresException>().Subject;
}
