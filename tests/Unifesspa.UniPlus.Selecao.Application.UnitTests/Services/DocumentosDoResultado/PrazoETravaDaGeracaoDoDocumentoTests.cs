namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static CenarioDaGeracaoDoDocumento;
using static GeracaoDoDocumentoDoResultadoTests;
using static PedidoDeTeste;

public sealed class PrazoETravaDaGeracaoDoDocumentoTests
{
    [Fact(DisplayName = "Prazo vencido antes de começar vira tempo esgotado, sem converter nada")]
    public async Task Gerar_PrazoVencidoAntes_TempoEsgotado()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        cenario.Relogio.SetUtcNow(PrazoAte);

        await cenario.GerarAsync();

        cenario.Documento.Falha.Should().Be(FalhaNaGeracaoDoDocumento.TempoEsgotado);
        cenario.Passos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Prazo vencido durante a conversão cancela a conversão e vira tempo esgotado")]
    public async Task Gerar_PrazoVencidoDuranteAConversao_TempoEsgotado()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        cenario.AoConverter = (_, cancelamento) =>
        {
            cenario.Relogio.SetUtcNow(PrazoAte);
            cancelamento.ThrowIfCancellationRequested();
        };

        await cenario.GerarAsync();

        cenario.Documento.Falha.Should().Be(FalhaNaGeracaoDoDocumento.TempoEsgotado);
        cenario.Conversoes.Should().Be(1);
        cenario.ChavesGravadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Prazo vencido na gravação do fim vira tempo esgotado, e os arquivos continuam marcados para apagar")]
    public async Task Gerar_PrazoVencidoNoFim_TempoEsgotado()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        cenario.Origem.AoConferirSeContinuaAtual = () => cenario.Relogio.SetUtcNow(PrazoAte);

        await cenario.GerarAsync();

        ConferirTerminadoSemArquivos(cenario, SituacaoDoDocumentoDoResultado.Falhou);
        cenario.Documento.Falha.Should().Be(FalhaNaGeracaoDoDocumento.TempoEsgotado);
    }

    [Fact(DisplayName = "O desligamento do servidor durante a conversão segue como cancelamento, e o documento continua em geração")]
    public async Task Gerar_CanceladoDeFora_NaoGravaFalha()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        using CancellationTokenSource servidor = new();
        cenario.AoConverter = (_, cancelamento) =>
        {
            servidor.Cancel();
            cancelamento.ThrowIfCancellationRequested();
        };

        await FluentActions.Awaiting(() => cenario.GerarAsync(servidor.Token)).Should().ThrowAsync<OperationCanceledException>();

        cenario.Documento.Situacao.Should().Be(SituacaoDoDocumentoDoResultado.EmGeracao);
        cenario.Mensagens.Should().BeEmpty();
    }

    [Theory(DisplayName = "Com a origem ou a linha do documento ocupadas por mais de 28 segundos, o fim espera e não converte de novo")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Gerar_TravaOcupadaELiberada_ProntoSemNovaConversao(bool daOrigem)
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        Ocupar(cenario, daOrigem, cenario.Relogio.GetUtcNow().AddSeconds(30));

        await cenario.GerarAsync();

        cenario.Documento.Situacao.Should().Be(SituacaoDoDocumentoDoResultado.Pronto);
        cenario.Gravacao.EsperasPelaTrava.Should().Be(3);
        cenario.Conversoes.Should().Be(Arquivos);
    }

    [Fact(DisplayName = "Com a origem ocupada até o prazo, a geração termina por tempo esgotado, com os arquivos marcados para apagar")]
    public async Task Gerar_TravaOcupadaAteOPrazo_TempoEsgotado()
    {
        CenarioDaGeracaoDoDocumento cenario = new() { OrigemOcupadaAte = PrazoAte.AddHours(1) };

        await cenario.GerarAsync();

        cenario.Documento.Falha.Should().Be(FalhaNaGeracaoDoDocumento.TempoEsgotado);
        cenario.Conversoes.Should().Be(Arquivos);
        ConferirTerminadoSemArquivos(cenario, SituacaoDoDocumentoDoResultado.Falhou);
    }

    private static void Ocupar(CenarioDaGeracaoDoDocumento cenario, bool daOrigem, DateTimeOffset ate)
    {
        if (daOrigem)
            cenario.OrigemOcupadaAte = ate;
        else
            cenario.LinhaOcupadaAte = ate;
    }
}
