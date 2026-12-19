namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class TrocaDoRemanejamentoPublicadoTests
{
    [Theory]
    [InlineData("psr", false)]
    [InlineData("medicina", false)]
    [InlineData("psr", true)]
    [InlineData("medicina", true)]
    public async Task Retificar_TrocaDaOrdem_ConfereRemanejamentoPublicado(string nome, bool alterar)
    {
        CenarioDeRetificacaoPublicada cenario = Cenario(nome);
        JsonObject anterior = DocumentoAnterior();
        JsonObject enviado = DocumentoEnviado(nome, alterar);
        Result resposta = await Retificar(cenario, anterior, enviado);
        resposta.Errors.Should().NotContain(erro => erro.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
        resposta.Errors.Count(erro => erro.Error.Code == RetificacaoErrorCodes.RemanejamentoPublicadoAlterado).Should().Be(alterar ? 1 : 0);
    }

    [Theory]
    [InlineData("psr")]
    [InlineData("medicina")]
    public async Task Retificar_RetiradaSemInclusaoEDestinoAlterado_OrdenaRecusas(string nome)
    {
        CenarioDeRetificacaoPublicada cenario = Cenario(nome);
        JsonObject anterior = DocumentoAnterior();
        anterior["preenchimentoDasVagas"] = DocumentoEnviado(nome, false)["preenchimentoDasVagas"]!.DeepClone();
        Result resposta = await Retificar(cenario, anterior, DocumentoEnviado(nome, true));
        string[] codigos = [.. resposta.Errors.Select(erro => erro.Error.Code)];
        int portao = Array.IndexOf(codigos, RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
        int remanejamento = Array.IndexOf(codigos, RetificacaoErrorCodes.RemanejamentoPublicadoAlterado);
        int preenchimento = Array.IndexOf(codigos, PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada);
        preenchimento.Should().BeGreaterThanOrEqualTo(0);
        portao.Should().BeGreaterThan(preenchimento);
        remanejamento.Should().BeGreaterThan(portao);
    }

    [Fact]
    public async Task Retificar_RetiradaDaOrdemSemPreenchimento_RecusaComOrientacao()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario("psr");
        JsonObject enviado = DocumentoAnterior();
        enviado.Remove("ordemDeRemanejamento");
        Result resposta = await Retificar(cenario, DocumentoAnterior(), enviado);
        resposta.Errors.Should().Contain(e => e.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita && e.Error.Message.Contains("só sai junto", StringComparison.Ordinal));
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static CenarioDeRetificacaoPublicada Cenario(string nome)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComCronogramaPublicadoIgualAoDoProcesso();
        cenario.ComRemanejamentoAntigoPublicado(RemanejamentoAntigo(nome));
        return cenario;
    }

    private static ConfiguracaoCascataRemanejamento RemanejamentoAntigo(string nome)
    {
        byte[] bytes = Ler(nome, "envelope");
        string hash = JsonNode.Parse(bytes)!["hashesEdital"]!["hashSha256"]!.GetValue<string>();
        DocumentoCongelado documento = new(bytes, "0.0.59", PerfilCanonicoV1.Instancia.Algoritmo, hash);
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), documento, Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), "usuario-ficticio", DateTimeOffset.UnixEpoch);
        Result<EnvelopeReidratado> resultado = new EnvelopeCodec().Reidratar(versao);
        resultado.IsSuccess.Should().BeTrue();
        return resultado.Value!.Configuracao.Vagas.Cascata!;
    }

    private static JsonObject DocumentoAnterior() => JsonNode.Parse("""{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"ordemDeRemanejamento":{"destinoFinalCodigo":"AC"}}""")!.AsObject();

    private static JsonObject DocumentoEnviado(string nome, bool alterar)
    {
        JsonObject documento = DocumentoAnterior();
        documento.Remove("ordemDeRemanejamento");
        JsonNode ordem = JsonNode.Parse(Ler(nome, "exportacao"))!["ordemDeRemanejamento"]!;
        string final = ordem["destinoFinalCodigo"]!.GetValue<string>();
        JsonArray linhas = new();
        foreach (IGrouping<string, JsonNode?> grupo in ordem["destinos"]!.AsArray().GroupBy(destino => destino!["modalidadeOrigemCodigo"]!.GetValue<string>()))
            linhas.Add(new JsonObject { ["modalidadeCodigo"] = grupo.Key, ["destinos"] = new JsonArray([.. grupo.Select(destino => (JsonNode?)JsonValue.Create(destino!["modalidadeDestinoCodigo"]!.GetValue<string>())), JsonValue.Create(final)]) });
        if (alterar) linhas[0]!["destinos"]!.AsArray().RemoveAt(0);
        documento["preenchimentoDasVagas"] = new JsonObject { ["regraDeOcupacao"] = new JsonObject { ["codigo"] = "OCUPACAO", ["versao"] = "v1" }, ["ordemDeOcupacao"] = new JsonArray("MODALIDADE_INEXISTENTE"), ["quadroDeRemanejamento"] = linhas };
        return documento;
    }

    private static async Task<Result> Retificar(CenarioDeRetificacaoPublicada cenario, JsonObject anterior, JsonObject enviado)
    {
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), "Correção", new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());
        (Result resposta, _) = await cenario.Servicos.RetificarAsync(comando, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), anterior);
        return resposta;
    }

    private static byte[] Ler(string nome, string tipo) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "historicos-prd", $"{nome}-publicado-em-producao.{tipo}.json"));
}
