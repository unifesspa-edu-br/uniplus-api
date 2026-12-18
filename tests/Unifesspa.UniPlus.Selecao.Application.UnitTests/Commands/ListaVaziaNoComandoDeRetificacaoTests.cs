namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class ListaVaziaNoComandoDeRetificacaoTests
{
    private const string Condicao = """[[{"codigoDoDado":"COR_RACA","operador":"NENHUM_DE","valor":[]}]]""";
    private const string Base = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"etapas":[{"chave":"etapa"}]}""";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_ListaDoPublico_ExigeParNaVersaoVigente(bool gravada)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        if (gravada) cenario.Processo.Etapas.Single().DefinirCondicaoDoPublico(Predicado());
        ProcessoSeletivo copia = NovoProcessoConforme();
        if (gravada) copia.Etapas.Single().DefinirCondicaoDoPublico(Predicado());
        cenario.ComConfiguracaoPublicadaDe(copia);
        (Result resposta, _) = await Retificar(cenario, Documento(gravada), Documento(true));
        if (gravada) resposta.IsSuccess.Should().BeTrue(string.Join("; ", resposta.Errors.Select(static e => e.Error.Message)));
        else resposta.Errors.Should().Contain(e => e.Error.Message.Contains("Informe ao menos um valor.", StringComparison.Ordinal), $"sucesso={resposta.IsSuccess}; erro={resposta.Error?.Code}: {resposta.Error?.Message}");
    }

    private static PredicadoDnf Predicado() => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(0, CondicaoDnf.Criar("COR_RACA", Operador.NenhumDe, JsonSerializer.SerializeToElement(Array.Empty<string>())).Value!)]).Value!;

    private static JsonObject Documento(bool comCondicao)
    {
        JsonObject documento = JsonNode.Parse(Base)!.AsObject();
        if (comCondicao) documento["etapas"]![0]!["condicaoDoPublico"] = JsonNode.Parse(Condicao);
        return documento;
    }

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> Retificar(CenarioDeRetificacaoPublicada cenario, JsonObject anterior, JsonObject enviado)
    {
        IEsquemaDoDocumentoDaConfiguracao esquema = Substitute.For<IEsquemaDoDocumentoDaConfiguracao>();
        esquema.Forma.Returns(new EsquemaDoDocumentoDaConfiguracao().Forma);
        esquema.Avaliar(Arg.Any<JsonObject>()).Returns([]);
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), "Retificação",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());
        return cenario.Servicos.RetificarAsync(comando, esquema, anterior);
    }
}
