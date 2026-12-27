namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static DocumentosDaConvocacaoPelaBordaDeTeste;

/// <summary>A falha no encaminhamento às bancas não desfaz o envio, e o encaminhamento é concluído depois. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class FalhaNoEncaminhamentoDepoisDoEnvioTests(CascadingFixture fixture)
{
    /// <summary>A primeira tentativa e as três repetições do pedido, antes de ele ir à fila de erros.</summary>
    private const int TentativasDoPedido = 4;

    private static readonly TimeSpan LimiteDasTentativas = TimeSpan.FromSeconds(90);

    [Fact(DisplayName = "O encaminhamento que falha uma vez não desfaz o envio, e a nova tentativa o conclui")]
    public async Task Enviar_EncaminhamentoFalhaUmaVez_NovaTentativaConclui()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Enviar_EncaminhamentoFalhaUmaVez_NovaTentativaConclui));
        (ConvocadosParaAsBancasDeTeste bancas, Guid convocacao) = await ConvocarComBancaProntaAsync(candidata);
        await using FalhaForcadaAoEncaminhar falha = await FalhaForcadaAoEncaminhar.ArmarAsync(bancas, convocacao, falhas: 1);

        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));

        (await bancas.AguardarEncaminhamentosAsync(convocacao)).Should().ContainSingle().Which.BancaId.Should().Be(bancas.Bancas[0]);
        (await falha.TentativasAsync()).Should().Be(2, "a primeira tentativa falhou e a segunda gravou");
        await ConferirEnvioGravadoAsync(candidata, convocacao);
    }

    [Fact(DisplayName = "O encaminhamento que falha em todas as tentativas não desfaz o envio, e a conferência periódica o conclui")]
    public async Task Enviar_EncaminhamentoFalhaSempre_ConferenciaConclui()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Enviar_EncaminhamentoFalhaSempre_ConferenciaConclui));
        (ConvocadosParaAsBancasDeTeste bancas, Guid convocacao) = await ConvocarComBancaProntaAsync(candidata);
        // O mesmo pedido pode ser entregue mais de uma vez, por isso a falha não é contada.
        await using FalhaForcadaAoEncaminhar falha = await FalhaForcadaAoEncaminhar.ArmarAsync(bancas, convocacao, falhas: int.MaxValue);

        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        await AguardarFilaDeErrosAsync(bancas, convocacao);

        (await falha.TentativasAsync()).Should().BeGreaterThanOrEqualTo(TentativasDoPedido);
        (await bancas.EncaminhamentosAsync(convocacao)).Should().BeEmpty("nenhuma tentativa gravou");
        await ConferirEnvioGravadoAsync(candidata, convocacao);

        await DesarmarFalhaEConcluirPelaConferenciaAsync(falha, bancas, candidata, convocacao);
    }

    private static async Task DesarmarFalhaEConcluirPelaConferenciaAsync(
        FalhaForcadaAoEncaminhar falha, ConvocadosParaAsBancasDeTeste bancas, CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        await falha.DesarmarAsync();
        await ConcluirPelaConferenciaAsync(bancas, convocacao);
        await ConferirEnvioGravadoAsync(candidata, convocacao);
    }

    private static async Task ConcluirPelaConferenciaAsync(ConvocadosParaAsBancasDeTeste bancas, Guid convocacao)
    {
        await bancas.ConferirPendentesAsync();

        (await bancas.AguardarEncaminhamentosAsync(convocacao)).Should().ContainSingle().Which.BancaId.Should().Be(bancas.Bancas[0]);
    }

    private static async Task ConferirEnvioGravadoAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        (await candidata.ConsultarAsync(db => db.PreenchimentosDoFormulario
            .CountAsync(p => p.ConvocacaoId == convocacao && p.Situacao == SituacaoDoPreenchimento.Enviado))).Should().Be(1);
        (await ComprovantesAsync(candidata, convocacao)).Should().ContainSingle("o envio aceito emite um comprovante");
    }

    private static Task AguardarFilaDeErrosAsync(ConvocadosParaAsBancasDeTeste bancas, Guid convocacao) => EsperaPorCondicao.AguardarAsync(
        async _ => await NaFilaDeErrosAsync(bancas, convocacao) >= 1, LimiteDasTentativas,
        () => Task.FromResult($"O pedido de encaminhamento não chegou à fila de erros em {LimiteDasTentativas}."));

    private static Task<int> NaFilaDeErrosAsync(ConvocadosParaAsBancasDeTeste bancas, Guid convocacao)
    {
        string tipo = typeof(EncaminharConvocacaoAsBancas).FullName!;
        string citada = convocacao.ToString("D");
        return bancas.NoBancoAsync(db => db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM wolverine.wolverine_dead_letters
            WHERE message_type = {tipo} AND position(convert_to({citada}, 'UTF8') in body) > 0
            """).SingleAsync());
    }

    private async Task<(ConvocadosParaAsBancasDeTeste Bancas, Guid Convocacao)> ConvocarComBancaProntaAsync(CandidataInscritaDeTeste candidata)
    {
        ConvocadosParaAsBancasDeTeste bancas = new(fixture, candidata.Processo);
        await bancas.DesignarAsync(bancas.Bancas[0]);
        await bancas.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        return (bancas, (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0]);
    }

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nome) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, ProcessoComBancasNaHabilitacaoDeTeste.Montar(nome));
}
