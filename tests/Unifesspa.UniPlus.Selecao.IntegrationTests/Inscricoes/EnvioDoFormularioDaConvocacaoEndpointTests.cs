namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>O envio e o reenvio do formulário de uma convocação pela borda, e as recusas dele. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EnvioDoFormularioDaConvocacaoEndpointTests(CascadingFixture fixture)
{
    private static readonly DateTimeOffset NoEnvio = new(2026, 2, 5, 12, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "O envio emite o comprovante 1, a mesma chave repete o recibo e o reenvio emite o comprovante 2")]
    public async Task Enviar_EDeNovo_EmiteOsComprovantes()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Enviar_EDeNovo_EmiteOsComprovantes));
        Guid convocacao = await ConvocarComRgAsync(candidata);
        string aberto = await ETagAsync(candidata, convocacao);
        string chave = Guid.CreateVersion7().ToString("N");

        (JsonElement primeiro, string depois) = await EnviarAceitoAsync(candidata, convocacao, aberto, chave);
        (JsonElement repetido, _) = await EnviarAceitoAsync(candidata, convocacao, aberto, chave);
        (JsonElement segundo, string ultimo) = await EnviarAceitoAsync(candidata, convocacao, depois);

        repetido.ToString().Should().Be(primeiro.ToString());
        ultimo.Should().Be(await ETagAsync(candidata, convocacao)).And.NotBe(depois);
        await ConferirRecibosAsync(candidata, convocacao, primeiro, segundo);
    }

    [Fact(DisplayName = "Sem If-Match o envio responde 428, e com o ETag de antes do primeiro envio responde 412")]
    public async Task Enviar_SemPrecondicaoOuComETagAntigo_Recusa()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Enviar_SemPrecondicaoOuComETagAntigo_Recusa));
        Guid convocacao = await ConvocarComRgAsync(candidata);
        string antigo = await ETagAsync(candidata, convocacao);

        await ConferirRecusasAsync(candidata.EnviarFormularioAsync(convocacao, Habilitacao, new { }, null),
            HttpStatusCode.PreconditionRequired, (null, "uniplus.selecao.inscricao.precondicao_requerida"));
        await EnviarAceitoAsync(candidata, convocacao, antigo);
        await ConferirRecusasAsync(candidata.EnviarFormularioAsync(convocacao, Habilitacao, new { }, antigo),
            HttpStatusCode.PreconditionFailed, (null, "uniplus.selecao.inscricao.precondicao_falhou"));

        (await ComprovantesAsync(candidata, convocacao)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Sem Idempotency-Key o envio é recusado e não emite comprovante")]
    public async Task Enviar_SemChaveDeIdempotencia_Recusa()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Enviar_SemChaveDeIdempotencia_Recusa));
        Guid convocacao = await ConvocarComRgAsync(candidata);
        string aberto = await ETagAsync(candidata, convocacao);

        await ConferirRecusasAsync(candidata.EnviarFormularioSemChaveAsync(convocacao, Habilitacao, aberto),
            HttpStatusCode.BadRequest, (null, "uniplus.idempotency.key_ausente"));

        (await ComprovantesAsync(candidata, convocacao)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Depois do prazo de envio da chamada, o envio é recusado")]
    public async Task Enviar_ForaDoPrazo_Recusa()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Enviar_ForaDoPrazo_Recusa));
        Guid convocacao = await ConvocarComRgAsync(candidata);
        string aberto = await ETagAsync(candidata, convocacao);
        candidata.IrPara(FimDoEnvio.AddDays(1));

        await ConferirRecusasAsync(candidata.EnviarFormularioAsync(convocacao, Habilitacao, new { }, aberto),
            HttpStatusCode.UnprocessableEntity, (null, "uniplus.selecao.formulario_processo.envio_fora_do_prazo"));

        (await ComprovantesAsync(candidata, convocacao)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O formulário enviado numa convocação não é enviado por outra")]
    public async Task Enviar_PorOutraConvocacao_Recusa()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Enviar_PorOutraConvocacao_Recusa));
        Guid primeira = await ConvocarComRgAsync(candidata);
        await EnviarAceitoAsync(candidata, primeira, await ETagAsync(candidata, primeira));
        Guid segunda = await candidata.ConvocarNaSegundaChamadaAsync("AC");
        string aberto = await ETagAsync(candidata, segunda);

        await ConferirRecusasAsync(candidata.EnviarFormularioAsync(segunda, Habilitacao, new { }, aberto),
            HttpStatusCode.UnprocessableEntity, (null, "uniplus.selecao.preenchimento_da_convocacao.enviado_em_outra_convocacao"));

        (await ComprovantesAsync(candidata, segunda)).Should().BeEmpty();
    }

    private static async Task ConferirRecibosAsync(
        CandidataInscritaDeTeste candidata, Guid convocacao, JsonElement primeiro, JsonElement segundo)
    {
        List<ComprovanteInscricao> emitidos = await ComprovantesAsync(candidata, convocacao);
        emitidos.Should().HaveCount(2).And.OnlyContain(static c => c.FormularioCodigo == Habilitacao);
        string numero = emitidos[0].NumeroInscricao;
        Lido(primeiro).Should().Be((convocacao, Habilitacao, numero, 1, NoEnvio));
        Lido(segundo).Should().Be((convocacao, Habilitacao, numero, 2, NoEnvio));
        (await SituacaoAsync(candidata, convocacao)).Should().Be(SituacaoDoPreenchimento.Enviado);
    }

    private static (Guid, string?, string?, int, DateTimeOffset) Lido(JsonElement recibo) => (
        recibo.GetProperty("convocacaoId").GetGuid(),
        recibo.GetProperty("formularioCodigo").GetString(),
        recibo.GetProperty("numeroInscricao").GetString(),
        recibo.GetProperty("numeroDoComprovante").GetInt32(),
        recibo.GetProperty("instante").GetDateTimeOffset());

    private static Task<SituacaoDoPreenchimento> SituacaoAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        candidata.ConsultarAsync(db => db.PreenchimentosDoFormulario
            .Where(p => p.InscricaoId == candidata.InscricaoId && p.ConvocacaoId == convocacao)
            .Select(static p => p.Situacao).SingleAsync());

    // Na ampla concorrência o formulário só exige o RG.
    private static async Task<Guid> ConvocarComRgAsync(CandidataInscritaDeTeste candidata)
    {
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        await AnexarVerificadoAsync(candidata, convocacao, DocumentoDeTodos);
        return convocacao;
    }

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nomeDoProcesso) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, nomeDoProcesso);
}
