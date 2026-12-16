namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class ItensDeBancaMantidaNaRetificacaoTests
{
    private const string Votacao = """{"modo":"COLEGIADA_COM_VOTACAO","integrantes":3,"suplentes":0,"quorum":2,"criterio":"MAIORIA_SIMPLES","desempate":"VOTO_DA_PRESIDENCIA","encerramento":"PRESIDENCIA_NO_QUORUM"}""";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_ItensEmFaseNaoIniciada_AplicaEGrava(bool naEtapa)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        string chave = ChaveDaBanca(cenario, naEtapa);
        IdentidadeDaBanca identidade = cenario.Processo.IdentidadesDasBancas.Single(b => b.Lugar == (naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase) && b.Chave.Valor == chave);
        identidade.ConciliarDeclaracao(identidade.ComoDeclarada() with { Itens = [ItemDeConferencia.Criar(ChaveLocal.Criar("documento").Value, "Texto anterior", 1)] });
        JsonObject baseDoDocumento = Documento(cenario);
        Banca(baseDoDocumento, naEtapa)["itensDeConferencia"] = JsonNode.Parse("""[{"chave":"documento","texto":"Texto anterior"}]""");
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, naEtapa)["itensDeConferencia"]![0]!["texto"] = "Conferir documento";
        (Result resposta, _) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => e.Error.Message)));
        cenario.EntradaCanonicalizada!.Processo.IdentidadesDasBancas.Single(b => b.Lugar == (naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase) && b.Chave.Valor == chave)
            .ItensDeConferencia.Should().ContainSingle().Which.Texto.Should().Be("Conferir documento");
        await cenario.Servicos.Repositorio.Received(1).AdicionarVersaoConfiguracaoAsync(Arg.Any<VersaoConfiguracao>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Retificar_ItensEmFaseIniciadaOuConcluida_RecusaSemGravar(bool naEtapa, bool concluida)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        if (concluida) ConcluirFase(cenario); else IniciarFase(cenario);
        JsonObject baseDoDocumento = Documento(cenario);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, naEtapa)["itensDeConferencia"] = JsonNode.Parse("""[{"chave":"documento","texto":"Conferir documento"}]""");
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.Errors.Should().Contain(e => e.Error.Code == (concluida ? RetificacaoErrorCodes.FaseConcluidaAlterada : RetificacaoErrorCodes.FaseEmAndamentoAlterada));
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Theory]
    [InlineData(false, "/cronograma/fases/0/bancasRequeridas/0")]
    [InlineData(true, "/etapas/0/bancas/0")]
    public async Task Retificar_ChaveRepetidaETextoVazio_RecusaChaveSemGravar(bool naEtapa, string ponteiro)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        JsonObject baseDoDocumento = Documento(cenario);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, naEtapa)["itensDeConferencia"] = JsonNode.Parse("""[{"chave":"documento","texto":"Conferir"},{"chave":"documento","texto":""}]""");
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.Errors.Should().ContainSingle().Which.Should().Match<FieldError>(e => e.Field == $"{ponteiro}/itensDeConferencia/1/chave" && e.Error.Code == DocumentoDaConfiguracaoErrorCodes.ChaveRepetida);
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Theory]
    [InlineData(false, "/cronograma/fases/0/bancasRequeridas/0")]
    [InlineData(true, "/etapas/0/bancas/0")]
    public async Task Retificar_ItensInvalidos_AcumulaRecusasSemGravar(bool naEtapa, string ponteiro)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        JsonObject baseDoDocumento = Documento(cenario);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, naEtapa)["itensDeConferencia"] = JsonNode.Parse("""[{"chave":"primeiro","texto":""},{"chave":"segundo","texto":""}]""");
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        if (naEtapa) resposta.Errors.Should().ContainSingle(e => e.Field == "/etapas" && e.Error.Code == ProcessoSeletivoErrorCodes.ConformidadeInsuficiente);
        resposta.Errors.Where(e => e.Field!.StartsWith(ponteiro, StringComparison.Ordinal)).Select(e => (e.Field, e.Error.Code))
            .Should().Equal(($"{ponteiro}/itensDeConferencia/0/texto", DocumentoDaConfiguracaoErrorCodes.ValorInvalido),
                ($"{ponteiro}/itensDeConferencia/1/texto", DocumentoDaConfiguracaoErrorCodes.ValorInvalido));
        resposta.Errors.Should().HaveCount(naEtapa ? 3 : 2);
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Theory]
    [InlineData(false, "/cronograma/fases/0/bancasRequeridas/0")]
    [InlineData(true, "/etapas/0/bancas/0")]
    public async Task Retificar_ModalidadesDaBancaMantida_RecusaSemGravar(bool naEtapa, string ponteiro)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        JsonObject baseDoDocumento = Documento(cenario);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, naEtapa)["modalidadesDaConvocacao"] = JsonNode.Parse("""["AC"]""");
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.Errors.Should().Contain(e => e.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita && e.Field!.StartsWith($"{ponteiro}/modalidadesDaConvocacao", StringComparison.Ordinal));
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Theory]
    [InlineData(false, "/cronograma/fases/0/bancasRequeridas/0")]
    [InlineData(true, "/etapas/0/bancas/0")]
    public async Task Retificar_LeituraEAlteracoesRecusadas_MantemOrdemDasCausas(bool naEtapa, string ponteiro)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        IniciarFase(cenario);
        JsonObject baseDoDocumento = Documento(cenario);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, naEtapa)["itensDeConferencia"] = JsonNode.Parse("""[{"chave":"documento","texto":""}]""");
        enviado["classificacao"] = new JsonObject { ["regra"] = "outra" };
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.Errors.Where(e => e.Field == $"{ponteiro}/itensDeConferencia/0/texto" || e.Field == "/classificacao" || e.Error.Code == RetificacaoErrorCodes.FaseEmAndamentoAlterada)
            .Select(e => e.Error.Code).Should().Equal(DocumentoDaConfiguracaoErrorCodes.ValorInvalido, RetificacaoErrorCodes.AlteracaoAindaNaoAceita, RetificacaoErrorCodes.FaseEmAndamentoAlterada);
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static void IniciarFase(CenarioDeRetificacaoPublicada cenario)
    {
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        cenario.Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([new(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)]));
    }

    private static void ConcluirFase(CenarioDeRetificacaoPublicada cenario)
    {
        IniciarFase(cenario);
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        AtoDoProcesso[] atos = [.. fase.Produtos.Select(produto => AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(Guid.CreateVersion7(), cenario.Processo.Id, produto.AtoCodigo, "Resultado", "1/2026", new DateOnly(2026, 1, 1),
                "Direção", "ceps", "processo", Guid.CreateVersion7(), [],
                PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(IdentidadeDoItemDoEdital.DaFase(fase, produto), 1)), Agora).Value!)];
        cenario.Servicos.Atos.ListarDoProcessoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(atos);
    }

    private static JsonObject Documento(CenarioDeRetificacaoPublicada cenario)
    {
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        EtapaProcesso etapa = cenario.Processo.Etapas.Single();
        JsonObject documento = JsonNode.Parse("""{"cronograma":{"fases":[{"bancasRequeridas":[]}]},"etapas":[{"bancas":[]}]}""")!.AsObject();
        documento["cronograma"]!["fases"]![0]!["chave"] = fase.Chave.Valor;
        documento["cronograma"]!["fases"]![0]!["inicio"] = "2026-01-01T00:00:00Z";
        documento["cronograma"]!["fases"]![0]!["fim"] = "2026-01-31T00:00:00Z";
        documento["etapas"]![0]!["chave"] = etapa.Chave.Valor;
        documento["etapas"]![0]!["faseChave"] = fase.Chave.Valor;
        documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray().Add(BancaDeclarada(fase.BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.Entrevista).Chave.Valor));
        documento["etapas"]![0]!["bancas"]!.AsArray().Add(BancaDeclarada(etapa.Bancas.Single().Chave.Valor));
        return documento;
    }

    private static JsonObject BancaDeclarada(string chave) => new()
    {
        ["chave"] = chave,
        ["tipoBancaCodigo"] = "BANCA_ENTREVISTA",
        ["regraDeDeliberacao"] = JsonNode.Parse(Votacao),
    };

    private static JsonObject Banca(JsonObject documento, bool naEtapa) => naEtapa
        ? documento["etapas"]![0]!["bancas"]![0]!.AsObject()
        : documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]![0]!.AsObject();

    private static string ChaveDaBanca(CenarioDeRetificacaoPublicada cenario, bool naEtapa) => naEtapa
        ? cenario.Processo.Etapas.Single().Bancas.Single().Chave.Valor
        : cenario.Processo.CronogramaFases.Single().BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.Entrevista).Chave.Valor;

    private static CenarioDeRetificacaoPublicada CenarioComBancasExistentes()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo seletivo", [BancasDeTeste.DaFase(TipoDeBanca.Entrevista)], out _);
        processo.Etapas.Single().DefinirBancas([BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista, ChaveLocal.Criar("entrevista_da_etapa").Value!)]);
        processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(processo.Id, processo.UnidadeAdministradoraOrigemId, processo.Declaracao());
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo));
        cenario.ComConfiguracaoPublicadaDoProcesso();
        FaseCronograma fasePublicada = FasesDoCronogramaDeTeste.CopiaDaFase(processo.CronogramaFases.Single());
        fasePublicada.IncluirBancas([.. processo.CronogramaFases.Single().BancasRequeridas]);
        cenario.ComCronogramaPublicado([fasePublicada]);
        cenario.ComUnidadesVivas(processo.CronogramaFases.Single().UnidadeResponsavel!, new UnidadeResponsavelSnapshot(CenarioDoRascunho.Ceps.Id, "CEPS", "CEPS", "Centro de Processos Seletivos"));
        ConfigurarTipos(cenario);
        return cenario;
    }

    private static void ConfigurarTipos(CenarioDeRetificacaoPublicada cenario) =>
        cenario.Servicos.CadastrosDaRetificacao.TiposDeBanca.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
        [Tipo(TipoDeBanca.AnaliseDeRecursos, PapelDaBanca.JulgaAPrimeiraInstancia), Tipo(TipoDeBanca.Heteroidentificacao),
         Tipo(TipoDeBanca.AvaliacaoBiopsicossocial), Tipo(TipoDeBanca.Entrevista)]);

    private static TipoBancaView Tipo(TipoDeBanca tipo, PapelDaBanca papel = PapelDaBanca.AvaliaOMerito) =>
        new(Guid.CreateVersion7(), tipo, "Banca", null, null, papel, false, false,
            papel == PapelDaBanca.AvaliaOMerito ? [TipoMotivoDeDecisao.NotaDaEtapa] : []);

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarAsync(CenarioDeRetificacaoPublicada cenario, JsonObject enviado, JsonObject documentoBase)
    {
        IEsquemaDoDocumentoDaConfiguracao esquema = Substitute.For<IEsquemaDoDocumentoDaConfiguracao>();
        esquema.Forma.Returns(new EsquemaDoDocumentoDaConfiguracao().Forma);
        esquema.Avaliar(Arg.Any<JsonObject>()).Returns([]);
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), "Inclusão de banca",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());
        return cenario.Servicos.RetificarAsync(comando, esquema, documentoBase);
    }
}
