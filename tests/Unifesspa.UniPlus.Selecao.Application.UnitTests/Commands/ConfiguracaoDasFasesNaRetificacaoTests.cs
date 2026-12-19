namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConfiguracaoDasFasesNaRetificacaoTests
{
    [Fact]
    public async Task Retificar_FormularioObrigatorioDeChamadasRetirado_AcumulaRecusasNaOrdem()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(0, p => Preparar(p, chamadas: true));
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        JsonArray formularios = enviado["formularios"]!.AsArray();
        formularios.Remove(formularios.Single(f => f!["codigo"]!.GetValue<string>() == "ZZZ"));
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("/cronograma/fases/1", FormularioProcessoErrorCodes.ChamadasSemFormularioObrigatorio),
            ("/formularios", RetificacaoErrorCodes.AlteracaoAindaNaoAceita));
    }

    [Fact]
    public async Task Retificar_FormularioDeIsencaoTornadoObrigatorio_ApontaPosicaoEnviada()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(0, p => Preparar(p, chamadas: false));
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        JsonArray formularios = enviado["formularios"]!.AsArray();
        JsonNode alvo = formularios.Single(f => f!["codigo"]!.GetValue<string>() == "AAA")!;
        formularios.Remove(alvo);
        formularios.Add(alvo);
        alvo["obrigatorio"] = true;
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ($"/formularios/{formularios.Count - 1}", FormularioProcessoErrorCodes.FormularioDaIsencaoObrigatorio),
            ("/formularios", RetificacaoErrorCodes.AlteracaoAindaNaoAceita));
    }

    [Fact]
    public async Task Retificar_FormularioObrigatorioAposImportacaoRetirado_AcumulaRecusasNaOrdem()
    {
        ProcessoSeletivo processo = CriarProcessoImportado();
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(0, processoPreparado: processo);
        cenario.Servicos.ComCalendario(CalendarioVigenteReaderDeTeste.ComVigente());
        cenario.Servicos.ComRegrasDeConsolidacao(RegrasDeConsolidacaoDeTeste.Catalogo([.. RegrasDoCatalogoDeTeste.Todas, RegraDoProcedimento()]));
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        enviado["formularios"]!.AsArray().Remove(enviado["formularios"]!.AsArray().Single(f => f!["codigo"]!.GetValue<string>() == "HABILITACAO"));
        Result resultado = await cenario.RetificarAsync(enviado, new EditalDeclarado("001/2026-R1",
            processo.CronogramaFases.Single().Inicio, processo.CronogramaFases.Single().Fim, Guid.CreateVersion7(), null));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("/formularios", FormularioProcessoErrorCodes.PosImportacaoSemFormularioObrigatorio),
            ("/formularios", RetificacaoErrorCodes.AlteracaoAindaNaoAceita));
    }

    private static ProcessoSeletivo CriarProcessoImportado()
    {
        ProcessoSeletivo original = PublicacaoDeTeste.NovoProcessoConforme();
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("Processo importado", TiposDeProcessoDeTeste.Sisu,
            OrigemCandidatos.ImportacaoExterna, Guid.CreateVersion7(), original.Identidade.UnidadeAdministradora!,
            original.Localidade!, IdentificadoresDeTeste.Novo());
        processo.DefinirAtendimentoEspecializado(original.AtendimentoEspecializado!).IsSuccess.Should().BeTrue();
        DefinirVagas(processo, original);
        processo.DefinirClassificacao(original.Classificacao!).IsSuccess.Should().BeTrue();
        FaseCronograma fase = CriarFaseImportada(original.CronogramaFases.Single().Inicio, original.CronogramaFases.Single().Fim);
        processo.DefinirCronogramaFases([fase], [], ConferenciasDasBancas(processo, fase)).IsSuccess.Should().BeTrue();
        DefinirFormulario(processo, fase, "RECURSO", false);
        DefinirFormulario(processo, fase, "HABILITACAO", true);
        processo.DefinirImportacaoDoResultado([new("RELATORIO_DE_TESTE", "v1")], fase.Id).IsSuccess.Should().BeTrue();
        DeclararConfiguracaoImportada(processo);
        return processo;
    }

    private static void DefinirVagas(ProcessoSeletivo processo, ProcessoSeletivo original)
    {
        processo.DefinirDistribuicaoVagas([.. original.DistribuicaoVagas], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        ProcessoSeletivoConformeBuilder.DefinirPreenchimento(processo);
    }

    private static ConferenciasDasBancasPorChave ConferenciasDasBancas(ProcessoSeletivo processo, FaseCronograma fase)
    {
        ModalidadeDaConvocacaoCopiada[] modalidades = [.. processo.DistribuicaoVagas.SelectMany(static oferta => oferta.Modalidades)
            .DistinctBy(static modalidade => modalidade.Codigo)
            .Select(static modalidade => ModalidadeDaConvocacaoCopiada.Criar(modalidade.Codigo, modalidade.ModalidadeOrigemId))];
        return new(fase.BancasRequeridas.Select(banca => new ConferenciaDaBancaDeclarada(banca.Chave, modalidades, [])));
    }

    private static void DeclararConfiguracaoImportada(ProcessoSeletivo processo)
    {
        processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(false, null, null).Value!).IsSuccess.Should().BeTrue();
        DeclaracoesObrigatoriasDeTeste.Declarar(processo);
        processo.DefinirAlgoritmoContagemPrazo(RegrasDoCatalogoDeTeste.AvancaDataUtil.Referencia()).IsSuccess.Should().BeTrue();
    }

    private static FaseCronograma CriarFaseImportada(DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        return FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "RESULTADO_FINAL", OrigemDataFase.NoEdital,
                agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(1, Inicio: inicio,
                Fim: fim, UnidadeResponsavel: UnidadesDeTeste.Ceps),
            HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologaComRecurso(prazoDoCatalogo: RegrasDoCatalogoDeTeste.PrazoContadoDaPublicacaoDoAto.Referencia(),
                procedimentoDoCatalogo: RegraDoProcedimento().Referencia(), formularioCodigo: "RECURSO"),
            HomologacaoDasInscricoesDeTeste.BancasDaFaseQueHomologaComRecurso()).Value!;
    }

    private static RegraCatalogo RegraDoProcedimento()
    {
        using JsonDocument esquema = JsonDocument.Parse("{}");
        using JsonDocument invariantes = JsonDocument.Parse("[]");
        return RegraCatalogo.Criar(RegraDeProcedimentoDoRecurso.Recorrecao.Codigo(), "v1", TipoRegra.RegraProcedimentoRecurso,
            esquema.RootElement, invariantes.RootElement, "Regra de teste");
    }

    private static void Preparar(ProcessoSeletivo processo, bool chamadas)
    {
        FaseCronograma fase = FaseCronograma.Criar(ChaveLocal.Criar("nova_fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), chamadas ? "HABILITACAO" : "ISENCAO", OrigemDataFase.NoEdital,
                agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: !chamadas).ComChamadas(chamadas),
            new DecisoesDeCronogramaDaFase(2, Inicio: processo.CronogramaFases.Single().Inicio,
                Fim: processo.CronogramaFases.Single().Inicio!.Value.AddDays(6), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: [], RegraRecurso: null, TiposDeDecisao: chamadas ? [] : ["ISENCAO_DA_TAXA"]), []).Value!;
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, fase], [], new([])).IsSuccess.Should().BeTrue();
        DefinirFormulario(processo, fase, chamadas ? "ZZZ" : "AAA", chamadas);
        if (!chamadas)
        {
            processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(true, 100m, ["CADASTRO_UNICO"]).Value!).IsSuccess.Should().BeTrue();
            DefinirFormulario(processo, fase, "ZZZ", false);
        }
    }

    private static void DefinirFormulario(ProcessoSeletivo processo, FaseCronograma fase, string codigo, bool obrigatorio) =>
        processo.DefinirFormulario(new(CodigoDoFormulario.Criar(codigo).Value!, fase.Id, obrigatorio), null,
            FormularioDeTeste.Paginas(), null, new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
}
