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
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class BancasMantidasNaRetificacaoTests
{
    private const string Votacao = """{"modo":"COLEGIADA_COM_VOTACAO","integrantes":3,"suplentes":0,"quorum":2,"criterio":"MAIORIA_SIMPLES","desempate":"VOTO_DA_PRESIDENCIA","encerramento":"PRESIDENCIA_NO_QUORUM"}""";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_ComposicaoDaBancaMantidaEmFaseNaoIniciada_Aplica(bool naEtapa)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        JsonObject baseDoDocumento = Documento(cenario);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, naEtapa)["regraDeDeliberacao"]!["integrantes"] = 5;
        (Result resposta, _) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => e.Error.Message)));
        ProcessoSeletivo processo = cenario.EntradaCanonicalizada!.Processo;
        RegraDeDeliberacao? regra = naEtapa ? processo.Etapas.Single().Bancas.Single().RegraDeDeliberacao : processo.CronogramaFases.Single().BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.Entrevista).RegraDeDeliberacao;
        regra!.Integrantes.Should().Be(5);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_ModoDaBancaMantidaEmFaseNaoIniciada_Aplica(bool naEtapa)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        JsonObject baseDoDocumento = Documento(cenario);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, naEtapa)["regraDeDeliberacao"] = JsonNode.Parse("""{"modo":"ATO_INDIVIDUAL","integrantes":1,"suplentes":0}""");
        (Result resposta, _) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => e.Error.Message)));
        ProcessoSeletivo processo = cenario.EntradaCanonicalizada!.Processo;
        RegraDeDeliberacao? regra = naEtapa ? processo.Etapas.Single().Bancas.Single().RegraDeDeliberacao : processo.CronogramaFases.Single().BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.Entrevista).RegraDeDeliberacao;
        regra!.Modo.Should().Be(ModoDeDeliberacao.AtoIndividual);
        regra.Integrantes.Should().Be(1);
    }

    [Theory]
    [InlineData(false, "/cronograma/fases/0/bancasRequeridas/0")]
    [InlineData(true, "/etapas/0/bancas/0")]
    public async Task Retificar_RegraDaBancaMantidaRemovida_RecusaSemGravar(bool naEtapa, string ponteiro)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        JsonObject baseDoDocumento = Documento(cenario);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, naEtapa).Remove("regraDeDeliberacao");
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.Errors.Should().Contain(e => e.Error.Code == "Banca.RegraDeDeliberacaoObrigatoria" && e.Field == ponteiro);
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Theory]
    [InlineData("tipoBancaCodigo", "OUTRO")]
    [InlineData("formaDeAtribuicaoAosAvaliadores", "OUTRA")]
    [InlineData("limiteDeCadastrosPorAvaliador", "2")]
    public async Task Retificar_OutroCampoDaBancaMantida_Recusa(string campo, string valor)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        JsonObject baseDoDocumento = Documento(cenario);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, false)[campo] = valor;
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.Errors.Should().Contain(e => e.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita && e.Field == $"/cronograma/fases/0/bancasRequeridas/0/{campo}");
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Theory]
    [InlineData("categoriasDocumentoCodigos", "[\"CATEGORIA\"]")]
    [InlineData("modalidadesDaConvocacao", "[\"MODALIDADE\"]")]
    [InlineData("formaDaSessao", "{\"tipo\":\"PRESENCIAL\"}")]
    [InlineData("declaracaoDeParticipacao", "{\"texto\":\"Declaração\"}")]
    public async Task Retificar_CategoriaModalidadeSessaoOuLiberacao_Recusa(string campo, string valor)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        JsonObject baseDoDocumento = Documento(cenario);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, false)[campo] = JsonNode.Parse(valor);
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.Errors.Should().Contain(e => e.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita && e.Field!.StartsWith($"/cronograma/fases/0/bancasRequeridas/0/{campo}", StringComparison.Ordinal));
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_RegraDaBancaEmFaseIniciada_RecusaSemGravar()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        cenario.Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([new(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)]));
        JsonObject baseDoDocumento = Documento(cenario);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, false)["regraDeDeliberacao"]!["integrantes"] = 5;
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.Errors.Should().Contain(e => e.Error.Code == RetificacaoErrorCodes.FaseEmAndamentoAlterada);
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_RegraDaBancaEmFaseConcluida_RecusaSemGravar()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        ConcluirFase(cenario);
        JsonObject baseDoDocumento = Documento(cenario);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, false)["regraDeDeliberacao"]!["integrantes"] = 5;
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.Errors.Should().Contain(e => e.Error.Code == RetificacaoErrorCodes.FaseConcluidaAlterada);
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_LeituraEAlteracoesRecusadas_MantemOrdemDasCausas()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        IniciarFase(cenario);
        JsonObject baseDoDocumento = Documento(cenario);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, false)["regraDeDeliberacao"]!["suplentes"] = -1;
        enviado["classificacao"] = new JsonObject { ["regra"] = "outra" };
        (Result resposta, _) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.Errors.Where(e => e.Field is "/cronograma/fases/0/bancasRequeridas/0/regraDeDeliberacao/suplentes" or "/classificacao")
            .Select(e => e.Error.Code).Should().Equal("Banca.SuplentesInvalidos", RetificacaoErrorCodes.AlteracaoAindaNaoAceita, RetificacaoErrorCodes.FaseEmAndamentoAlterada);
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_IntegrantesDaBancaMantidaAbaixoDosCorretores_RecusaSemGravar()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComCorretores();
        JsonObject baseDoDocumento = DocumentoComCorretores(cenario);
        JsonObject enviado = baseDoDocumento.DeepClone().AsObject();
        Banca(enviado, true)["regraDeDeliberacao"]!["integrantes"] = 2;
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado, baseDoDocumento);
        resposta.Errors.Should().Contain(e => e.Error.Code == "Banca.IntegrantesAbaixoDoMinimo" && e.Field == "/etapas/0/bancas/0");
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static JsonObject DocumentoComCorretores(CenarioDeRetificacaoPublicada cenario)
    {
        JsonObject documento = JsonNode.Parse("""{"cronograma":{"fases":[{"inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"etapas":[{"bancas":[]}]}""")!.AsObject();
        documento["cronograma"]!["fases"]![0]!["chave"] = cenario.Processo.CronogramaFases.Single().Chave.Valor;
        documento["etapas"]![0]!["chave"] = cenario.Processo.Etapas.Single().Chave.Valor;
        JsonObject banca = BancaDeclarada(cenario.Processo.Etapas.Single().Bancas.Single().Chave.Valor);
        banca["tipoBancaCodigo"] = "BANCA_ANALISE_RECURSOS";
        documento["etapas"]![0]!["bancas"]!.AsArray().Add(banca);
        return documento;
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

    private static CenarioDeRetificacaoPublicada CenarioComBancasExistentes()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo seletivo", [BancasDeTeste.DaFase(TipoDeBanca.Entrevista)], out _);
        processo.Etapas.Single().DefinirBancas([BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista, ChaveLocal.Criar("entrevista_da_etapa").Value!)]);
        processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(processo.Id, processo.UnidadeAdministradoraOrigemId, processo.Declaracao());
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo));
        FaseCronograma fasePublicada = FasesDoCronogramaDeTeste.CopiaDaFase(processo.CronogramaFases.Single());
        fasePublicada.IncluirBancas([BancasDeTeste.DaFase(TipoDeBanca.Entrevista)]);
        cenario.ComCronogramaPublicado([fasePublicada]);
        cenario.ComUnidadesVivas(processo.CronogramaFases.Single().UnidadeResponsavel!, new UnidadeResponsavelSnapshot(CenarioDoRascunho.Ceps.Id, "CEPS", "CEPS", "Centro de Processos Seletivos"));
        ConfigurarTipos(cenario);
        return cenario;
    }

    private static CenarioDeRetificacaoPublicada CenarioComCorretores()
    {
        ProcessoSeletivo processo = ProcessoComCorrecaoIndependente.ComBancaDaEtapa(3);
        VersaoConfiguracao versao = processo.Publicar(ProcessoComCorrecaoIndependente.Pedido(processo, ProcessoComCorrecaoIndependente.ComOsNumerosDoSeed())).Value!;
        processo.DequeueDomainEvents();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, versao);
        cenario.ComCronogramaPublicado([.. processo.CronogramaFases.Select(FasesDoCronogramaDeTeste.CopiaDaFase)]);
        cenario.ComUnidadesVivas(processo.CronogramaFases.Single().UnidadeResponsavel!, new UnidadeResponsavelSnapshot(CenarioDoRascunho.Ceps.Id, "CEPS", "CEPS", "Centro de Processos Seletivos"));
        cenario.Servicos.ComCalendario(CalendarioVigenteReaderDeTeste.ComVigente());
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
