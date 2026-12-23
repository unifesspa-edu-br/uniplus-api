namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>
/// Os arquivos alterados pela borda depois do envio do formulário de uma convocação. O envio se grava direto no banco.
/// Pessoas fictícias.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class CorrecaoPendenteNaConvocacaoEndpointTests(CascadingFixture fixture)
{
    private const string Certidao = "CERTIDAO_DO_MENOR";

    private static readonly (string?, string) OutraConvocacao =
        (null, "uniplus.selecao.preenchimento_da_convocacao.enviado_em_outra_convocacao");

    [Fact(DisplayName = "Depois do envio, o arquivo novo e a retirada ficam na correção pendente, e o enviado continua guardado")]
    public async Task Alterar_DepoisDoEnvio_FicaNaCorrecaoPendente()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Alterar_DepoisDoEnvio_FicaNaCorrecaoPendente));
        Guid convocacao = await ConvocarAsync(candidata);
        (Guid enviado, Guid apresentacao) = await AnexarRgAsync(candidata, convocacao);
        await MarcarEnviadoAsync(candidata, convocacao);

        (Guid novo, Guid daCorrecao) = await AnexarRgAsync(candidata, convocacao);
        await RemoverAsync(candidata, convocacao, enviado);
        await RemoverAsync(candidata, convocacao, enviado);

        daCorrecao.Should().NotBe(apresentacao);
        (await ApresentacaoDoArquivoAsync(candidata, enviado)).Should().Be(apresentacao);
        (await ApresentacaoDoArquivoAsync(candidata, novo)).Should().BeNull();
        (await ContarCorrecoesAsync(candidata)).Should().Be(1);
        await ConferirMarcasAsync(candidata, convocacao, enviado, novo);
    }

    [Fact(DisplayName = "A pessoa do grupo ainda não gravada só recebe arquivo depois do envio do formulário")]
    public async Task Iniciar_PessoaNaoGravada_SoDepoisDoEnvio()
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(
            fixture, ProcessoComFamiliaNaHabilitacaoDeTeste.Montar(nameof(Iniciar_PessoaNaoGravada_SoDepoisDoEnvio)));
        Guid convocacao = await ConvocarAsync(candidata);
        await GuardarFamiliaAsync(candidata, convocacao, Candidata, Mae);
        Guid certidao = await ExigenciaDaPessoaNaTelaAsync(candidata, convocacao);
        await ConferirRecusasAsync(candidata.IniciarEnvioAsync(convocacao, Habilitacao, Pedido(certidao, "filho")),
            HttpStatusCode.UnprocessableEntity, ("ocorrenciaId", "uniplus.selecao.documento_da_inscricao.ocorrencia_invalida"));
        await MarcarEnviadoAsync(candidata, convocacao);

        Guid arquivo = (await IniciarAsync(candidata, convocacao, Pedido(certidao, "filho"))).Arquivo;
        await ConfirmarAsync(candidata, convocacao, arquivo);

        (await ApresentacaoDoArquivoAsync(candidata, arquivo)).Should().BeNull();
        (await ContarCorrecoesAsync(candidata)).Should().Be(1);
    }

    [Fact(DisplayName = "O formulário enviado em outra convocação não tem os arquivos alterados por esta")]
    public async Task Alterar_EnviadoEmOutraConvocacao_Recusa()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Alterar_EnviadoEmOutraConvocacao_Recusa));
        Guid primeira = await ConvocarAsync(candidata);
        Guid enviado = (await AnexarRgAsync(candidata, primeira)).Arquivo;
        Guid pendente = (await IniciarRgAsync(candidata, primeira)).Arquivo;
        await MarcarEnviadoAsync(candidata, primeira);
        Guid segunda = await candidata.ConvocarNaSegundaChamadaAsync("LB_EP");
        Guid exigencia = await ExigenciaAsync(candidata, segunda, DocumentoDeTodos);

        await ConferirRecusasAsync(candidata.IniciarEnvioAsync(segunda, Habilitacao, Pedido(exigencia)),
            HttpStatusCode.UnprocessableEntity, OutraConvocacao);
        await ConferirRecusasAsync(candidata.ConfirmarEnvioAsync(segunda, Habilitacao, pendente, ETagDoArmazenamento),
            HttpStatusCode.UnprocessableEntity, OutraConvocacao);
        await ConferirRecusasAsync(candidata.RemoverArquivoAsync(segunda, Habilitacao, enviado),
            HttpStatusCode.UnprocessableEntity, OutraConvocacao);
        await ConferirSemAcoesAsync(candidata, segunda);
    }

    private static async Task ConferirMarcasAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Guid retirado, Guid novo)
    {
        List<JsonElement> arquivos = [.. Documento(await DocumentosAsync(candidata, convocacao), DocumentoDeTodos)
            .GetProperty("arquivos").EnumerateArray()];

        Marcas(arquivos, retirado).Should().Be((false, true));
        Marcas(arquivos, novo).Should().Be((true, false));
    }

    private static (bool DaCorrecao, bool Retirado) Marcas(List<JsonElement> arquivos, Guid arquivo)
    {
        JsonElement achado = arquivos.Single(a => a.GetProperty("arquivoId").GetGuid() == arquivo);
        return (achado.GetProperty("daCorrecaoPendente").GetBoolean(), achado.GetProperty("retiradoNaCorrecaoPendente").GetBoolean());
    }

    private static async Task ConferirSemAcoesAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        JsonElement documento = Documento(await DocumentosAsync(candidata, convocacao), DocumentoDeTodos);
        documento.GetProperty("acoes").GetProperty("podeEnviarArquivo").GetBoolean().Should().BeFalse();
        documento.GetProperty("arquivos").EnumerateArray()
            .Select(static a => a.GetProperty("acoes").GetProperty("podeRemover").GetBoolean())
            .Should().Equal(false);
    }

    // A pessoa só está na tela: a exigência dela se lê pela prévia.
    private static async Task<Guid> ExigenciaDaPessoaNaTelaAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        object naTela = new
        {
            grupos = new Dictionary<string, object[]> { [GrupoDaFamilia] = [Candidata, Mae, Filho] },
        };
        return Documento(await PreverAsync(candidata, convocacao, naTela), Certidao, "filho").GetProperty("exigenciaId").GetGuid();
    }

    private static async Task<(Guid Arquivo, Guid Apresentacao)> IniciarRgAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        await IniciarAsync(candidata, convocacao, Pedido(await ExigenciaAsync(candidata, convocacao, DocumentoDeTodos)));

    private static async Task<(Guid Arquivo, Guid Apresentacao)> AnexarRgAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        (Guid Arquivo, Guid Apresentacao) iniciado = await IniciarRgAsync(candidata, convocacao);
        await ConfirmarAsync(candidata, convocacao, iniciado.Arquivo);
        return iniciado;
    }

    private static async Task RemoverAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Guid arquivo)
    {
        using HttpResponseMessage resposta = await candidata.RemoverArquivoAsync(convocacao, Habilitacao, arquivo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    // Ainda não há rota de envio: o preenchimento da convocação passa a enviado direto no banco.
    private static async Task MarcarEnviadoAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        (await candidata.ConsultarAsync(db => db.PreenchimentosDoFormulario
            .Where(p => p.InscricaoId == candidata.InscricaoId && p.ConvocacaoId == convocacao)
            .ExecuteUpdateAsync(alteracao => alteracao
                .SetProperty(p => p.Situacao, SituacaoDoPreenchimento.Enviado)
                .SetProperty(p => p.EnviadoEm, InicioDoEnvio))))
        .Should().Be(1);

    private static Task<Guid?> ApresentacaoDoArquivoAsync(CandidataInscritaDeTeste candidata, Guid arquivo) =>
        candidata.ConsultarAsync(db => db.ArquivosDaApresentacao.Where(a => a.Id == arquivo).Select(static a => a.ApresentacaoId).SingleAsync());

    private static Task<int> ContarCorrecoesAsync(CandidataInscritaDeTeste candidata) =>
        candidata.ConsultarAsync(db => db.CorrecoesPendentes.CountAsync(c => c.InscricaoId == candidata.InscricaoId));

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nomeDoProcesso) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, nomeDoProcesso);
}
