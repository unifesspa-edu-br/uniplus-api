namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class PreAnaliseComInclusaoNaRetificacaoTests
{
    private const string Base = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"etapas":[{"chave":"etapa","faseChave":"fase"}]}""";
    private const string Enviado = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"},{"chave":"nova","tipoFaseCodigo":"NOVA","unidadeResponsavelCodigo":"CEPS","inicio":"2027-01-01T00:00:00Z","fim":"2027-01-10T00:00:00Z","etapaDePreAnaliseChave":"conferir"}]},"etapas":[{"chave":"etapa","faseChave":"fase"},{"chave":"conferir","nome":"Conferência","tipoEtapaCodigo":"CONFERENCIA","faseChave":"nova","condicaoDoPublico":[[{"codigoDoDado":"MODALIDADE","operador":"IGUAL","valor":"AC"}]],"carater":"CONFERENCIA","faseProdutoraChave":"fase"}]}""";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_FaseApontaParaEtapaNova_AceitaEGrava(bool faseMantida)
    {
        CenarioDeRetificacaoPublicada cenario = Preparar();
        string enviado = faseMantida ? PreAnaliseNaFaseMantida() : Enviado;
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado,
            "Inclusão de fase", new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());
        (Result resposta, _) = await cenario.Servicos.RetificarAsync(comando, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), JsonNode.Parse(Base)!.AsObject());
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => $"{e.Field}: {e.Error.Code}: {e.Error.Message}")));
        cenario.Processo.CronogramaFases.Single(f => f.Chave.Valor == (faseMantida ? "fase" : "nova")).EtapaDePreAnaliseChave.Should().Be("conferir");
        cenario.Processo.Etapas.Should().Contain(e => e.Chave.Valor == "conferir");
    }

    private static string PreAnaliseNaFaseMantida() => Enviado
        .Replace("\"chave\":\"fase\"", "\"chave\":\"fase\",\"etapaDePreAnaliseChave\":\"conferir\"", StringComparison.Ordinal)
        .Replace("\"fim\":\"2027-01-10T00:00:00Z\",\"etapaDePreAnaliseChave\":\"conferir\"", "\"fim\":\"2027-01-10T00:00:00Z\"", StringComparison.Ordinal);

    private static CenarioDeRetificacaoPublicada Preparar()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComCronogramaPublicado([.. cenario.Processo.CronogramaFases.Select(FasesDoCronogramaDeTeste.CopiaDaFase)]);
        cenario.ComUnidadesVivas(cenario.Processo.CronogramaFases.Single().UnidadeResponsavel!,
            new UnidadeResponsavelSnapshot(CenarioDoRascunho.Ceps.Id, "CEPS", "CEPS", "Centro de Processos Seletivos"));
        cenario.Servicos.CadastrosDaRetificacao.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "NOVA", "Nova", null, true, false, null, false, false, false, "NO_EDITAL")]);
        cenario.Servicos.CadastrosDaRetificacao.TiposDeEtapa.ListarAtivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoEtapaView(Guid.CreateVersion7(), "CONFERENCIA", "Conferência", null, new AvaliacaoDasEtapasView(false, false, false, false, [], true))]);
        return cenario;
    }
}
