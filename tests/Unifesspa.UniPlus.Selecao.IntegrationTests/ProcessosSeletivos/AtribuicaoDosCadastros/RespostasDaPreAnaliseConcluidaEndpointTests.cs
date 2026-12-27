namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.PreAnalisePelaRotaDeTeste;

/// <summary>As respostas da conferência que o cadastro mostra a cada conclusão da pré-análise. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RespostasDaPreAnaliseConcluidaEndpointTests(CascadingFixture fixture)
{
    private const string BancaDePreAnalise = "banca_pre_analise";

    [Fact]
    public async Task Abrir_DepoisDeCadaConclusao_TrazAsRespostasDaUltima()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nameof(Abrir_DepoisDeCadaConclusao_TrazAsRespostasDaUltima), ajustar: DeclararItens);
        await PrepararAsync(caso);
        (await RespostasAsync(caso)).Should().Equal(null, null);

        await ConcluirComAsync(caso, "ATENDIDO", "NAO_ATENDIDO");
        (await RespostasAsync(caso)).Should().Equal("ATENDIDO", "NAO_ATENDIDO");
        await ReenviarEReabrirAsync(caso);
        await ConcluirComAsync(caso, "NAO_SE_APLICA", "ATENDIDO");

        (await RespostasAsync(caso)).Should().Equal("NAO_SE_APLICA", "ATENDIDO");
    }

    private static void DeclararItens(ProcessoSeletivo processo)
    {
        IdentidadeDaBanca banca = processo.IdentidadesDasBancas.Single(static identidade => identidade.Chave.Valor == BancaDePreAnalise);
        banca.ConciliarDeclaracao(banca.ComoDeclarada() with
        {
            Itens = [Item("legibilidade", "Documento legível", 1), Item("assinatura", "Assinatura presente", 2)],
        });
    }

    private static ItemDeConferencia Item(string chave, string texto, int posicao) =>
        ItemDeConferencia.Criar(ChaveLocal.Criar(chave).Value!, texto, posicao);

    private static async Task ConcluirComAsync(ConvocadaNaPreAnaliseDeTeste caso, params string[] respostas)
    {
        (JsonElement aberto, string etag) = await LerCadastroAsync(caso);
        JsonNode conclusao = JsonSerializer.SerializeToNode(Conclusao(aberto, []))!;
        for (int i = 0; i < respostas.Length; i++)
        {
            conclusao["marcacoes"]![i]!["resposta"] = respostas[i];
        }

        using HttpResponseMessage concluida = await PedirAsync(caso, HttpMethod.Post, "/conclusoes", conclusao, etag);
        JsonElement corpo = await concluida.Content.ReadFromJsonAsync<JsonElement>();
        concluida.StatusCode.Should().Be(HttpStatusCode.Created, corpo.ToString());
        caso.Candidata.IrPara(corpo.GetProperty("registradoEm").GetDateTimeOffset().AddMinutes(1));
    }

    private static async Task<string?[]> RespostasAsync(ConvocadaNaPreAnaliseDeTeste caso) =>
        [.. (await LerCadastroAsync(caso)).Corpo.GetProperty("itensDeConferencia").EnumerateArray()
            .Select(static item => item.TryGetProperty("resposta", out JsonElement resposta) ? resposta.GetString() : null)];
}
