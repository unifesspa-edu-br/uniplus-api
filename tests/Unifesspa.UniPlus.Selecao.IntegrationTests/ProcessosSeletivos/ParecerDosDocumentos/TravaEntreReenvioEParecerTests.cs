namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

public sealed class TravaEntreReenvioEParecerTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReenvioEParecer_NoMesmoCadastro_EsperamUmPeloOutro(bool parecerPrimeiro)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        EncaminhamentoDaConvocacao encaminhamento =
            cenario.Contexto.EncaminhamentosDaConvocacao.Local.Single(e => e.Id == cadastro.Avaliacao.EncaminhamentoId);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);

        await TravarAsync(retida, encaminhamento, cadastro.Avaliacao.Id, parecerPrimeiro);
        Task bloqueio = TravarAsync(espera, encaminhamento, cadastro.Avaliacao.Id, !parecerPrimeiro);
        await AguardarBloqueioAsync(fixture.ConnectionString, espera.Contexto);
        await retida.ConfirmarAsync();

        await bloqueio.WaitAsync(EsperaMaxima);
    }

    /// <summary>O bloqueio que o parecer toma sobre a avaliação ou o que o reenvio toma sobre a inscrição.</summary>
    private static Task TravarAsync(
        TransacaoQueRetemBloqueios transacao, EncaminhamentoDaConvocacao encaminhamento, Guid avaliacaoId, bool doParecer) =>
        doParecer
            ? Avaliacoes(transacao).TravarAsync(avaliacaoId, encaminhamento.BancaId, default)
            : Avaliacoes(transacao).TravarDaInscricaoParaLeituraAsync(encaminhamento.InscricaoId, default);

    private static AvaliacoesDaConvocacaoRepository Avaliacoes(TransacaoQueRetemBloqueios transacao) =>
        new(transacao.Contexto, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = EsperaMaxima }));
}
