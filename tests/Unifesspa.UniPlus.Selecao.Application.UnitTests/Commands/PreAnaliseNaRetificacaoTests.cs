namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class PreAnaliseNaRetificacaoTests
{
    [Fact]
    public async Task Retificar_ChaveSemEtapaNoConjunto_RecusaVinculo()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComCronogramaPublicado([.. cenario.Processo.CronogramaFases.Select(FasesDoCronogramaDeTeste.CopiaDaFase)]);
        const string anterior = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]}}""";
        string enviado = anterior.Replace("\"chave\":\"fase\"", "\"chave\":\"fase\",\"etapaDePreAnaliseChave\":\"ausente\"", StringComparison.Ordinal);
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado,
            "Ajuste da pré-análise", new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());
        (Result resposta, _) = await cenario.Servicos.RetificarAsync(comando, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), JsonNode.Parse(anterior)!.AsObject());
        resposta.Errors.Should().Contain(e => e.Field == "/cronograma/fases/0/etapaDePreAnaliseChave" && e.Error.Code == "ProcessoSeletivo.VinculoDePreAnaliseIncoerente");
    }
}
