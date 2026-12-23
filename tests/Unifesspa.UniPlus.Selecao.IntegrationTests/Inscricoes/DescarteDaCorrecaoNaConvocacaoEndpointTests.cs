namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>
/// O descarte pela borda do que se mudou nos arquivos de um formulário da convocação depois do envio. Pessoas fictícias.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DescarteDaCorrecaoNaConvocacaoEndpointTests(CascadingFixture fixture)
{
    private const string SemCorrecao = "uniplus.selecao.inscricao.correcao_pendente_nao_encontrada";

    [Theory(DisplayName = "O descarte volta os arquivos ao que consta do último envio, dentro do prazo e depois dele")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Descartar_ArquivosAlterados_VoltaAoEnviado(bool dentroDoPrazo)
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync($"{nameof(Descartar_ArquivosAlterados_VoltaAoEnviado)}_{dentroDoPrazo}");
        (Guid convocacao, Guid enviado) = await EnviarComRgAsync(candidata);
        Guid novo = await AlterarAsync(candidata, convocacao, enviado);
        (await AlteracaoNaoEnviadaAsync(candidata, convocacao)).Should().BeTrue();
        candidata.IrPara(dentroDoPrazo ? FimDoEnvio.AddDays(-1) : FimDoEnvio.AddDays(1));

        await DescartarAsync(candidata, convocacao);

        (await AlteracaoNaoEnviadaAsync(candidata, convocacao)).Should().BeFalse();
        (await ContarCorrecoesAsync(candidata)).Should().Be(0);
        (await ExisteAsync(candidata, novo)).Should().BeFalse();
        (await RetiradosNaTelaAsync(candidata, convocacao)).Should().Equal((enviado, false));
        await ConferirRecusasAsync(candidata.DescartarCorrecaoAsync(convocacao, Habilitacao), HttpStatusCode.NotFound, (null, SemCorrecao));
    }

    [Fact(DisplayName = "A correção de uma convocação não é descartada por outra")]
    public async Task Descartar_PorOutraConvocacao_NaoApaga()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Descartar_PorOutraConvocacao_NaoApaga));
        (Guid primeira, Guid enviado) = await EnviarComRgAsync(candidata);
        Guid novo = await AlterarAsync(candidata, primeira, enviado);
        Guid segunda = await candidata.ConvocarNaSegundaChamadaAsync("AC");

        await ConferirRecusasAsync(candidata.DescartarCorrecaoAsync(segunda, Habilitacao), HttpStatusCode.NotFound, (null, SemCorrecao));

        (await ContarCorrecoesAsync(candidata)).Should().Be(1);
        (await ExisteAsync(candidata, novo)).Should().BeTrue();
        (await AlteracaoNaoEnviadaAsync(candidata, primeira)).Should().BeTrue();
    }

    [Fact(DisplayName = "A convocação de outra inscrição responde como não encontrada")]
    public async Task Descartar_ConvocacaoDeOutraInscricao_NaoEncontrada()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Descartar_ConvocacaoDeOutraInscricao_NaoEncontrada));
        Guid deOutra = (await candidata.ConvocarAsync("AC", candidata.InscricaoId, Guid.CreateVersion7()))[1];

        await ConferirRecusasAsync(candidata.DescartarCorrecaoAsync(deOutra, Habilitacao), HttpStatusCode.NotFound,
            (null, "uniplus.selecao.preenchimento_da_convocacao.convocacao_nao_encontrada"));
    }

    // Na ampla concorrência o formulário só exige o RG.
    private static async Task<(Guid Convocacao, Guid Enviado)> EnviarComRgAsync(CandidataInscritaDeTeste candidata)
    {
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        Guid enviado = (await AnexarVerificadoAsync(candidata, convocacao, DocumentoDeTodos)).Arquivo;
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        return (convocacao, enviado);
    }

    // Acrescenta um arquivo e retira o enviado, e devolve o acrescentado.
    private static async Task<Guid> AlterarAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Guid enviado)
    {
        Guid novo = (await AnexarVerificadoAsync(candidata, convocacao, DocumentoDeTodos)).Arquivo;
        using HttpResponseMessage removido = await candidata.RemoverArquivoAsync(convocacao, Habilitacao, enviado);
        removido.StatusCode.Should().Be(HttpStatusCode.NoContent, await removido.Content.ReadAsStringAsync());
        return novo;
    }

    private static async Task DescartarAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        using HttpResponseMessage descartada = await candidata.DescartarCorrecaoAsync(convocacao, Habilitacao);
        descartada.StatusCode.Should().Be(HttpStatusCode.NoContent, await descartada.Content.ReadAsStringAsync());
    }

    private static async Task<bool> AlteracaoNaoEnviadaAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        (await AbrirAsync(candidata, convocacao)).GetProperty("resumo").GetProperty("alteracaoNaoEnviada").GetBoolean();

    private static async Task<IEnumerable<(Guid, bool)>> RetiradosNaTelaAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        JsonElement documento = Documento(await DocumentosAsync(candidata, convocacao), DocumentoDeTodos);
        return documento.GetProperty("arquivos").EnumerateArray()
            .Select(static a => (a.GetProperty("arquivoId").GetGuid(), a.GetProperty("retiradoNaCorrecaoPendente").GetBoolean()));
    }

    private static Task<bool> ExisteAsync(CandidataInscritaDeTeste candidata, Guid arquivo) =>
        candidata.ConsultarAsync(db => db.Set<ArquivoDaApresentacao>().AnyAsync(a => a.Id == arquivo));

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nomeDoProcesso) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, nomeDoProcesso);
}
