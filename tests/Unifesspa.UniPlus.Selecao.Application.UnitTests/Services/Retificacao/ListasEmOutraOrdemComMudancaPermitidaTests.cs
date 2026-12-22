namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao.PublicacaoDoDocumentoDeTeste;

/// <summary>
/// Uma mudança permitida, com todas as listas em que a ordem não conta escritas ao contrário, recebe na análise e no envio a mesma
/// resposta que recebe com as listas na ordem publicada. Nenhuma conferência posterior à comparação vê na ordem uma mudança.
/// </summary>
public sealed class ListasEmOutraOrdemComMudancaPermitidaTests
{
    [Fact]
    public void Comparar_TodasAsListasEmOutraOrdem_NaoApontaDiferenca() =>
        Comparar(Publicar(Completo()), ListasEmOutraOrdemDeTeste.Inverter(Completo())).Itens.Select(static item => item.ToString()).Should().BeEmpty();

    [Theory]
    [InlineData("incluir exigência", "Documentos exigidos")]
    [InlineData("mudar o fim da fase", "Cronograma")]
    public async Task Analisar_MudancaPermitida_SoEla(string mudanca, string parte)
    {
        AnaliseDaRetificacaoDto publicada = await CenarioDaConfiguracaoCompletaPublicada.AnalisarAsync(Mudado(mudanca));
        AnaliseDaRetificacaoDto invertida = await CenarioDaConfiguracaoCompletaPublicada.AnalisarAsync(ListasEmOutraOrdemDeTeste.Inverter(Mudado(mudanca)));

        invertida.PartesAlteradas.Select(static alterada => alterada.Nome).Should().Equal(parte);
        AfirmarSemRecusaDaRetificacao(publicada.Errors, invertida.Errors);
    }

    [Theory]
    [InlineData("incluir exigência")]
    [InlineData("mudar o fim da fase")]
    public async Task Enviar_MudancaPermitida_AMesmaResposta(string mudanca)
    {
        IReadOnlyList<FieldError> publicada = await CenarioDaConfiguracaoCompletaPublicada.EnviarAsync(Mudado(mudanca));
        IReadOnlyList<FieldError> invertida = await CenarioDaConfiguracaoCompletaPublicada.EnviarAsync(ListasEmOutraOrdemDeTeste.Inverter(Mudado(mudanca)));

        AfirmarSemRecusaDaRetificacao(publicada, invertida);
    }

    // O que prova que as conferências da retificação rodam neste cenário: sem isso, a ausência de recusa não diria nada.
    [Fact]
    public async Task AnalisarEEnviar_MudancaNaoPermitida_RecusamAMudanca()
    {
        JsonObject enviado = Mudado("incluir exigência");
        enviado["documentosExigidos"]!["regrasDeComprovacao"]![0]!["basesLegais"]!.AsArray().RemoveAt(0);

        IReadOnlyList<FieldError> daAnalise = [.. (await CenarioDaConfiguracaoCompletaPublicada.AnalisarAsync(enviado)).Errors];
        IReadOnlyList<FieldError> doEnvio = await CenarioDaConfiguracaoCompletaPublicada.EnviarAsync(enviado);

        daAnalise.Should().Contain(static erro => erro.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
        doEnvio.Should().Contain(static erro => erro.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
    }

    // A configuração completa cobre todas as listas e não é um edital publicável: as recusas dela são as mesmas nas duas ordens.
    private static void AfirmarSemRecusaDaRetificacao(IEnumerable<FieldError> naOrdemPublicada, IEnumerable<FieldError> emOutraOrdem)
    {
        emOutraOrdem.Where(static erro => erro.Error.Code.StartsWith("Retificacao.", StringComparison.Ordinal))
            .Select(static erro => $"{erro.Field}: {erro.Error.Message}").Should().BeEmpty();
        emOutraOrdem.Select(static erro => (erro.Error.Code, erro.Error.Message)).Should()
            .BeEquivalentTo(naOrdemPublicada.Select(static erro => (erro.Error.Code, erro.Error.Message)));
    }

    private static JsonObject Mudado(string mudanca)
    {
        JsonObject documento = Completo();
        if (mudanca == "incluir exigência") IncluirExigencia(documento["documentosExigidos"]!);
        else documento["cronograma"]!["fases"]![3]!["fim"] = "2027-02-20T14:00:00Z";
        return documento;
    }

    private static void IncluirExigencia(JsonNode documentosExigidos)
    {
        documentosExigidos["exigencias"]!.AsArray().Add(new JsonObject
        {
            ["chave"] = "exigencia_nova",
            ["tipoDocumentoCodigo"] = "DOCUMENTO_A",
            ["faseChave"] = "fase_inscricao",
            ["formularioCodigo"] = "INSCRICAO",
            ["aplicabilidade"] = "GERAL",
            ["obrigatorio"] = true,
        });
        documentosExigidos["regrasDeComprovacao"]!.AsArray().Add(new JsonObject { ["forma"] = "DOCUMENTO", ["exigenciaChave"] = "exigencia_nova" });
    }
}
