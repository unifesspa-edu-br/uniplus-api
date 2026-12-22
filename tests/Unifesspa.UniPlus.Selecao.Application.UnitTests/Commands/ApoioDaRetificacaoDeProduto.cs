namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

internal static class ApoioDaRetificacaoDeProduto
{
    private const string Votacao = """{"modo":"COLEGIADA_COM_VOTACAO","integrantes":3,"suplentes":0,"quorum":2,"criterio":"MAIORIA_SIMPLES","desempate":"VOTO_DA_PRESIDENCIA","encerramento":"PRESIDENCIA_NO_QUORUM"}""";

    internal static void IniciarFase(CenarioDeRetificacaoPublicada cenario)
    {
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        cenario.Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([new(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)]));
    }

    internal static void ConcluirFase(CenarioDeRetificacaoPublicada cenario)
    {
        IniciarFase(cenario);
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        AtoDoProcesso[] atos = [.. fase.Produtos.Select(produto => AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(Guid.CreateVersion7(), cenario.Processo.Id, produto.AtoCodigo, "Resultado", "1/2026", new DateOnly(2026, 1, 1),
                "Direção", "ceps", "processo", Guid.CreateVersion7(), [],
                PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(IdentidadeDoItemDoEdital.DaFase(fase, produto), 1)), Agora).Value!)];
        cenario.Servicos.Atos.ListarDoProcessoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(atos);
    }

    internal static JsonObject Documento(CenarioDeRetificacaoPublicada cenario)
    {
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        EtapaProcesso etapa = cenario.Processo.Etapas.Single();
        JsonObject documento = JsonNode.Parse("""{"cronograma":{"fases":[{"bancasRequeridas":[]}]},"etapas":[{"bancas":[]}]}""")!.AsObject();
        documento["cronograma"]!["fases"]![0]!["chave"] = fase.Chave.Valor;
        documento["cronograma"]!["fases"]![0]!["inicio"] = "2026-01-01T00:00:00Z";
        documento["cronograma"]!["fases"]![0]!["fim"] = "2026-01-31T00:00:00Z";
        documento["etapas"]![0]!["chave"] = etapa.Chave.Valor;
        documento["etapas"]![0]!["faseChave"] = fase.Chave.Valor;
        documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray().Add(BancaDeclarada(fase.BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.HomologacaoDasInscricoes).Chave.Valor, "BANCA_HOMOLOGACAO_INSCRICOES"));
        documento["etapas"]![0]!["bancas"]!.AsArray().Add(BancaDeclarada(etapa.Bancas.Single().Chave.Valor));
        DeclararPublicacoes(documento);
        return documento;
    }

    private static void DeclararPublicacoes(JsonObject documento)
    {
        documento["cronograma"]!["fases"]![0]!["publicacoesPrevistas"] = JsonNode.Parse("""[{"atoCodigo":"RESULTADO_CLASSIFICACAO","papel":"DEFINITIVO"}]""");
        documento["etapas"]![0]!["publicacoesPrevistas"] = JsonNode.Parse("""[{"atoCodigo":"RESULTADO_CLASSIFICACAO","papel":"DEFINITIVO"}]""");
    }

    internal static JsonObject BancaDeclarada(string chave, string tipo = "BANCA_ENTREVISTA") => new()
    {
        ["chave"] = chave,
        ["tipoBancaCodigo"] = tipo,
        ["regraDeDeliberacao"] = JsonNode.Parse(Votacao),
        ["modalidadesDaConvocacao"] = new JsonArray("AC"),
    };

    internal static CenarioDeRetificacaoPublicada Cenario(bool comBanca = false, bool semMomento = false)
    {
        ProcessoSeletivo processo = ProcessoComProdutos(comBanca);
        if (semMomento) processo.DefinirPreenchimentoDasVagas(
            RegrasDoPreenchimentoDeTeste.Ampla(RegrasDoPreenchimentoDeTeste.Ocupacao, RegrasDoPreenchimentoDeTeste.Quadro) with { Momento = null }).IsSuccess.Should().BeTrue();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, semMomento ? PublicarVersaoAnterior(processo) : Publicar(processo));
        cenario.ComConfiguracaoPublicadaDoProcesso();
        cenario.ComUnidadesVivas(processo.CronogramaFases.Single().UnidadeResponsavel!, new UnidadeResponsavelSnapshot(CenarioDoRascunho.Ceps.Id, "CEPS", "CEPS", "Centro de Processos Seletivos"));
        ConfigurarTipos(cenario);
        return cenario;
    }

    private static VersaoConfiguracao PublicarVersaoAnterior(ProcessoSeletivo processo)
    {
        ProcessoSeletivo conforme = NovoProcessoConforme();
        CenarioDeCongelamento dados = new() { Dados = DadosDoEdital(), Documento = new DocumentoCongelado(EnvelopeCongeladoDeTeste.SemAnexos(), "1.1", "canonical-json/sha256@v1", ProcessoSeletivoConformeBuilder.HashFixo), AtorUsuarioContaId = "user-conta-1", Relogio = new RelogioFixo(Agora) };
        Result<VersaoConfiguracao> resultado = processo.Publicar(dados, conforme.Declaracao(), CadastrosDeTeste.Para(conforme));
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors));
        processo.DequeueDomainEvents();
        return resultado.Value!;
    }

    private static ProcessoSeletivo ProcessoComProdutos(bool comBanca)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo seletivo", out _);
        processo.Etapas.Single().DefinirBancas([BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista, ChaveLocal.Criar("entrevista_da_etapa").Value!)]);
        processo.Etapas.Single().DefinirTiposDeDecisao(["NOTA_DA_ETAPA"]).IsSuccess.Should().BeTrue();
        FaseCronograma fase = processo.CronogramaFases.Single();
        processo.Etapas.Single().DefinirProdutos([ProdutoDaEtapa.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo)]);
        if (comBanca)
        {
            ((IProdutoPublicado)fase.Produtos.Single(produto => produto.Papel == PapelDaPublicacaoPrevista.Definitivo)).AtualizarBanca(fase.BancasRequeridas.Single(banca => banca.Tipo.Codigo == TipoDeBanca.HomologacaoDasInscricoes).Chave.Valor);
            ((IProdutoPublicado)processo.Etapas.Single().Produtos.Single()).AtualizarBanca(processo.Etapas.Single().Bancas.Single().Chave.Valor);
        }
        processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(processo.Id, processo.UnidadeAdministradoraOrigemId, processo.Declaracao());
        DeclararModalidadeDaBancaDaEtapa(processo);
        return processo;
    }

    internal static void DeclararModalidadeDaBancaDaEtapa(ProcessoSeletivo processo)
    {
        IdentidadeDaBanca banca = processo.IdentidadesDasBancas.Single(i => i.Chave == processo.Etapas.Single().Bancas.Single().Chave);
        banca.ConciliarDeclaracao(new(banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", CadastrosVivos.IdentidadeDe("AC"))], []));
    }

    internal static void ConfigurarTipos(CenarioDeRetificacaoPublicada cenario, bool incluirHomologacao = true)
    {
        List<TipoBancaView> tipos =
        [Tipo(TipoDeBanca.AnaliseDeRecursos, PapelDaBanca.JulgaAPrimeiraInstancia), Tipo(TipoDeBanca.Heteroidentificacao),
         Tipo(TipoDeBanca.AvaliacaoBiopsicossocial), Tipo(TipoDeBanca.Entrevista)];
        if (incluirHomologacao) tipos.Add(Tipo(TipoDeBanca.HomologacaoDasInscricoes));
        cenario.Servicos.CadastrosDaRetificacao.TiposDeBanca.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(tipos);
    }

    internal static TipoBancaView Tipo(TipoDeBanca tipo, PapelDaBanca papel = PapelDaBanca.AvaliaOMerito) =>
        new(Guid.CreateVersion7(), tipo, "Banca", null, null, papel, false, false,
            papel != PapelDaBanca.AvaliaOMerito ? [] : tipo == TipoDeBanca.HomologacaoDasInscricoes
                ? [TipoMotivoDeDecisao.HomologacaoDasInscricoes] : [TipoMotivoDeDecisao.NotaDaEtapa]);

    internal static Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarAsync(CenarioDeRetificacaoPublicada cenario, JsonObject enviado, JsonObject documentoBase)
    {
        IEsquemaDoDocumentoDaConfiguracao esquema = Substitute.For<IEsquemaDoDocumentoDaConfiguracao>();
        esquema.Forma.Returns(new EsquemaDoDocumentoDaConfiguracao().Forma);
        esquema.Avaliar(Arg.Any<JsonObject>()).Returns([]);
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), "Inclusão de banca",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());
        return cenario.Servicos.RetificarAsync(comando, esquema, documentoBase);
    }
}
