namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeDesignacaoParaAutorizacao;

/// <summary>O que cada banca recebeu de uma inscrição: cada convocação, com a versão que a chamada seguiu e a modalidade.</summary>
public sealed class CadastrosDaInscricaoNaBancaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task ListarDaInscricao_VariasConvocacoes_DevolveUmCadastroPorConvocacao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        ConvocacaoDaChamada[] convocacoes = await EncaminharTresDaMesmaInscricaoAsync(cenario);

        IReadOnlyList<CadastroDaInscricao> cadastros = await ListarAsync(cenario, cenario.ProcessoId, cenario.Banca.BancaId, convocacoes[0].InscricaoId);

        cadastros.Should().BeEquivalentTo(
            convocacoes.Select(convocacao => new CadastroDaInscricao(convocacao.Id, cenario.VersaoId, convocacao.ModalidadeDeOrigem)));
    }

    [Fact]
    public async Task ListarDaInscricao_OutraInscricaoBancaOuProcesso_DevolveVazio()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(cenario);
        await EncaminharAsync(cenario, convocacao);
        Guid outraBanca = (await cenario.BancaDaEtapaAsync()).BancaId;

        (await ListarAsync(cenario, cenario.ProcessoId, cenario.Banca.BancaId, Guid.CreateVersion7())).Should().BeEmpty();
        (await ListarAsync(cenario, cenario.ProcessoId, outraBanca, convocacao.InscricaoId)).Should().BeEmpty();
        (await ListarAsync(cenario, Guid.CreateVersion7(), cenario.Banca.BancaId, convocacao.InscricaoId)).Should().BeEmpty();
    }

    private static async Task<ConvocacaoDaChamada[]> EncaminharTresDaMesmaInscricaoAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        ConvocacaoDaChamada primeira = await EncaminhamentosDeTeste.ConvocarAsync(cenario);
        ConvocacaoDaChamada[] convocacoes =
        [
            primeira,
            new(Guid.CreateVersion7(), primeira.InscricaoId, "AC"),
            new(Guid.CreateVersion7(), primeira.InscricaoId, "LB_PPI"),
        ];
        foreach (ConvocacaoDaChamada convocacao in convocacoes)
        {
            await EncaminharAsync(cenario, convocacao);
        }

        return convocacoes;
    }

    private static async Task EncaminharAsync(CenarioDeDesignacaoParaAutorizacao cenario, ConvocacaoDaChamada convocacao)
    {
        await EncaminhamentosDeTeste.IncluirAsync(cenario, cenario.VersaoId, convocacao, cenario.Banca.BancaId);
        await cenario.Contexto.SaveChangesAsync();
    }

    private static Task<IReadOnlyList<CadastroDaInscricao>> ListarAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, Guid processoId, Guid bancaId, Guid inscricaoId) =>
        new AvaliacoesDaConvocacaoRepository(cenario.Contexto, Options.Create(new TravaDoProcessoOptions()))
            .ListarDaInscricaoAsync(processoId, bancaId, inscricaoId, CancellationToken.None);
}
