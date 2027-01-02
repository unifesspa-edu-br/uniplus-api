namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>Convoca uma inscrição e grava os encaminhamentos dela às bancas, cada um com a sua avaliação.</summary>
internal static class EncaminhamentosDeTeste
{
    internal static readonly NumeroDaChamada NumeroDaChamadaDeTeste = NumeroDaChamada.Criar(2).Value!;

    internal static async Task AvaliadaPorAsync(CenarioDeDesignacaoParaAutorizacao cenario, ConvocacaoDaChamada convocacao,
        Guid? chamadaId, DesignacaoNaBanca quem, Guid? bancaId = null)
    {
        AvaliacaoDaConvocacao avaliacao = Incluir(cenario, convocacao, bancaId ?? cenario.Banca.BancaId, chamadaId: chamadaId);
        await cenario.Contexto.SaveChangesAsync();
        await (await CadastroComParecerDeTeste.IncluirNaAsync(cenario, avaliacao, quem)).ConcluirEGravarAsync();
    }

    internal static async Task<ConvocacaoDaChamada> ConvocarAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(cenario.ProcessoId, CenarioDeDesignacaoParaAutorizacao.Inicio);
        cenario.Contexto.Add(inscricao);
        await cenario.Contexto.SaveChangesAsync();
        return new(Guid.CreateVersion7(), inscricao.Id, "AC");
    }

    // Sem informar a primeira banca da análise, cada banca é a sua própria análise. Quem lê o período de envio precisa da chamada gravada.
    internal static AvaliacaoDaConvocacao Incluir(
        CenarioDeDesignacaoParaAutorizacao cenario, ConvocacaoDaChamada convocacao, Guid banca, Guid? primeiraDaAnalise = null, Guid? versao = null,
        Guid? chamadaId = null)
    {
        ChamadaDosConvocados chamada = new(chamadaId ?? Guid.CreateVersion7(), NumeroDaChamadaDeTeste, cenario.ProcessoId, versao ?? cenario.VersaoId);
        EncaminhamentoDaConvocacao encaminhamento =
            EncaminhamentoDaConvocacao.Criar(chamada, convocacao, banca, primeiraDaAnalise ?? banca, TimeProvider.System.GetUtcNow());
        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(encaminhamento);
        cenario.Contexto.AddRange(encaminhamento, avaliacao);
        return avaliacao;
    }

    internal static Task IncluirAsync(CenarioDeDesignacaoParaAutorizacao cenario, Guid versao, ConvocacaoDaChamada convocacao, params Guid[] bancas) =>
        IncluirDaChamadaAsync(cenario, versao, Guid.CreateVersion7(), convocacao, bancas);

    /// <summary>Inclui o encaminhamento da convocação a cada banca, com a chamada dela.</summary>
    internal static Task IncluirDaChamadaAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, Guid versao, Guid chamadaId, ConvocacaoDaChamada convocacao, params Guid[] bancas)
    {
        foreach (Guid banca in bancas)
            Incluir(cenario, convocacao, banca, versao: versao, chamadaId: chamadaId);
        return Task.CompletedTask;
    }

    /// <summary>Grava o encaminhamento de uma convocação à banca informada ou, sem ela, à banca da fase.</summary>
    internal static async Task<AvaliacaoDaConvocacao> GravarUmAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, Guid? bancaId = null, Guid? chamadaId = null)
    {
        AvaliacaoDaConvocacao avaliacao = Incluir(cenario, await ConvocarAsync(cenario), bancaId ?? cenario.Banca.BancaId, chamadaId: chamadaId);
        await cenario.Contexto.SaveChangesAsync();
        return avaliacao;
    }

    internal static async Task<PostgresException> RecusaAoSalvarAsync(UniPlusDbContext contexto) =>
        (await FluentActions.Awaiting(() => contexto.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>())
            .Which.InnerException.Should().BeOfType<PostgresException>().Subject;
}
