namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

public sealed class LeituraDaInscricaoComOcorrenciaEmOutroFormularioTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ler_OcorrenciaNaCorrecaoDeOutroFormulario_ConcordaComInicioDoEnvio(bool documentoEnviado)
    {
        CenarioDeOcorrenciaEntreFormularios cenario = new();
        cenario.Preparar(documentoEnviado);
        FluxoDaInscricaoDeTeste fluxo = new()
        {
            Processos = cenario.Documentos.Processos,
            Codecs = cenario.Documentos.Codecs,
            Documentos = cenario.Documentos.Documentos,
            Correcoes = cenario.Documentos.Correcoes,
        };
        await cenario.ConferirAsync(await fluxo.Leitura.LerAsync(cenario.Inscricao, CancellationToken.None), documentoEnviado);
    }
}
