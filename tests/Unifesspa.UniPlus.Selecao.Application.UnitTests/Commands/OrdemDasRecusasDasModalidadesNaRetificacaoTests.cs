namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;
using AwesomeAssertions;
using NSubstitute;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRetificacaoDeProduto;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class OrdemDasRecusasDasModalidadesNaRetificacaoTests
{
    [Fact]
    public async Task Retificar_AlteracoesEModalidadesComRecusas_ConfiguraçãoPrecedeOperação()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComDuasFases();
        JsonObject anterior = Documento(cenario);
        JsonObject enviado = anterior.DeepClone().AsObject();
        enviado["cronograma"]!["fases"]![0]!["bancasRequeridas"]![0]!["tipoBancaCodigo"] = "OUTRO_TIPO";
        enviado["cronograma"]!["fases"]![0]!["bancasRequeridas"]![0]!["modalidadesDaConvocacao"] = new JsonArray("AC");
        enviado["cronograma"]!["fases"]![1]!["bancasRequeridas"]![0]!["modalidadesDaConvocacao"] = new JsonArray("AC");
        enviado["cronograma"]!["fases"]![1]!["bancasRequeridas"]![2]!["modalidadesDaConvocacao"] = new JsonArray("DESCONHECIDA");
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/cronograma/fases/1/bancasRequeridas/2/modalidadesDaConvocacao/0", "Banca.ModalidadeDaConvocacaoDesconhecida"),
            ("/cronograma/fases/1/bancasRequeridas/1", "Banca.CompetenciasSobrepostas"),
            ("/cronograma/fases/0/bancasRequeridas/0/tipoBancaCodigo", "Retificacao.AlteracaoAindaNaoAceita"),
            ("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao", "Retificacao.FaseEmAndamentoAlterada"));
    }

    private static CenarioDeRetificacaoPublicada CenarioComDuasFases()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo seletivo", [BancasDeTeste.DaFase(TipoDeBanca.Entrevista)], out _);
        FaseCronograma segunda = SegundaFase();
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, segunda], [], new([])).IsSuccess.Should().BeTrue();
        processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(processo.Id, processo.UnidadeAdministradoraOrigemId, processo.Declaracao());
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo));
        cenario.ComConfiguracaoPublicadaDoProcesso();
        cenario.ComCronogramaPublicadoIgualAoDoProcesso();
        ConfigurarFaseIniciadaEModalidades(cenario);
        return cenario;
    }

    private static void ConfigurarFaseIniciadaEModalidades(CenarioDeRetificacaoPublicada cenario)
    {
        FaseCronograma iniciada = cenario.Processo.CronogramaFases[0];
        cenario.Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([new(iniciada.TipoFaseOrigemId, iniciada.UnidadeResponsavel?.OrigemId)]));
        CadastrosDasVagasDoRascunhoDeTeste.CadastrarModalidades(cenario.Servicos.CadastrosDaRetificacao, [CadastrosVivos.Modalidade("AC")]);
        cenario.Servicos.ComModalidades(cenario.Servicos.CadastrosDaRetificacao.Modalidades);
        ConfigurarTipos(cenario);
    }

    private static FaseCronograma SegundaFase() => FaseCronograma.Criar(ChaveLocal.Criar("fase_posterior").Value,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "AVALIACAO", OrigemDataFase.NaExecucao, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, Inicio: null, Fim: new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
        [Banca("primeira"), Banca("segunda"), Banca("terceira")]).Value!;

    private static BancaRequerida Banca(string chave) => BancasDeTeste.DaFase(TipoDeBanca.Entrevista, ChaveLocal.Criar(chave).Value);

    private static JsonObject Documento(CenarioDeRetificacaoPublicada cenario)
    {
        FaseCronograma primeira = cenario.Processo.CronogramaFases[0];
        FaseCronograma segunda = cenario.Processo.CronogramaFases[^1];
        JsonObject documento = JsonNode.Parse("""{"cronograma":{"fases":[{"bancasRequeridas":[]},{"bancasRequeridas":[]}]},"etapas":[]}""")!.AsObject();
        documento["cronograma"]!["fases"]![0]!["chave"] = primeira.Chave.Valor;
        documento["cronograma"]!["fases"]![1]!["chave"] = segunda.Chave.Valor;
        DeclararPeriodo(documento["cronograma"]!["fases"]![0]!, primeira);
        DeclararPeriodo(documento["cronograma"]!["fases"]![1]!, segunda);
        documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray().Add(BancaDeclarada(primeira.BancasRequeridas.Single(banca => banca.Tipo.Codigo == TipoDeBanca.Entrevista).Chave.Valor));
        foreach (BancaRequerida banca in segunda.BancasRequeridas)
        {
            documento["cronograma"]!["fases"]![1]!["bancasRequeridas"]!.AsArray().Add(BancaDeclarada(banca.Chave.Valor));
        }
        return documento;
    }

    private static void DeclararPeriodo(JsonNode declaracao, FaseCronograma fase)
    {
        declaracao["inicio"] = fase.Inicio?.ToString("O");
        declaracao["fim"] = fase.Fim?.ToString("O");
    }
}
