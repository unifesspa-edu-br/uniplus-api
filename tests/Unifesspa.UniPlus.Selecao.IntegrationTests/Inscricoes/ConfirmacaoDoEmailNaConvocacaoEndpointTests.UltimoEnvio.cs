namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;

public sealed partial class ConfirmacaoDoEmailNaConvocacaoEndpointTests
{
    [Fact(DisplayName = "Após o prazo, o formulário mostra o endereço do último envio aceito")]
    public async Task Abrir_AposDoisEnviosEOPrazo_MostraOUltimoEndereco()
    {
        (CandidataInscritaDeTeste candidata, Guid convocacao) = await ConvocadaAsync(nameof(Abrir_AposDoisEnviosEOPrazo_MostraOUltimoEndereco));
        await using CandidataInscritaDeTeste descartada = candidata;
        using HttpClient cliente = candidata.Host.CreateClient();
        await LerAsync(EnviarAsync(candidata, convocacao, NoGmail, cliente));
        await LerAsync(EnviarAsync(candidata, convocacao, OutroNoGmail, cliente));
        candidata.IrPara(ProcessoComHabilitacaoDeTeste.FimDoEnvio.AddDays(1));

        JsonElement aberto = await LerAsync(candidata.AbrirAsync(convocacao, Habilitacao, cliente));

        aberto.GetProperty("respostas").GetProperty(EnderecoDoGmail.CodigoDoDado).GetString().Should().Be(OutroNoGmail);
    }
}
